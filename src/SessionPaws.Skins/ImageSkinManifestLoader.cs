using System.Text;
using System.Text.Json;
using System.Security;

namespace SessionPaws.Skins;

public static class ImageSkinManifestLoader
{
    public const int MaxManifestBytes = 64 * 1024;
    public const int MaxImageEntries = 32;
    public const int MaxImagePathLength = 256;
    public const long MaxImageBytes = 8 * 1024 * 1024;
    public const int MaxImageDimension = 2048;
    public const long MaxImagePixels = 2048L * 2048L;

    private static readonly byte[] PngSignature =
        [137, 80, 78, 71, 13, 10, 26, 10];

    private static readonly string[] RequiredStates =
    [
        "default",
        "done",
        "error",
    ];

    public static bool TryLoad(
        string directory,
        out ImageSkinManifest? manifest,
        out IReadOnlyList<string> errors)
    {
        var issues = new List<string>();
        manifest = null;
        string root;
        try
        {
            root = Path.GetFullPath(directory);
        }
        catch (Exception exception) when (
            exception is ArgumentException or
                NotSupportedException or
                PathTooLongException)
        {
            issues.Add("skin directory path is invalid.");
            errors = issues;
            return false;
        }

        var manifestPath = Path.Combine(root, "skin.json");
        var licensePath = Path.Combine(root, "LICENSE.txt");
        if (!File.Exists(manifestPath))
        {
            issues.Add("skin.json is missing.");
        }

        if (!File.Exists(licensePath))
        {
            issues.Add("LICENSE.txt is missing.");
        }

        if (issues.Count > 0)
        {
            errors = issues;
            return false;
        }

        if (!TryReadBoundedText(
                manifestPath,
                MaxManifestBytes,
                out var manifestJson,
                out var manifestError))
        {
            issues.Add($"skin.json {manifestError}");
            errors = issues;
            return false;
        }

        try
        {
            var source = JsonSerializer.Deserialize<ImageSkinManifest>(
                manifestJson,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                });
            if (source is null)
            {
                issues.Add("skin.json is empty.");
            }
            else
            {
                if (source.Images is null)
                {
                    issues.Add("images are required.");
                    errors = issues;
                    return false;
                }

                if (source.Images.Count > MaxImageEntries)
                {
                    issues.Add(
                        $"images must contain no more than {MaxImageEntries} entries.");
                    errors = issues;
                    return false;
                }

                var images = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var state in RequiredStates)
                {
                    if (!source.Images.TryGetValue(state, out var relativePath))
                    {
                        issues.Add($"Required image state '{state}' is missing.");
                        continue;
                    }

                    if (!IsValidImageKey(state))
                    {
                        issues.Add($"Image state '{state}' is invalid.");
                        continue;
                    }

                    if (!TryValidateImagePath(root, relativePath, out var error))
                    {
                        issues.Add($"Image '{state}': {error}");
                        continue;
                    }

                    images[state] = relativePath;
                }

                foreach (var pair in source.Images)
                {
                    if (images.ContainsKey(pair.Key))
                    {
                        continue;
                    }

                    if (!IsValidImageKey(pair.Key))
                    {
                        issues.Add($"Image state '{pair.Key}' is invalid.");
                        continue;
                    }

                    if (!TryValidateImagePath(root, pair.Value, out var error))
                    {
                        issues.Add($"Image '{pair.Key}': {error}");
                        continue;
                    }

                    images[pair.Key] = pair.Value;
                }

                if (!IsBoundedLabel(source.Id, 64) ||
                    !IsBoundedLabel(source.DisplayName, 128) ||
                    !IsBoundedLabel(source.License, 128) ||
                    !IsBoundedLabel(source.Source, 512))
                {
                    issues.Add(
                        "id, displayName, license, and source are required and bounded.");
                }

                if (issues.Count == 0)
                {
                    manifest = source with { Images = images };
                }
            }
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException or
                SecurityException or
                JsonException or
                ArgumentException or
                NotSupportedException)
        {
            issues.Add("skin.json could not be read.");
        }

        errors = issues;
        return manifest is not null && issues.Count == 0;
    }

    public static bool TryValidatePng(string path, out string error)
    {
        error = string.Empty;
        if (!TryValidateRegularFile(
                path,
                MaxImageBytes,
                out _,
                out error))
        {
            return false;
        }

        try
        {
            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            var header = new byte[24];
            var totalRead = 0;
            while (totalRead < header.Length)
            {
                var read = stream.Read(header, totalRead, header.Length - totalRead);
                if (read == 0)
                {
                    break;
                }

                totalRead += read;
            }

            if (totalRead != header.Length ||
                !header.AsSpan(0, 8).SequenceEqual(PngSignature) ||
                ReadBigEndianInt32(header, 8) != 13 ||
                !header.AsSpan(12, 4).SequenceEqual("IHDR"u8))
            {
                error = "does not contain a valid PNG header.";
                return false;
            }

            var width = ReadBigEndianInt32(header, 16);
            var height = ReadBigEndianInt32(header, 20);
            if (width <= 0 ||
                height <= 0 ||
                width > MaxImageDimension ||
                height > MaxImageDimension ||
                (long)width * height > MaxImagePixels)
            {
                error =
                    $"dimensions must be between 1 and {MaxImageDimension} pixels " +
                    $"and contain no more than {MaxImagePixels} pixels.";
                return false;
            }

            return true;
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException or
                SecurityException or
                ArgumentException or
                NotSupportedException)
        {
            error = "could not be read.";
            return false;
        }
    }

    private static bool TryValidateImagePath(
        string root,
        string? relativePath,
        out string error)
    {
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(relativePath) ||
            Path.IsPathRooted(relativePath))
        {
            error = "path must be relative.";
            return false;
        }

        if (relativePath.Length > MaxImagePathLength)
        {
            error = $"path must contain no more than {MaxImagePathLength} characters.";
            return false;
        }

        var normalizedRoot = Path.TrimEndingDirectorySeparator(root) +
                             Path.DirectorySeparatorChar;
        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(Path.Combine(root, relativePath));
        }
        catch (Exception exception) when (
            exception is ArgumentException or
                NotSupportedException or
                PathTooLongException)
        {
            error = "path is invalid.";
            return false;
        }

        if (!fullPath.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
        {
            error = "path escapes the skin directory.";
            return false;
        }

        if (!string.Equals(Path.GetExtension(fullPath), ".png", StringComparison.OrdinalIgnoreCase))
        {
            error = "only PNG images are supported.";
            return false;
        }

        return TryValidatePng(fullPath, out error);
    }

    private static bool TryValidateRegularFile(
        string path,
        long maxBytes,
        out long length,
        out string error)
    {
        length = 0;
        error = string.Empty;
        try
        {
            if (!File.Exists(path))
            {
                error = "does not exist.";
                return false;
            }

            var attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                error = "must not be a symbolic link or reparse point.";
                return false;
            }

            length = new FileInfo(path).Length;
            if (length <= 0 || length > maxBytes)
            {
                error = $"must contain 1 to {maxBytes} bytes.";
                return false;
            }

            return true;
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException or
                SecurityException or
                ArgumentException or
                NotSupportedException)
        {
            error = "could not be inspected.";
            return false;
        }
    }

    private static bool TryReadBoundedText(
        string path,
        int maxBytes,
        out string text,
        out string error)
    {
        text = string.Empty;
        if (!TryValidateRegularFile(
                path,
                maxBytes,
                out _,
                out error))
        {
            return false;
        }

        try
        {
            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            var buffer = new byte[maxBytes + 1];
            var totalRead = 0;
            while (totalRead < buffer.Length)
            {
                var read = stream.Read(buffer, totalRead, buffer.Length - totalRead);
                if (read == 0)
                {
                    break;
                }

                totalRead += read;
            }

            if (totalRead > maxBytes)
            {
                error = $"must contain no more than {maxBytes} bytes.";
                return false;
            }

            text = new UTF8Encoding(
                encoderShouldEmitUTF8Identifier: false,
                throwOnInvalidBytes: true).GetString(buffer, 0, totalRead);
            if (text.Length > 0 && text[0] == '\uFEFF')
            {
                text = text[1..];
            }

            return true;
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException or
                SecurityException or
                DecoderFallbackException)
        {
            error = "could not be read as UTF-8.";
            return false;
        }
    }

    private static bool IsValidImageKey(string key) =>
        key.Length is > 0 and <= 32 &&
        key.All(static character =>
            char.IsAsciiLetterOrDigit(character) || character == '-');

    private static bool IsBoundedLabel(string? value, int maxLength) =>
        !string.IsNullOrWhiteSpace(value) &&
        value.Length <= maxLength &&
        !value.Any(static character =>
            char.IsControl(character) ||
            character is '\u2028' or '\u2029');

    private static int ReadBigEndianInt32(byte[] buffer, int offset) =>
        (buffer[offset] << 24) |
        (buffer[offset + 1] << 16) |
        (buffer[offset + 2] << 8) |
        buffer[offset + 3];
}

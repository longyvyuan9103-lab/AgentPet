using System.Text.Json;
using System.Security;

namespace SessionPaws.Skins;

public static class ImageSkinManifestLoader
{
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

        try
        {
            var source = JsonSerializer.Deserialize<ImageSkinManifest>(
                File.ReadAllText(manifestPath),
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

                var images = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var state in RequiredStates)
                {
                    if (!source.Images.TryGetValue(state, out var relativePath))
                    {
                        issues.Add($"Required image state '{state}' is missing.");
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

                    if (!TryValidateImagePath(root, pair.Value, out var error))
                    {
                        issues.Add($"Image '{pair.Key}': {error}");
                        continue;
                    }

                    images[pair.Key] = pair.Value;
                }

                if (string.IsNullOrWhiteSpace(source.Id) ||
                    string.IsNullOrWhiteSpace(source.DisplayName) ||
                    string.IsNullOrWhiteSpace(source.License) ||
                    string.IsNullOrWhiteSpace(source.Source))
                {
                    issues.Add("id, displayName, license, and source are required.");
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

    private static bool TryValidateImagePath(
        string root,
        string relativePath,
        out string error)
    {
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(relativePath) ||
            Path.IsPathRooted(relativePath))
        {
            error = "path must be relative.";
            return false;
        }

        var normalizedRoot = Path.TrimEndingDirectorySeparator(root) +
                             Path.DirectorySeparatorChar;
        var fullPath = Path.GetFullPath(Path.Combine(root, relativePath));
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

        if (!File.Exists(fullPath))
        {
            error = "file does not exist.";
            return false;
        }

        return true;
    }
}

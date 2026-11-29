using SessionPaws.Skins;

namespace SessionPaws.Skins.Tests;

public sealed class SkinPackageValidatorTests
{
    private static readonly byte[] OnePixelPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");

    [Fact]
    public void ImageManifest_LoadsDeclarativePackAndLicense()
    {
        var directory = CreateSkinDirectory();
        try
        {
            File.WriteAllText(
                Path.Combine(directory, "skin.json"),
                """
                {
                  "id": "test-skin",
                  "displayName": "Test",
                  "license": "MIT",
                  "source": "local",
                  "images": {
                    "default": "default.png",
                    "done": "done.png",
                    "error": "error.png",
                    "thinking": "thinking.png"
                  }
                }
                """);

            var loaded = ImageSkinManifestLoader.TryLoad(
                directory,
                out var manifest,
                out var errors);

            Assert.True(loaded, string.Join("; ", errors));
            Assert.NotNull(manifest);
            Assert.Equal("thinking.png", manifest.Images["thinking"]);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ImageManifest_RejectsPathTraversal()
    {
        var directory = CreateSkinDirectory();
        try
        {
            File.WriteAllText(
                Path.Combine(directory, "skin.json"),
                """
                {
                  "id": "test-skin",
                  "displayName": "Test",
                  "license": "MIT",
                  "source": "local",
                  "images": {
                    "default": "../outside.png",
                    "done": "done.png",
                    "error": "error.png"
                  }
                }
                """);

            var loaded = ImageSkinManifestLoader.TryLoad(
                directory,
                out _,
                out var errors);

            Assert.False(loaded);
            Assert.Contains(errors, error => error.Contains("escapes", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ImageManifest_RejectsOversizedManifestFile()
    {
        var directory = CreateSkinDirectory();
        try
        {
            var manifestPath = Path.Combine(directory, "skin.json");
            File.WriteAllText(
                manifestPath,
                File.ReadAllText(manifestPath) +
                new string(' ', ImageSkinManifestLoader.MaxManifestBytes));

            var loaded = ImageSkinManifestLoader.TryLoad(
                directory,
                out _,
                out var errors);

            Assert.False(loaded);
            Assert.Contains(
                errors,
                error => error.Contains(
                    "65536 bytes",
                    StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ImageManifest_RejectsExcessiveImageEntries()
    {
        var directory = CreateSkinDirectory();
        try
        {
            var entries = new List<string>
            {
                "\"default\":\"default.png\"",
                "\"done\":\"done.png\"",
                "\"error\":\"error.png\"",
            };
            entries.AddRange(Enumerable.Range(0, 30).Select(
                index => $"\"state-{index}\":\"default.png\""));
            File.WriteAllText(
                Path.Combine(directory, "skin.json"),
                $$"""
                {
                  "id": "test-skin",
                  "displayName": "Test",
                  "license": "MIT",
                  "source": "local",
                  "images": {
                    {{string.Join(",", entries)}}
                  }
                }
                """);

            var loaded = ImageSkinManifestLoader.TryLoad(
                directory,
                out _,
                out var errors);

            Assert.False(loaded);
            Assert.Contains(
                errors,
                error => error.Contains(
                    "no more than 32",
                    StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ImageManifest_RejectsOversizedPngDimensions()
    {
        var directory = CreateSkinDirectory();
        try
        {
            WritePngDimensions(
                Path.Combine(directory, "default.png"),
                ImageSkinManifestLoader.MaxImageDimension + 1,
                1);

            var loaded = ImageSkinManifestLoader.TryLoad(
                directory,
                out _,
                out var errors);

            Assert.False(loaded);
            Assert.Contains(
                errors,
                error => error.Contains(
                    "dimensions",
                    StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ImageManifest_RejectsOversizedPngFile()
    {
        var directory = CreateSkinDirectory();
        try
        {
            var oversizedPath = Path.Combine(directory, "oversized.png");
            using (var stream = new FileStream(
                       oversizedPath,
                       FileMode.CreateNew,
                       FileAccess.Write,
                       FileShare.None))
            {
                stream.SetLength(ImageSkinManifestLoader.MaxImageBytes + 1);
            }

            File.WriteAllText(
                Path.Combine(directory, "skin.json"),
                """
                {
                  "id": "test-skin",
                  "displayName": "Test",
                  "license": "MIT",
                  "source": "local",
                  "images": {
                    "default": "oversized.png",
                    "done": "done.png",
                    "error": "error.png"
                  }
                }
                """);

            var loaded = ImageSkinManifestLoader.TryLoad(
                directory,
                out _,
                out var errors);

            Assert.False(loaded);
            Assert.Contains(
                errors,
                error => error.Contains(
                    "bytes",
                    StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Validate_RejectsNullAndMissingStates()
    {
        Assert.Contains(
            "Skin manifest is required.",
            SkinPackageValidator.Validate(null!));

        var manifest = new SkinManifest(
            "valid",
            "Valid",
            "1.0.0",
            "author",
            "CC-BY-4.0",
            null!);
        Assert.Contains(
            "Skin states are required.",
            SkinPackageValidator.Validate(manifest));
    }

    [Fact]
    public void Validate_RejectsInvalidIdBoundsAndFps()
    {
        var states = new Dictionary<string, SkinStateDefinition>
        {
            ["idle"] = new(0, 1, 4),
            ["thinking"] = new(64, 65, 61),
            ["working"] = new(1, 1, 4),
            ["waiting"] = new(2, 1, 4),
            ["done"] = new(3, 1, 4),
            ["error"] = new(4, 1, 4),
            ["limit"] = new(5, 1, 4),
        };
        var manifest = new SkinManifest(
            "bad id!",
            "Bad",
            "1.0.0",
            "author",
            "CC-BY-4.0",
            states);

        var errors = SkinPackageValidator.Validate(manifest);

        Assert.Contains(errors, error => error.Contains("Skin id", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.Contains("row", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.Contains("frames", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.Contains("FPS", StringComparison.Ordinal));
    }

    private static string CreateSkinDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"sessionpaws-skin-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "LICENSE.txt"), "MIT");
        File.WriteAllText(
            Path.Combine(directory, "skin.json"),
            """
            {
              "id": "test-skin",
              "displayName": "Test",
              "license": "MIT",
              "source": "local",
              "images": {
                "default": "default.png",
                "done": "done.png",
                "error": "error.png"
              }
            }
            """);
        foreach (var file in new[] { "default.png", "done.png", "error.png", "thinking.png" })
        {
            File.WriteAllBytes(Path.Combine(directory, file), OnePixelPng);
        }

        return directory;
    }

    private static void WritePngDimensions(string path, int width, int height)
    {
        var bytes = File.ReadAllBytes(path);
        WriteBigEndianInt32(bytes, 16, width);
        WriteBigEndianInt32(bytes, 20, height);
        File.WriteAllBytes(path, bytes);
    }

    private static void WriteBigEndianInt32(byte[] bytes, int offset, int value)
    {
        bytes[offset] = (byte)(value >> 24);
        bytes[offset + 1] = (byte)(value >> 16);
        bytes[offset + 2] = (byte)(value >> 8);
        bytes[offset + 3] = (byte)value;
    }
}

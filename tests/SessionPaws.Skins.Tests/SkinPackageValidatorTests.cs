using SessionPaws.Skins;

namespace SessionPaws.Skins.Tests;

public sealed class SkinPackageValidatorTests
{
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
        foreach (var file in new[] { "default.png", "done.png", "error.png", "thinking.png" })
        {
            File.WriteAllBytes(Path.Combine(directory, file), [0]);
        }

        return directory;
    }
}

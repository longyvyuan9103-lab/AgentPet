using SessionPaws.App.Services;
using SessionPaws.Core;

namespace SessionPaws.App.Tests;

public sealed class CommunitySkinImageLoaderTests
{
    private static readonly byte[] OnePixelPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");

    [Fact]
    public void Resolve_CorruptPng_FallsBackWithoutThrowing()
    {
        var root = CreateSkinSet(corruptDefaultImage: true);
        try
        {
            var loader = new CommunitySkinImageLoader(root);

            var resolved = loader.TryResolve(
                "deepseek",
                ActivityKind.Working,
                320,
                out var image);

            Assert.False(resolved);
            Assert.Null(image);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Resolve_RevalidatesReplacedImageBeforeDecode()
    {
        var root = CreateSkinSet(corruptDefaultImage: false);
        try
        {
            var loader = new CommunitySkinImageLoader(root);
            Assert.True(loader.TryResolve(
                "deepseek",
                ActivityKind.Working,
                320,
                out _));

            var errorImagePath = Path.Combine(
                root,
                "deepseek-whale",
                "error.png");
            var bytes = File.ReadAllBytes(errorImagePath);
            var oversizedWidth = new byte[]
            {
                0,
                0,
                8,
                1,
            };
            oversizedWidth.CopyTo(bytes, 16);
            File.WriteAllBytes(errorImagePath, bytes);

            var resolved = loader.TryResolve(
                "deepseek",
                ActivityKind.Error,
                320,
                out var image);

            Assert.False(resolved);
            Assert.Null(image);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Resolve_UsesDeclarativeManifestAndActivityImage()
    {
        var root = CreateSkinSet(corruptDefaultImage: false);
        try
        {
            var loader = new CommunitySkinImageLoader(root);

            var resolved = loader.TryResolve(
                "deepseek",
                ActivityKind.Done,
                320,
                out var image);

            Assert.True(resolved);
            Assert.NotNull(image);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Resolve_MissingManifest_ReturnsFalse()
    {
        var root = Path.Combine(
            Path.GetTempPath(),
            $"sessionpaws-skins-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "deepseek-whale"));
        try
        {
            var loader = new CommunitySkinImageLoader(root);

            var resolved = loader.TryResolve(
                "deepseek",
                ActivityKind.Idle,
                320,
                out var image);

            Assert.False(resolved);
            Assert.Null(image);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Loader_NewWidthEvictsOldWidthForSamePath()
    {
        var root = CreateSkinSet(corruptDefaultImage: false);
        try
        {
            var loader = new CommunitySkinImageLoader(root);

            Assert.True(loader.TryResolve(
                "deepseek",
                ActivityKind.Done,
                320,
                out var first));
            Assert.True(loader.TryResolve(
                "deepseek",
                ActivityKind.Done,
                408,
                out var second));
            Assert.NotSame(first, second);

            Assert.True(loader.TryResolve(
                "deepseek",
                ActivityKind.Done,
                320,
                out var reloaded));
            Assert.NotSame(first, reloaded);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string CreateSkinSet(bool corruptDefaultImage)
    {
        var root = Path.Combine(
            Path.GetTempPath(),
            $"sessionpaws-skins-{Guid.NewGuid():N}");
        var directory = Path.Combine(root, "deepseek-whale");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "LICENSE.txt"), "MIT");
        File.WriteAllText(
            Path.Combine(directory, "skin.json"),
            """
            {
              "id": "deepseek-whale",
              "displayName": "Test whale",
              "license": "MIT",
              "source": "test",
              "images": {
                "default": "default.png",
                "done": "done.png",
                "error": "error.png"
              }
            }
            """);
        File.WriteAllBytes(
            Path.Combine(directory, "default.png"),
            corruptDefaultImage ? [0, 1, 2, 3] : OnePixelPng);
        File.WriteAllBytes(Path.Combine(directory, "done.png"), OnePixelPng);
        File.WriteAllBytes(Path.Combine(directory, "error.png"), OnePixelPng);
        return root;
    }
}

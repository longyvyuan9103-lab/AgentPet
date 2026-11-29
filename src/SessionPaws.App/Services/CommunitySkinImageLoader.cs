using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

using SessionPaws.Core;
using SessionPaws.Skins;

namespace SessionPaws.App.Services;

public sealed class CommunitySkinImageLoader
{
    private readonly string _rootDirectory;
    private readonly Dictionary<string, ImageSkinManifest?> _manifests =
        new(StringComparer.Ordinal);
    private readonly Dictionary<string, ImageSource> _images =
        new(StringComparer.Ordinal);
    private readonly HashSet<string> _failedImages =
        new(StringComparer.Ordinal);

    public CommunitySkinImageLoader(string rootDirectory)
    {
        _rootDirectory = rootDirectory;
    }

    public bool TryResolve(
        string skinId,
        ActivityKind activity,
        int decodePixelWidth,
        out ImageSource? image)
    {
        image = null;
        decodePixelWidth = Math.Clamp(
            decodePixelWidth,
            1,
            ImageSkinManifestLoader.MaxImageDimension);
        var folder = skinId switch
        {
            "deepseek" => "deepseek-whale",
            "claude" => "claude-warm",
            _ => null,
        };
        if (folder is null)
        {
            return false;
        }

        if (!_manifests.TryGetValue(folder, out var manifest))
        {
            try
            {
                _ = ImageSkinManifestLoader.TryLoad(
                    Path.Combine(_rootDirectory, folder),
                    out manifest,
                    out _);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                manifest = null;
            }

            _manifests[folder] = manifest;
        }

        if (manifest is null)
        {
            return false;
        }

        var state = activity switch
        {
            ActivityKind.Thinking => "thinking",
            ActivityKind.Done => "done",
            ActivityKind.Error or ActivityKind.Limit => "error",
            _ => "default",
        };
        if (!manifest.Images.TryGetValue(state, out var relativePath) &&
            !manifest.Images.TryGetValue("default", out relativePath))
        {
            return false;
        }

        string path;
        try
        {
            path = Path.GetFullPath(Path.Combine(_rootDirectory, folder, relativePath));
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }

        if (_failedImages.Contains(path))
        {
            return false;
        }

        var cacheKey = $"{decodePixelWidth}|{path}";
        if (_images.TryGetValue(cacheKey, out image))
        {
            return true;
        }

        if (!ImageSkinManifestLoader.TryValidatePng(path, out _))
        {
            _failedImages.Add(path);
            return false;
        }

        try
        {
            var loaded = new BitmapImage();
            loaded.BeginInit();
            loaded.CacheOption = BitmapCacheOption.OnLoad;
            loaded.DecodePixelWidth = decodePixelWidth;
            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            loaded.StreamSource = stream;
            loaded.EndInit();
            loaded.Freeze();
            foreach (var oldKey in _images.Keys
                         .Where(key => key.EndsWith(
                             $"|{path}",
                             StringComparison.Ordinal))
                         .ToArray())
            {
                _images.Remove(oldKey);
            }

            _images[cacheKey] = loaded;
            image = loaded;
            return true;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _failedImages.Add(path);
            image = null;
            return false;
        }
    }
}

using System.Text.Json;
using System.Text.Json.Serialization;
using System.Security;

namespace SessionPaws.Core;

public sealed class SessionPawsSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _path;
    private readonly string? _legacyPath;

    public SessionPawsSettingsStore(
        string? path = null,
        string? legacyPath = null)
    {
        var pathOverride =
            path ??
            Environment.GetEnvironmentVariable("SESSIONPAWS_SETTINGS_PATH") ??
            Environment.GetEnvironmentVariable("AGENTPET_SETTINGS_PATH");
        _path = pathOverride ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SessionPaws",
            "settings.json");
        _legacyPath = legacyPath ??
            (pathOverride is null
                ? Path.Combine(
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.LocalApplicationData),
                    "AgentPet",
                    "settings.json")
                : null);
    }

    public SessionPawsSettings Load()
    {
        var loadPath = File.Exists(_path)
            ? _path
            : _legacyPath is not null && File.Exists(_legacyPath)
                ? _legacyPath
                : null;
        if (loadPath is null)
        {
            return new SessionPawsSettings();
        }

        try
        {
            var settings = JsonSerializer.Deserialize<SessionPawsSettings>(
                File.ReadAllText(loadPath),
                JsonOptions);
            var normalized = (settings ?? new SessionPawsSettings()).Normalize();
            if (!string.Equals(loadPath, _path, StringComparison.OrdinalIgnoreCase))
            {
                TryMigrateFromLegacy(normalized);
            }

            return normalized;
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException or
                SecurityException or
                JsonException)
        {
            return new SessionPawsSettings();
        }
    }

    private void TryMigrateFromLegacy(SessionPawsSettings settings)
    {
        if (File.Exists(_path))
        {
            return;
        }

        var temporaryPath =
            $"{_path}.{Environment.ProcessId}.{Guid.NewGuid():N}.migrate.tmp";
        try
        {
            var directory = Path.GetDirectoryName(_path);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(
                temporaryPath,
                JsonSerializer.Serialize(settings, JsonOptions));
            File.Move(temporaryPath, _path, overwrite: false);
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException or
                SecurityException)
        {
            // The legacy value remains usable for this process. A later save or
            // startup retries without replacing a concurrently created file.
        }
        finally
        {
            TryDeleteTemporaryFile(temporaryPath);
        }
    }

    public void Save(SessionPawsSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temporaryPath = $"{_path}.{Environment.ProcessId}.tmp";
        try
        {
            File.WriteAllText(
                temporaryPath,
                JsonSerializer.Serialize(settings.Normalize(), JsonOptions));
            File.Move(temporaryPath, _path, overwrite: true);
        }
        finally
        {
            TryDeleteTemporaryFile(temporaryPath);
        }
    }

    private static void TryDeleteTemporaryFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException)
        {
            // A successful save removes the file first. Cleanup is best effort.
        }
    }
}

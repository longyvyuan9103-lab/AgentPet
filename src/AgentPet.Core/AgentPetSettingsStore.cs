using System.Text.Json;
using System.Text.Json.Serialization;
using System.Security;

namespace AgentPet.Core;

public sealed class AgentPetSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _path;

    public AgentPetSettingsStore(string? path = null)
    {
        _path = path ??
                Environment.GetEnvironmentVariable("AGENTPET_SETTINGS_PATH") ??
                Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "AgentPet",
                    "settings.json");
    }

    public AgentPetSettings Load()
    {
        if (!File.Exists(_path))
        {
            return new AgentPetSettings();
        }

        try
        {
            var settings = JsonSerializer.Deserialize<AgentPetSettings>(
                File.ReadAllText(_path),
                JsonOptions);
            return (settings ?? new AgentPetSettings()).Normalize();
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException or
                SecurityException or
                JsonException)
        {
            return new AgentPetSettings();
        }
    }

    public void Save(AgentPetSettings settings)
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

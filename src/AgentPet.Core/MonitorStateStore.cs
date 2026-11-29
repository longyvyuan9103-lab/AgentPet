using System.Text.Json;
using System.Security;

namespace AgentPet.Core;

public sealed class MonitorStateStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    private readonly string _path;

    public MonitorStateStore(string? path = null)
    {
        _path = path ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AgentPet",
            "monitor-state.json");
    }

    public MonitoringCheckpoint Load()
    {
        if (!File.Exists(_path))
        {
            return new MonitoringCheckpoint();
        }

        try
        {
            var json = File.ReadAllText(_path);
            var checkpoint = JsonSerializer.Deserialize<MonitoringCheckpoint>(json, JsonOptions);
            return checkpoint?.Version == 1 ? checkpoint : new MonitoringCheckpoint();
        }
        catch (JsonException)
        {
            TryArchiveCorruptFile();
            return new MonitoringCheckpoint();
        }
        catch (IOException)
        {
            return new MonitoringCheckpoint();
        }
        catch (UnauthorizedAccessException)
        {
            return new MonitoringCheckpoint();
        }
        catch (SecurityException)
        {
            return new MonitoringCheckpoint();
        }
    }

    public void Save(MonitoringCheckpoint checkpoint)
    {
        ArgumentNullException.ThrowIfNull(checkpoint);
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temporaryPath = $"{_path}.{Environment.ProcessId}.tmp";
        try
        {
            var json = JsonSerializer.Serialize(checkpoint, JsonOptions);
            using (var stream = new FileStream(
                       temporaryPath,
                       FileMode.Create,
                       FileAccess.Write,
                       FileShare.None))
            using (var writer = new StreamWriter(stream))
            {
                writer.Write(json);
                writer.Flush();
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporaryPath, _path, overwrite: true);
        }
        finally
        {
            TryDeleteTemporaryFile(temporaryPath);
        }
    }

    private void TryArchiveCorruptFile()
    {
        try
        {
            File.Move(
                _path,
                $"{_path}.corrupt-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}",
                overwrite: false);
        }
        catch (IOException)
        {
            // The monitor can recover with a new state; preserving the corrupt
            // file is best effort.
        }
        catch (UnauthorizedAccessException)
        {
            // Read-only or protected state directories fall back to memory.
        }
        catch (SecurityException)
        {
            // Protected state directories fall back to memory.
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
            // Cleanup is best effort after a failed atomic replacement.
        }
    }
}

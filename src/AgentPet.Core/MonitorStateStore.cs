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
    private bool _overwriteBlocked;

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
            if (checkpoint is null)
            {
                RecoverFromInvalidCheckpoint("empty");
                return new MonitoringCheckpoint();
            }

            if (checkpoint.Version != 1)
            {
                RecoverFromInvalidCheckpoint($"unsupported-v{checkpoint.Version}");
                return new MonitoringCheckpoint();
            }

            var normalized = NormalizeCheckpoint(checkpoint);
            if (normalized is null)
            {
                RecoverFromInvalidCheckpoint("invalid");
                return new MonitoringCheckpoint();
            }

            return normalized;
        }
        catch (JsonException)
        {
            RecoverFromInvalidCheckpoint("json");
            return new MonitoringCheckpoint();
        }
        catch (NotSupportedException)
        {
            RecoverFromInvalidCheckpoint("unsupported");
            return new MonitoringCheckpoint();
        }
        catch (IOException)
        {
            _overwriteBlocked = true;
            return new MonitoringCheckpoint();
        }
        catch (UnauthorizedAccessException)
        {
            _overwriteBlocked = true;
            return new MonitoringCheckpoint();
        }
        catch (SecurityException)
        {
            _overwriteBlocked = true;
            return new MonitoringCheckpoint();
        }
    }

    public void Save(MonitoringCheckpoint checkpoint)
    {
        ArgumentNullException.ThrowIfNull(checkpoint);
        if (_overwriteBlocked && File.Exists(_path))
        {
            throw new IOException(
                "Existing checkpoint could not be archived; refusing to overwrite it.");
        }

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

    private void RecoverFromInvalidCheckpoint(string reason)
    {
        _overwriteBlocked = !TryArchiveInvalidFile(reason);
    }

    private bool TryArchiveInvalidFile(string reason)
    {
        try
        {
            File.Move(
                _path,
                $"{_path}.corrupt-{reason}-{DateTimeOffset.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}",
                overwrite: false);
            return true;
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

        return false;
    }

    private static MonitoringCheckpoint? NormalizeCheckpoint(
        MonitoringCheckpoint checkpoint)
    {
        if (checkpoint.Generation < 0 ||
            checkpoint.Generation == long.MaxValue ||
            checkpoint.FileOffsets is null ||
            checkpoint.FileFingerprints is null ||
            checkpoint.Usage is null ||
            checkpoint.Sessions is null ||
            checkpoint.ParserContexts is null)
        {
            return null;
        }

        var fileOffsets = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var pair in checkpoint.FileOffsets)
        {
            if (string.IsNullOrWhiteSpace(pair.Key) || pair.Value < 0)
            {
                return null;
            }

            fileOffsets[pair.Key] = pair.Value;
        }

        var fileFingerprints = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in checkpoint.FileFingerprints)
        {
            if (string.IsNullOrWhiteSpace(pair.Key) ||
                string.IsNullOrWhiteSpace(pair.Value))
            {
                return null;
            }

            fileFingerprints[pair.Key] = pair.Value;
        }

        var sessions = new List<SessionState>(checkpoint.Sessions.Count);
        foreach (var session in checkpoint.Sessions)
        {
            if (session is null ||
                !Enum.IsDefined(session.Agent) ||
                string.IsNullOrWhiteSpace(session.SessionId))
            {
                return null;
            }

            sessions.Add(session);
        }

        var usage = new List<UsageAggregate>(checkpoint.Usage.Count);
        foreach (var aggregate in checkpoint.Usage)
        {
            if (aggregate is null ||
                !Enum.IsDefined(aggregate.Agent) ||
                string.IsNullOrWhiteSpace(aggregate.Provider) ||
                string.IsNullOrWhiteSpace(aggregate.Model))
            {
                return null;
            }

            usage.Add(aggregate);
        }

        var parserContexts =
            new Dictionary<string, PersistedParserContext>(StringComparer.Ordinal);
        foreach (var pair in checkpoint.ParserContexts)
        {
            if (string.IsNullOrWhiteSpace(pair.Key) ||
                pair.Value is null ||
                !Enum.IsDefined(pair.Value.Agent) ||
                string.IsNullOrWhiteSpace(pair.Value.SessionId) ||
                pair.Value.TurnModels is null)
            {
                return null;
            }

            var turnModels = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var model in pair.Value.TurnModels)
            {
                if (string.IsNullOrWhiteSpace(model.Key) ||
                    string.IsNullOrWhiteSpace(model.Value))
                {
                    return null;
                }

                turnModels[model.Key] = model.Value;
            }

            parserContexts[pair.Key] = new PersistedParserContext
            {
                Agent = pair.Value.Agent,
                SessionId = pair.Value.SessionId,
                Model = pair.Value.Model,
                Provider = pair.Value.Provider,
                TurnModels = turnModels,
            };
        }

        return new MonitoringCheckpoint
        {
            Version = 1,
            Generation = checkpoint.Generation,
            FileOffsets = fileOffsets,
            FileFingerprints = fileFingerprints,
            SeenDedupeKeys = checkpoint.SeenDedupeKeys?
                .Where(static key => !string.IsNullOrWhiteSpace(key))
                .ToList() ?? [],
            Usage = usage,
            Sessions = sessions,
            ParserContexts = parserContexts,
        };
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

using System.Text.Json;
using System.Security;

namespace SessionPaws.Core;

public sealed class MonitorStateStore
{
    private const int MaxFileEntries = 100_000;
    private const int MaxParserContexts = 100_000;
    private const int MaxTurnModelsPerContext = 10_000;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    private readonly string _path;
    private readonly string? _legacyPath;
    private bool _overwriteBlocked;

    public MonitorStateStore(
        string? path = null,
        string? legacyPath = null)
    {
        _path = path ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SessionPaws",
            "monitor-state.json");
        _legacyPath = legacyPath ??
            (path is null
                ? Path.Combine(
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.LocalApplicationData),
                    "AgentPet",
                    "monitor-state.json")
                : null);
    }

    public MonitoringCheckpoint Load()
    {
        var loadPath = File.Exists(_path)
            ? _path
            : _legacyPath is not null && File.Exists(_legacyPath)
                ? _legacyPath
                : null;
        if (loadPath is null)
        {
            return new MonitoringCheckpoint();
        }

        try
        {
            var json = File.ReadAllText(loadPath);
            var checkpoint = JsonSerializer.Deserialize<MonitoringCheckpoint>(json, JsonOptions);
            if (checkpoint is null)
            {
                RecoverFromInvalidCheckpoint(loadPath, "empty");
                return new MonitoringCheckpoint();
            }

            if (checkpoint.Version != 1)
            {
                RecoverFromInvalidCheckpoint(
                    loadPath,
                    $"unsupported-v{checkpoint.Version}");
                return new MonitoringCheckpoint();
            }

            var normalized = NormalizeCheckpoint(checkpoint);
            if (normalized is null)
            {
                RecoverFromInvalidCheckpoint(loadPath, "invalid");
                return new MonitoringCheckpoint();
            }

            if (!string.Equals(loadPath, _path, StringComparison.OrdinalIgnoreCase))
            {
                TryMigrateFromLegacy(normalized);
            }

            return normalized;
        }
        catch (JsonException)
        {
            RecoverFromInvalidCheckpoint(loadPath, "json");
            return new MonitoringCheckpoint();
        }
        catch (NotSupportedException)
        {
            RecoverFromInvalidCheckpoint(loadPath, "unsupported");
            return new MonitoringCheckpoint();
        }
        catch (IOException)
        {
            _overwriteBlocked =
                string.Equals(loadPath, _path, StringComparison.OrdinalIgnoreCase);
            return new MonitoringCheckpoint();
        }
        catch (UnauthorizedAccessException)
        {
            _overwriteBlocked =
                string.Equals(loadPath, _path, StringComparison.OrdinalIgnoreCase);
            return new MonitoringCheckpoint();
        }
        catch (SecurityException)
        {
            _overwriteBlocked =
                string.Equals(loadPath, _path, StringComparison.OrdinalIgnoreCase);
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

        var temporaryPath = $"{_path}.{Environment.ProcessId}.tmp";
        try
        {
            WriteCheckpointAtomically(
                checkpoint,
                temporaryPath,
                overwrite: true);
        }
        finally
        {
            TryDeleteTemporaryFile(temporaryPath);
        }
    }

    private void RecoverFromInvalidCheckpoint(string path, string reason)
    {
        var archived = TryArchiveInvalidFile(path, reason);
        if (string.Equals(path, _path, StringComparison.OrdinalIgnoreCase))
        {
            _overwriteBlocked = !archived;
        }
    }

    private static bool TryArchiveInvalidFile(string path, string reason)
    {
        try
        {
            var archivePath =
                $"{path}.corrupt-{reason}-" +
                $"{DateTimeOffset.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}";
            File.Move(
                path,
                archivePath,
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

    private void TryMigrateFromLegacy(MonitoringCheckpoint checkpoint)
    {
        if (File.Exists(_path))
        {
            return;
        }

        var temporaryPath =
            $"{_path}.{Environment.ProcessId}.{Guid.NewGuid():N}.migrate.tmp";
        try
        {
            WriteCheckpointAtomically(
                checkpoint,
                temporaryPath,
                overwrite: false);
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException or
                SecurityException)
        {
            // The migrated in-memory state remains usable, and later saves
            // retry without replacing a concurrently created checkpoint.
        }
        finally
        {
            TryDeleteTemporaryFile(temporaryPath);
        }
    }

    private void WriteCheckpointAtomically(
        MonitoringCheckpoint checkpoint,
        string temporaryPath,
        bool overwrite)
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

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

        File.Move(temporaryPath, _path, overwrite);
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
            checkpoint.ParserContexts is null ||
            checkpoint.FileOffsets.Count > MaxFileEntries ||
            checkpoint.FileFingerprints.Count > MaxFileEntries ||
            (checkpoint.SeenDedupeKeys?.Count ?? 0) > UsageLedger.MaxDedupeKeys ||
            checkpoint.Usage.Count > UsageLedger.MaxAggregateKeys ||
            checkpoint.Sessions.Count > SessionTracker.MaxRetainedSessions ||
            checkpoint.ParserContexts.Count > MaxParserContexts)
        {
            return null;
        }
        if (checkpoint.SeenDedupeKeys is not null &&
            checkpoint.SeenDedupeKeys.Any(
                static key => !AgentMetadata.IsNormalizedSha256(key)))
        {
            return null;
        }

        var fileOffsets = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var pair in checkpoint.FileOffsets)
        {
            if (string.IsNullOrWhiteSpace(pair.Key) ||
                pair.Key.Length > 64 ||
                pair.Value < 0)
            {
                return null;
            }

            fileOffsets[pair.Key] = pair.Value;
        }

        var fileFingerprints = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in checkpoint.FileFingerprints)
        {
            if (string.IsNullOrWhiteSpace(pair.Key) ||
                pair.Key.Length > 64 ||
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
                !AgentMetadata.IsNormalizedSha256(session.SessionId) ||
                !IsNormalizedOptionalLabel(
                    session.Model,
                    AgentMetadata.MaxModelLength) ||
                !IsNormalizedOptionalLabel(
                    session.Provider,
                    AgentMetadata.MaxProviderLength))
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
                string.IsNullOrWhiteSpace(aggregate.Model) ||
                aggregate.Provider != AgentMetadata.NormalizeLabel(
                    aggregate.Provider,
                    "unknown",
                    AgentMetadata.MaxProviderLength) ||
                aggregate.Model != AgentMetadata.NormalizeLabel(
                    aggregate.Model,
                    "unknown",
                    AgentMetadata.MaxModelLength) ||
                !aggregate.Usage.IsValid)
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
                !AgentMetadata.IsNormalizedSha256(pair.Value.SessionId) ||
                pair.Value.TurnModels is null ||
                pair.Value.TurnModels.Count > MaxTurnModelsPerContext ||
                !IsNormalizedOptionalLabel(
                    pair.Value.Model,
                    AgentMetadata.MaxModelLength) ||
                !IsNormalizedOptionalLabel(
                    pair.Value.Provider,
                    AgentMetadata.MaxProviderLength))
            {
                return null;
            }

            var turnModels = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var model in pair.Value.TurnModels)
            {
                if (string.IsNullOrWhiteSpace(model.Key) ||
                    model.Key != AgentMetadata.NormalizeLabel(
                        model.Key,
                        "unknown",
                        AgentMetadata.MaxTurnIdLength) ||
                    model.Value != AgentMetadata.NormalizeLabel(
                        model.Value,
                        "unknown",
                        AgentMetadata.MaxModelLength))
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
            SeenDedupeKeys = checkpoint.SeenDedupeKeys?.ToList() ?? [],
            Usage = usage,
            Sessions = sessions,
            ParserContexts = parserContexts,
        };
    }

    private static bool IsNormalizedOptionalLabel(
        string? value,
        int maxLength) =>
        value is null ||
        value == AgentMetadata.NormalizeOptionalLabel(value, maxLength);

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

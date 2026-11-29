using System.IO;
using System.Security.Cryptography;
using System.Text;

using SessionPaws.Adapters.Claude;
using SessionPaws.Adapters.Codex;
using SessionPaws.Core;

namespace SessionPaws.App.Services;

public sealed class AgentLogMonitor : IDisposable
{
    private const int MaxJsonLineBytes = 1024 * 1024;

    private readonly string _codexSessionsPath;
    private readonly string _claudeProjectsPath;
    private readonly DateOnly? _discoveryStartDate;
    private readonly TimeSpan _sessionIdleTimeout;
    private readonly TimeSpan _softIdleTimeout;
    private readonly object _sync = new();
    private readonly SemaphoreSlim _saveGate = new(1, 1);
    private readonly CancellationTokenSource _stopCancellation = new();
    private readonly Dictionary<string, FileCursor> _cursors = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _dirtyPaths = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _removedFileKeys = new(StringComparer.Ordinal);
    private readonly HashSet<string> _watchedRoots = new(StringComparer.OrdinalIgnoreCase);
    private readonly SessionTracker _sessionTracker;
    private readonly UsageLedger _usageLedger = new();
    private readonly ModelThemeResolver _themeResolver = new();
    private readonly MonitorStateStore _stateStore;
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly System.Threading.Timer _refreshTimer;
    private readonly System.Threading.Timer _debounceTimer;
    private MonitoringCheckpoint _checkpoint;
    private bool _checkpointDirty;
    private DateTimeOffset _lastCheckpointSave = DateTimeOffset.MinValue;
    private long _checkpointGeneration;
    private long _lastPersistedCheckpointGeneration;
    private long _checkpointWriteCount;
    private long _checkpointSaveFailureCount;
    private long _snapshotSequence;
    private int _processingScheduled;
    private bool _started;
    private int _stopRequested;
    private int _disposed;

    public AgentLogMonitor()
        : this(AgentLogMonitorOptions.CreateDefault())
    {
    }

    public AgentLogMonitor(AgentLogMonitorOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _codexSessionsPath = options.CodexSessionsPath;
        _claudeProjectsPath = options.ClaudeProjectsPath;
        _discoveryStartDate = options.DiscoveryStartDate;
        _sessionIdleTimeout = options.SessionIdleTimeout ?? TimeSpan.FromMinutes(10);
        _softIdleTimeout = options.SoftIdleTimeout ?? TimeSpan.FromSeconds(15);
        _stateStore = new MonitorStateStore(options.StatePath);
        _checkpoint = _stateStore.Load();
        _checkpointGeneration = _checkpoint.Generation;
        _lastPersistedCheckpointGeneration = _checkpoint.Generation;
        _sessionTracker = new SessionTracker(_checkpoint.SeenDedupeKeys);
        _sessionTracker.RestoreSessions(_checkpoint.Sessions);
        _usageLedger.Import(_checkpoint.Usage);

        _refreshTimer = new System.Threading.Timer(
            _ => SafeRefreshTick(),
            null,
            Timeout.Infinite,
            Timeout.Infinite);
        _debounceTimer = new System.Threading.Timer(
            _ => SafeProcessPending(),
            null,
            Timeout.Infinite,
            Timeout.Infinite);
    }

    public event EventHandler<PetSnapshot>? SnapshotChanged;

    public void Start()
    {
        ObjectDisposedException.ThrowIf(
            Volatile.Read(ref _disposed) != 0,
            this);
        if (Volatile.Read(ref _stopRequested) != 0)
        {
            throw new InvalidOperationException("The monitor has been stopped.");
        }

        if (_started)
        {
            return;
        }

        _started = true;
        EnsureWatchers();
        _refreshTimer.Change(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5));
        _ = Task.Run(SafePrimeExistingLogs);
    }

    public void RefreshNow()
    {
        if (Volatile.Read(ref _disposed) == 0 &&
            Volatile.Read(ref _stopRequested) == 0)
        {
            _ = RefreshAsync();
        }
    }

    public Task<PetSnapshot> RefreshAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(
            Volatile.Read(ref _disposed) != 0,
            this);
        if (Volatile.Read(ref _stopRequested) != 0)
        {
            throw new InvalidOperationException("The monitor has been stopped.");
        }
        return Task.Run(
            () =>
            {
                ObjectDisposedException.ThrowIf(
                    Volatile.Read(ref _disposed) != 0,
                    this);
                cancellationToken.ThrowIfCancellationRequested();
                EnsureWatchers();
                PrimeExistingLogs();
                var snapshot = CreateSnapshot();
                PublishSnapshot(snapshot);
                return snapshot;
            },
            cancellationToken);
    }

    public IReadOnlyList<UsageAggregate> GetUsage(DateOnly day)
    {
        lock (_sync)
        {
            return _usageLedger.GetDay(day);
        }
    }

    public IReadOnlyList<UsageAggregate> GetAllUsage()
    {
        lock (_sync)
        {
            return _usageLedger.Export();
        }
    }

    public long CheckpointWriteCount =>
        Interlocked.Read(ref _checkpointWriteCount);

    public long CheckpointSaveFailureCount =>
        Interlocked.Read(ref _checkpointSaveFailureCount);

    public void Stop()
    {
        if (Interlocked.Exchange(ref _stopRequested, 1) != 0)
        {
            return;
        }

        _stopCancellation.Cancel();
        _refreshTimer.Change(Timeout.Infinite, Timeout.Infinite);
        _debounceTimer.Change(Timeout.Infinite, Timeout.Infinite);
        FileSystemWatcher[] watchers;
        lock (_sync)
        {
            watchers = _watchers.ToArray();
            _watchers.Clear();
            _watchedRoots.Clear();
        }

        foreach (var watcher in watchers)
        {
            watcher.EnableRaisingEvents = false;
            watcher.Dispose();
        }

        SaveCheckpoint(force: true);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        Stop();
        _refreshTimer.Dispose();
        _debounceTimer.Dispose();
        _stopCancellation.Dispose();
        // In-flight callbacks may still hold this gate briefly. The semaphore
        // has no unmanaged handle of its own and will be reclaimed with the
        // monitor, so disposing it here would create a shutdown race.
    }

    private void SafeRefreshTick()
    {
        if (Volatile.Read(ref _stopRequested) != 0)
        {
            return;
        }

        try
        {
            EnsureWatchers();
            RemoveMissingCursors();
            ReconcileKnownFiles();
            SaveCheckpoint(force: false);
            PublishSnapshot();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Timer callbacks must never terminate the process.
        }
    }

    private void SafeProcessPending()
    {
        if (Volatile.Read(ref _stopRequested) != 0)
        {
            return;
        }

        try
        {
            ProcessPending();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // A bad file must not take down the desktop pet.
        }
    }

    private void SafePrimeExistingLogs()
    {
        if (Volatile.Read(ref _stopRequested) != 0)
        {
            return;
        }

        try
        {
            PrimeExistingLogs();
            PublishSnapshot();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Keep the last known state if startup indexing fails.
        }
    }

    private void EnsureWatchers()
    {
        lock (_sync)
        {
            AddWatcherIfNeeded(_codexSessionsPath);
            AddWatcherIfNeeded(_claudeProjectsPath);
        }
    }

    private void AddWatcherIfNeeded(string path)
    {
        if (!Directory.Exists(path) || !_watchedRoots.Add(path))
        {
            return;
        }

        try
        {
            var watcher = new FileSystemWatcher(path)
            {
                IncludeSubdirectories = true,
                Filter = "*.jsonl",
                NotifyFilter = NotifyFilters.FileName |
                               NotifyFilters.LastWrite |
                               NotifyFilters.Size |
                               NotifyFilters.CreationTime,
                EnableRaisingEvents = true,
            };
            watcher.Created += Watcher_Changed;
            watcher.Changed += Watcher_Changed;
            watcher.Deleted += Watcher_Changed;
            watcher.Renamed += Watcher_Renamed;
            watcher.Error += Watcher_Error;
            _watchers.Add(watcher);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            _watchedRoots.Remove(path);
        }
    }

    private void Watcher_Changed(object sender, FileSystemEventArgs e)
    {
        ScheduleProcessing(e.FullPath);
    }

    private void Watcher_Renamed(object sender, RenamedEventArgs e)
    {
        ScheduleProcessing(e.FullPath);
    }

    private void Watcher_Error(object sender, ErrorEventArgs e)
    {
        lock (_sync)
        {
            foreach (var path in _cursors.Keys)
            {
                _dirtyPaths.Add(path);
            }
        }

        ScheduleProcessing();
    }

    private void ScheduleProcessing(string? path = null)
    {
        if (!string.IsNullOrWhiteSpace(path))
        {
            lock (_sync)
            {
                _dirtyPaths.Add(path);
            }
        }

        if (Interlocked.Exchange(ref _processingScheduled, 1) == 0)
        {
            _debounceTimer.Change(TimeSpan.FromMilliseconds(300), Timeout.InfiniteTimeSpan);
        }
    }

    private void ReconcileKnownFiles()
    {
        var discoveryStart = GetDiscoveryStart();
        foreach (var file in EnumerateLogFiles())
        {
            try
            {
                var info = new FileInfo(file);
                var shouldSchedule = false;
                lock (_sync)
                {
                    if (_cursors.TryGetValue(file, out var cursor))
                    {
                        var retryDue = cursor.RetryCount > 0 &&
                                       DateTimeOffset.UtcNow >= cursor.NextRetryAt;
                        shouldSchedule =
                            retryDue ||
                            (cursor.LastObservedLength != info.Length ||
                             cursor.LastObservedWriteTimeUtc != info.LastWriteTimeUtc);
                    }
                    else
                    {
                        shouldSchedule = info.LastWriteTime >= discoveryStart;
                    }
                }

                if (shouldSchedule)
                {
                    ScheduleProcessing(file);
                }
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException)
            {
                // A transient stat failure is retried by a later reconciliation.
            }
        }
    }

    private void PrimeExistingLogs()
    {
        var discoveryStart = GetDiscoveryStart();
        var files = EnumerateLogFiles()
            .Where(path =>
            {
                try
                {
                    return File.GetLastWriteTime(path) >= discoveryStart;
                }
                catch (Exception exception) when (
                    exception is IOException or UnauthorizedAccessException)
                {
                    return false;
                }
            })
            .OrderBy(GetFallbackTimestamp)
            .ToArray();

        foreach (var file in files)
        {
            lock (_sync)
            {
                ProcessFileUpdates(file);
            }
        }

        RemoveMissingCursors();
        SaveCheckpoint(force: true);
    }

    private void ProcessPending()
    {
        Interlocked.Exchange(ref _processingScheduled, 0);
        string[] dirtyPaths;
        lock (_sync)
        {
            dirtyPaths = _dirtyPaths.ToArray();
            _dirtyPaths.Clear();
        }

        var changed = false;
        foreach (var path in dirtyPaths)
        {
            lock (_sync)
            {
                if (File.Exists(path))
                {
                    changed |= ProcessFileUpdates(path);
                }
                else
                {
                    changed |= RemoveCursor(path);
                }
            }
        }

        if (changed)
        {
            SaveCheckpoint(force: false);
        }

        PublishSnapshot();
    }

    private IEnumerable<string> EnumerateLogFiles()
    {
        foreach (var root in new[] { _codexSessionsPath, _claudeProjectsPath })
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            var pendingDirectories = new Stack<string>();
            pendingDirectories.Push(root);
            while (pendingDirectories.Count > 0)
            {
                var currentDirectory = pendingDirectories.Pop();
                string[] files;
                string[] directories;
                try
                {
                    files = Directory.GetFiles(currentDirectory, "*.jsonl");
                    directories = Directory.GetDirectories(currentDirectory);
                }
                catch (Exception exception) when (
                    exception is IOException or
                        UnauthorizedAccessException or
                        ArgumentException)
                {
                    continue;
                }

                foreach (var file in files)
                {
                    yield return file;
                }

                foreach (var directory in directories)
                {
                    try
                    {
                        if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) == 0)
                        {
                            pendingDirectories.Push(directory);
                        }
                    }
                    catch (Exception exception) when (
                        exception is IOException or UnauthorizedAccessException)
                    {
                        // A disappearing or unreadable child is revisited later.
                    }
                }
            }
        }
    }

    private bool ProcessFileUpdates(string path)
    {
        var cursor = GetOrCreateCursor(path);
        if (DateTimeOffset.UtcNow < cursor.NextRetryAt)
        {
            return false;
        }

        try
        {
            var info = new FileInfo(path);
            var fingerprint = GetFileFingerprint(path);
            var reset = false;
            if (cursor.Fingerprint is not null &&
                fingerprint is not null &&
                !string.Equals(cursor.Fingerprint, fingerprint, StringComparison.Ordinal))
            {
                cursor = CreateCursor(path, useSavedOffset: false);
                _cursors[path] = cursor;
                reset = true;
            }

            var originalOffset = cursor.Offset;
            var fallbackTimestamp = GetFallbackTimestamp(path);
            var result = JsonlTailReader.VisitCompleteLines(
                path,
                cursor.Offset,
                (line, lineOffset) =>
                    ApplyParsedLine(
                        cursor,
                        path,
                        line,
                        lineOffset,
                        fallbackTimestamp,
                        fingerprint),
                maxLineBytes: MaxJsonLineBytes,
                cancellationToken: _stopCancellation.Token);
            cursor.Offset = result.NextOffset;
            cursor.Fingerprint = fingerprint ?? cursor.Fingerprint;
            cursor.LastObservedLength = info.Length;
            cursor.LastObservedWriteTimeUtc = info.LastWriteTimeUtc;
            cursor.RetryCount = 0;
            cursor.NextRetryAt = DateTimeOffset.MinValue;
            return reset ||
                   cursor.Offset != originalOffset ||
                   result.SkippedOversizedLines > 0;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException)
        {
            cursor.RetryCount = Math.Min(cursor.RetryCount + 1, 10);
            var delaySeconds = Math.Min(30, 1 << Math.Min(cursor.RetryCount, 5));
            cursor.NextRetryAt = DateTimeOffset.UtcNow.AddSeconds(delaySeconds);
            return false;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private void ApplyParsedLine(
        FileCursor cursor,
        string path,
        string line,
        long lineOffset,
        DateTimeOffset fallbackTimestamp,
        string? fingerprint)
    {
        AgentEvent? agentEvent;
        try
        {
            agentEvent = cursor.CodexParser?.ParseLine(line, fallbackTimestamp) ??
                         cursor.ClaudeParser?.ParseLine(line, fallbackTimestamp);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return;
        }

        if (agentEvent is null)
        {
            return;
        }

        if (!agentEvent.Usage.IsZero && string.IsNullOrWhiteSpace(agentEvent.DedupeKey))
        {
            var fileIdentity = fingerprint ?? cursor.Fingerprint ?? GetFileKey(path);
            agentEvent = agentEvent with
            {
                DedupeKey = $"line:{fileIdentity}:{lineOffset}",
            };
        }

        agentEvent = agentEvent with
        {
            SessionId = NormalizeSessionId(agentEvent.Agent, agentEvent.SessionId),
            DedupeKey = string.IsNullOrWhiteSpace(agentEvent.DedupeKey)
                ? null
                : NormalizeDedupeKey(agentEvent.DedupeKey),
        };
        if (!_sessionTracker.Apply(agentEvent))
        {
            return;
        }

        _usageLedger.Add(agentEvent);
        _checkpointDirty = true;
    }

    private FileCursor GetOrCreateCursor(
        string path,
        bool useSavedOffset = true)
    {
        if (_cursors.TryGetValue(path, out var cursor))
        {
            return cursor;
        }

        cursor = CreateCursor(path, useSavedOffset);
        _cursors[path] = cursor;
        return cursor;
    }

    private FileCursor CreateCursor(string path, bool useSavedOffset)
    {
        var fileName = Path.GetFileNameWithoutExtension(path);
        var isCodex = IsUnderRoot(path, _codexSessionsPath);
        var cursor = isCodex
            ? new FileCursor(new CodexEventParser(fileName))
            : new FileCursor(claudeParser: new ClaudeEventParser(fileName));
        cursor.Fingerprint = GetFileFingerprint(path);

        var fileKey = GetFileKey(path);
        var savedFingerprintMatches =
            !_checkpoint.FileFingerprints.TryGetValue(fileKey, out var savedFingerprint) ||
            string.IsNullOrWhiteSpace(cursor.Fingerprint) ||
            string.Equals(
                savedFingerprint,
                cursor.Fingerprint,
                StringComparison.Ordinal);
        if (useSavedOffset &&
            savedFingerprintMatches &&
            _checkpoint.FileOffsets.TryGetValue(fileKey, out var savedOffset) &&
            savedOffset > 0)
        {
            cursor.Offset = savedOffset;
            if (_checkpoint.ParserContexts.TryGetValue(fileKey, out var parserContext) &&
                parserContext.Agent == (isCodex ? AgentKind.Codex : AgentKind.ClaudeCode))
            {
                RestoreParserContext(cursor, parserContext);
            }
            else
            {
                WarmUpParser(path, cursor, _stopCancellation.Token);
            }
        }

        try
        {
            var info = new FileInfo(path);
            cursor.LastObservedLength = info.Length;
            cursor.LastObservedWriteTimeUtc = info.LastWriteTimeUtc;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException)
        {
            cursor.NextRetryAt = DateTimeOffset.UtcNow.AddSeconds(1);
        }

        return cursor;
    }

    private static void WarmUpParser(
        string path,
        FileCursor cursor,
        CancellationToken cancellationToken)
    {
        try
        {
            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(
                stream,
                Encoding.UTF8,
                detectEncodingFromByteOrderMarks: true);
            var fallbackTimestamp = GetFallbackTimestamp(path);
            for (var lineNumber = 0;
                 lineNumber < 100 && stream.Position < 64 * 1024;
                 lineNumber++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var line = reader.ReadLine();
                if (line is null)
                {
                    break;
                }

                try
                {
                    _ = cursor.CodexParser?.ParseLine(line, fallbackTimestamp) ??
                        cursor.ClaudeParser?.ParseLine(line, fallbackTimestamp);
                }
                catch (Exception exception) when (exception is not OutOfMemoryException)
                {
                    // Warm-up is best effort; normal updates still validate.
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Shutdown stops best-effort parser warm-up.
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // The next update retries parsing.
        }
    }

    private static void RestoreParserContext(
        FileCursor cursor,
        PersistedParserContext context)
    {
        if (cursor.CodexParser is not null)
        {
            cursor.CodexParser.RestoreContext(context);
        }
        else
        {
            cursor.ClaudeParser?.RestoreContext(context);
        }
    }

    private static PersistedParserContext ExportParserContext(FileCursor cursor)
    {
        var context = cursor.CodexParser?.ExportContext() ??
                      cursor.ClaudeParser?.ExportContext() ??
                      new PersistedParserContext();
        context.SessionId = NormalizeSessionId(context.Agent, context.SessionId);
        context.TurnModels.Clear();
        return context;
    }

    private void SaveCheckpoint(bool force)
    {
        MonitoringCheckpoint checkpoint;
        HashSet<string> removedAtBuild;
        var now = DateTimeOffset.UtcNow;
        lock (_sync)
        {
            if (!force && !_checkpointDirty)
            {
                return;
            }

            if (!force && now - _lastCheckpointSave < TimeSpan.FromSeconds(5))
            {
                return;
            }

            var cutoff = DateOnly.FromDateTime(DateTime.Today.AddDays(-60));
            removedAtBuild = _removedFileKeys.ToHashSet(StringComparer.Ordinal);
            var fileOffsets = _checkpoint.FileOffsets
                .Where(pair => !removedAtBuild.Contains(pair.Key))
                .ToDictionary(
                    static pair => pair.Key,
                    static pair => pair.Value,
                    StringComparer.Ordinal);
            var fileFingerprints = _checkpoint.FileFingerprints
                .Where(pair => !removedAtBuild.Contains(pair.Key))
                .ToDictionary(
                    static pair => pair.Key,
                    static pair => pair.Value,
                    StringComparer.Ordinal);
            var parserContexts = _checkpoint.ParserContexts
                .Where(pair => !removedAtBuild.Contains(pair.Key))
                .ToDictionary(
                    static pair => pair.Key,
                    static pair => pair.Value,
                    StringComparer.Ordinal);
            foreach (var pair in _cursors)
            {
                var fileKey = GetFileKey(pair.Key);
                fileOffsets[fileKey] = pair.Value.Offset;
                if (!string.IsNullOrWhiteSpace(pair.Value.Fingerprint))
                {
                    fileFingerprints[fileKey] = pair.Value.Fingerprint;
                }

                parserContexts[fileKey] = ExportParserContext(pair.Value);
            }

            checkpoint = new MonitoringCheckpoint
            {
                Version = 1,
                Generation = ++_checkpointGeneration,
                FileOffsets = fileOffsets,
                FileFingerprints = fileFingerprints,
                SeenDedupeKeys = _sessionTracker
                    .ExportDedupeKeys()
                    .ToList(),
                Sessions = _sessionTracker.ExportSessions().ToList(),
                ParserContexts = parserContexts,
                Usage = _usageLedger
                    .Export()
                    .Where(aggregate => aggregate.Day >= cutoff)
                    .ToList(),
            };
            _lastCheckpointSave = now;
            _checkpointDirty = false;
        }

        if (!force && !_saveGate.Wait(0))
        {
            lock (_sync)
            {
                _checkpointDirty = true;
            }

            return;
        }

        if (force)
        {
            _saveGate.Wait();
        }

        try
        {
            if (checkpoint.Generation <= _lastPersistedCheckpointGeneration)
            {
                return;
            }

            _stateStore.Save(checkpoint);
            Interlocked.Increment(ref _checkpointWriteCount);
            _checkpoint = checkpoint;
            _lastPersistedCheckpointGeneration = checkpoint.Generation;
            lock (_sync)
            {
                _removedFileKeys.ExceptWith(removedAtBuild);
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Interlocked.Increment(ref _checkpointSaveFailureCount);
            // Accounting continues in memory; the next save can recover.
            lock (_sync)
            {
                _checkpointDirty = true;
            }
        }
        finally
        {
            _saveGate.Release();
        }
    }

    private static string NormalizeSessionId(AgentKind agent, string sessionId)
    {
        if (AgentMetadata.IsNormalizedSha256(sessionId))
        {
            return sessionId;
        }

        var boundedSessionId = AgentMetadata.NormalizeLabel(
            sessionId,
            "unknown",
            AgentMetadata.MaxSessionIdLength);
        var hash = SHA256.HashData(
            Encoding.UTF8.GetBytes($"{agent}:{boundedSessionId}"));
        return $"sha256:{Convert.ToHexString(hash)}";
    }

    private static string NormalizeDedupeKey(string dedupeKey)
    {
        if (AgentMetadata.IsNormalizedSha256(dedupeKey))
        {
            return dedupeKey;
        }

        var boundedDedupeKey = AgentMetadata.NormalizeLabel(
            dedupeKey,
            "unknown",
            AgentMetadata.MaxResponseIdLength * 2);
        var hash = SHA256.HashData(
            Encoding.UTF8.GetBytes(boundedDedupeKey));
        return $"sha256:{Convert.ToHexString(hash)}";
    }

    private void RemoveMissingCursors()
    {
        lock (_sync)
        {
            var missing = _cursors.Keys
                .Where(path => !File.Exists(path))
                .ToArray();
            foreach (var path in missing)
            {
                _ = RemoveCursor(path);
            }
        }
    }

    private bool RemoveCursor(string path)
    {
        if (!_cursors.Remove(path))
        {
            return false;
        }

        _removedFileKeys.Add(GetFileKey(path));
        _checkpointDirty = true;
        return true;
    }

    private static bool IsUnderRoot(string path, string root)
    {
        var normalizedPath = Path.GetFullPath(path);
        var normalizedRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) +
                             Path.DirectorySeparatorChar;
        return normalizedPath.StartsWith(
            normalizedRoot,
            StringComparison.OrdinalIgnoreCase);
    }

    private static string? GetFileFingerprint(string path)
    {
        try
        {
            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            const int fingerprintWindow = 64 * 1024;
            var prefix = new byte[Math.Min(
                fingerprintWindow,
                checked((int)Math.Min(stream.Length, fingerprintWindow)))];
            var read = stream.ReadAtLeast(
                prefix,
                prefix.Length,
                throwOnEndOfStream: false);
            var creationTime = File.GetCreationTimeUtc(path).Ticks;
            var newlineIndex = Array.IndexOf(prefix, (byte)'\n', 0, read);
            var hashLength = newlineIndex >= 0 ? newlineIndex + 1 : read;
            var hash = SHA256.HashData(prefix.AsSpan(0, hashLength));
            var kind = newlineIndex >= 0 ? "line" : "prefix";
            return $"{creationTime}:{kind}:{Convert.ToHexString(hash)[..16]}";
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string GetFileKey(string path)
    {
        var fullPath = Path.GetFullPath(path);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(fullPath));
        return Convert.ToHexString(hash)[..32];
    }

    private static DateTimeOffset GetFallbackTimestamp(string path)
    {
        try
        {
            return File.GetLastWriteTimeUtc(path);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException)
        {
            return DateTimeOffset.UtcNow;
        }
    }

    private DateTime GetDiscoveryStart()
    {
        return _discoveryStartDate?.ToDateTime(TimeOnly.MinValue) ?? DateTime.Today;
    }

    private void PublishSnapshot(PetSnapshot? snapshot = null)
    {
        var handlers = SnapshotChanged;
        if (handlers is null)
        {
            return;
        }

        var currentSnapshot = snapshot ?? CreateSnapshot();
        foreach (EventHandler<PetSnapshot> handler in
                 handlers.GetInvocationList())
        {
            try
            {
                handler(this, currentSnapshot);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                // One UI subscriber must not stop monitoring for all callers.
            }
        }
    }

    private PetSnapshot CreateSnapshot()
    {
        var now = DateTimeOffset.Now;
        lock (_sync)
        {
            var sequence = Interlocked.Increment(ref _snapshotSequence);
            var sessions = _sessionTracker.Snapshot(now, _sessionIdleTimeout);
            var mostRecent = sessions.FirstOrDefault();
            var displaySession = sessions.FirstOrDefault(
                static session => !string.IsNullOrWhiteSpace(session.Model)) ?? mostRecent;
            var skinId = displaySession is null
                ? "generic"
                : _themeResolver.Resolve(displaySession.Model, displaySession.Provider, displaySession.Agent);
            var today = DateOnly.FromDateTime(DateTime.Today);
            var todayUsage = _usageLedger.GetDay(today);
            var todayTokens = todayUsage.Sum(static item => item.Usage.TotalTokens);
            var todayCost = CostEstimator.Estimate(todayUsage);
            var lastUsage = displaySession?.LastUsage ?? TokenUsage.Zero;
            var lastTurnCost = displaySession is null || lastUsage.IsZero
                ? null
                : CostEstimator.Estimate(
                    displaySession.Agent,
                    displaySession.Model,
                    lastUsage);
            var choices = sessions
                .GroupBy(static session => session.Agent)
                .Select(group => group
                    .OrderByDescending(static session => session.LastActivity)
                    .First())
                .Select(session =>
                {
                    var sessionUsage = session.LastUsage;
                    var sessionCost =
                        sessionUsage.IsZero
                            ? null
                            : CostEstimator.Estimate(
                                session.Agent,
                                session.Model,
                                sessionUsage);
                    return new PetChoice(
                        Key: GetAgentText(session.Agent),
                        Label: $"{GetAgentText(session.Agent)} · {session.Model ?? "unknown"}",
                        SkinId: _themeResolver.Resolve(
                            session.Model,
                            session.Provider,
                            session.Agent),
                        Activity: session.Activity,
                        ActivityText: GetActivityText(session.Activity),
                        ModelText: session.Model ?? "未知模型",
                        SessionText:
                            $"{GetAgentText(session.Agent)} · {session.Provider ?? "unknown"}",
                        LastTurnTokens: sessionUsage.TotalTokens,
                        LastTurnCostUsd: sessionCost);
                })
                .ToArray();
            var displayActivity = displaySession?.Activity;
            if (displaySession is not null &&
                displayActivity is ActivityKind.Thinking or ActivityKind.Working &&
                now - displaySession.LastActivity >= _softIdleTimeout)
            {
                displayActivity = ActivityKind.Idle;
            }

            return new PetSnapshot(
                Sequence: sequence,
                ShouldShow: mostRecent is not null,
                SkinId: skinId,
                Activity: displayActivity ?? ActivityKind.Idle,
                ActivityText: GetActivityText(displayActivity),
                ModelText: displaySession?.Model ?? "等待 Agent 活动",
                SessionText: displaySession is null
                    ? "后台监听中"
                    : $"{GetAgentText(displaySession.Agent)} · {displaySession.Provider ?? "unknown"}",
                TodayTokens: todayTokens,
                TodayCostUsd: todayCost,
                LastTurnTokens: lastUsage.TotalTokens,
                LastTurnCostUsd: lastTurnCost,
                SessionCount: Math.Max(1, sessions.Count),
                IsDesktopPresence: false,
                Choices: choices);
        }
    }

    private static string GetActivityText(ActivityKind? activity) =>
        activity switch
        {
            ActivityKind.Thinking => "正在思考",
            ActivityKind.Working => "正在工作",
            ActivityKind.Waiting => "等待操作",
            ActivityKind.Done => "任务完成",
            ActivityKind.Error => "发生错误",
            ActivityKind.Limit => "额度不足",
            ActivityKind.Idle => "准备就绪",
            _ => "等待 Agent",
        };

    private static string GetAgentText(AgentKind agent) =>
        agent switch
        {
            AgentKind.ClaudeCode => "Claude Code",
            AgentKind.Codex => "Codex",
            _ => "Agent",
        };

    private sealed class FileCursor
    {
        public FileCursor(
            CodexEventParser? codexParser = null,
            ClaudeEventParser? claudeParser = null)
        {
            CodexParser = codexParser;
            ClaudeParser = claudeParser;
        }

        public CodexEventParser? CodexParser { get; }

        public ClaudeEventParser? ClaudeParser { get; }

        public long Offset { get; set; }

        public string? Fingerprint { get; set; }

        public long LastObservedLength { get; set; }

        public DateTime LastObservedWriteTimeUtc { get; set; }

        public int RetryCount { get; set; }

        public DateTimeOffset NextRetryAt { get; set; } = DateTimeOffset.MinValue;

    }
}

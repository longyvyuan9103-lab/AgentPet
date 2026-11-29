namespace SessionPaws.Core;

public sealed class SessionTracker
{
    public const int MaxRetainedSessions = 2048;
    private const int MaxDedupeKeys = 100_000;

    private readonly Dictionary<(AgentKind Agent, string SessionId), SessionState> _sessions = [];
    private readonly HashSet<string> _seenDedupeKeys = new(StringComparer.Ordinal);
    private readonly Queue<string> _dedupeOrder = new();

    public SessionTracker(IEnumerable<string>? seenDedupeKeys = null)
    {
        if (seenDedupeKeys is null)
        {
            return;
        }

        foreach (var key in seenDedupeKeys)
        {
            if (_seenDedupeKeys.Add(key))
            {
                _dedupeOrder.Enqueue(key);
            }
        }
    }

    public void RestoreSessions(IEnumerable<SessionState>? sessions)
    {
        _sessions.Clear();
        if (sessions is null)
        {
            return;
        }

        foreach (var session in sessions
                     .Where(static session => session is not null)
                     .OrderBy(static session => session.LastActivity)
                     .TakeLast(MaxRetainedSessions))
        {
            _sessions[(session.Agent, session.SessionId)] = session;
        }
    }

    public bool Apply(AgentEvent agentEvent)
    {
        ArgumentNullException.ThrowIfNull(agentEvent);

        if (!string.IsNullOrWhiteSpace(agentEvent.DedupeKey))
        {
            if (!_seenDedupeKeys.Add(agentEvent.DedupeKey))
            {
                return false;
            }

            _dedupeOrder.Enqueue(agentEvent.DedupeKey);
            while (_dedupeOrder.Count > MaxDedupeKeys)
            {
                _seenDedupeKeys.Remove(_dedupeOrder.Dequeue());
            }
        }

        var key = (agentEvent.Agent, agentEvent.SessionId);
        if (_sessions.TryGetValue(key, out var state))
        {
            _sessions[key] = state.Apply(agentEvent);
            return true;
        }

        TrimToLimit(reserveOne: true);
        _sessions[key] = new SessionState(
            agentEvent.Agent,
            agentEvent.SessionId,
            agentEvent.Model,
            agentEvent.Provider,
            agentEvent.Activity,
            agentEvent.Usage,
            agentEvent.Usage,
            agentEvent.Timestamp,
            agentEvent.Detail);

        return true;
    }

    public IReadOnlyList<SessionState> Snapshot(
        DateTimeOffset now,
        TimeSpan idleTimeout)
    {
        var cutoff = now - idleTimeout;
        var retentionCutoff = now - TimeSpan.FromHours(24);
        foreach (var key in _sessions
                     .Where(pair => pair.Value.LastActivity < retentionCutoff)
                     .Select(static pair => pair.Key)
                     .ToArray())
        {
            _sessions.Remove(key);
        }
        TrimToLimit();

        return _sessions.Values
            .Where(state => state.LastActivity >= cutoff)
            .OrderByDescending(static state => state.LastActivity)
            .ToArray();
    }

    public SessionState? GetMostRecent()
    {
        return _sessions.Values
            .OrderByDescending(static state => state.LastActivity)
            .FirstOrDefault();
    }

    public IReadOnlyList<string> ExportDedupeKeys()
    {
        return _dedupeOrder.ToArray();
    }

    public IReadOnlyList<SessionState> ExportSessions()
    {
        return _sessions.Values
            .OrderByDescending(static state => state.LastActivity)
            .Take(MaxRetainedSessions)
            .ToArray();
    }

    private void TrimToLimit(bool reserveOne = false)
    {
        var limit = reserveOne ? MaxRetainedSessions - 1 : MaxRetainedSessions;
        while (_sessions.Count > limit)
        {
            var oldest = _sessions.MinBy(static pair => pair.Value.LastActivity);
            _sessions.Remove(oldest.Key);
        }
    }
}

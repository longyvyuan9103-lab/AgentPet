namespace SessionPaws.Core;

public sealed record UsageAggregate(
    DateOnly Day,
    AgentKind Agent,
    string Provider,
    string Model,
    TokenUsage Usage);

public sealed class UsageLedger
{
    public const int MaxAggregateKeys = 4096;
    public const int MaxDedupeKeys = 100_000;

    private readonly record struct AggregateKey(
        DateOnly Day,
        AgentKind Agent,
        string Provider,
        string Model);

    private readonly Dictionary<AggregateKey, TokenUsage> _usage = [];
    private readonly Dictionary<AggregateKey, HashSet<string>> _dedupe = [];
    private readonly Queue<(AggregateKey Key, string Value)> _dedupeOrder = [];

    public bool Add(AgentEvent agentEvent, TimeZoneInfo? timeZone = null)
    {
        ArgumentNullException.ThrowIfNull(agentEvent);

        if (agentEvent.Usage.IsZero || !agentEvent.Usage.IsValid)
        {
            return false;
        }

        var effectiveTimeZone = timeZone ?? TimeZoneInfo.Local;
        var localTimestamp = TimeZoneInfo.ConvertTime(agentEvent.Timestamp, effectiveTimeZone);
        var day = DateOnly.FromDateTime(localTimestamp.DateTime);
        var provider = AgentMetadata.NormalizeLabel(
            agentEvent.Provider,
            "unknown",
            AgentMetadata.MaxProviderLength);
        var model = AgentMetadata.NormalizeLabel(
            agentEvent.Model,
            "unknown",
            AgentMetadata.MaxModelLength);
        var key = new AggregateKey(day, agentEvent.Agent, provider, model);
        if (!_usage.ContainsKey(key) && _usage.Count >= MaxAggregateKeys)
        {
            key = new AggregateKey(day, agentEvent.Agent, "other", "other");
            if (!_usage.ContainsKey(key))
            {
                var oldest = _usage.MinBy(static pair => pair.Key.Day);
                _usage.Remove(oldest.Key);
                _dedupe.Remove(oldest.Key);
            }
        }

        if (!string.IsNullOrWhiteSpace(agentEvent.DedupeKey))
        {
            if (!_dedupe.TryGetValue(key, out var seen))
            {
                seen = new HashSet<string>(StringComparer.Ordinal);
                _dedupe[key] = seen;
            }

            if (!seen.Add(agentEvent.DedupeKey))
            {
                return false;
            }

            _dedupeOrder.Enqueue((key, agentEvent.DedupeKey));
            while (_dedupeOrder.Count > MaxDedupeKeys)
            {
                var oldest = _dedupeOrder.Dequeue();
                if (_dedupe.TryGetValue(oldest.Key, out var oldestSet))
                {
                    oldestSet.Remove(oldest.Value);
                    if (oldestSet.Count == 0)
                    {
                        _dedupe.Remove(oldest.Key);
                    }
                }
            }
        }

        var usage = agentEvent.Usage.Sanitize();
        _usage[key] = _usage.TryGetValue(key, out var current)
            ? current.Add(usage)
            : usage;
        return true;
    }

    public IReadOnlyList<UsageAggregate> GetDay(DateOnly day)
    {
        return _usage
            .Where(pair => pair.Key.Day == day)
            .Select(pair => new UsageAggregate(
                pair.Key.Day,
                pair.Key.Agent,
                pair.Key.Provider,
                pair.Key.Model,
                pair.Value))
            .OrderByDescending(static item => item.Usage.TotalTokens)
            .ToArray();
    }

    public IReadOnlyList<UsageAggregate> Export()
    {
        return _usage
            .Select(pair => new UsageAggregate(
                pair.Key.Day,
                pair.Key.Agent,
                pair.Key.Provider,
                pair.Key.Model,
                pair.Value))
            .ToArray();
    }

    public void Import(IEnumerable<UsageAggregate> aggregates)
    {
        _usage.Clear();
        _dedupe.Clear();
        _dedupeOrder.Clear();
        foreach (var aggregate in aggregates
                     .Where(static aggregate =>
                         aggregate is not null && aggregate.Usage.IsValid)
                     .OrderByDescending(static aggregate => aggregate.Day)
                     .Take(MaxAggregateKeys))
        {
            var key = new AggregateKey(
                aggregate.Day,
                aggregate.Agent,
                AgentMetadata.NormalizeLabel(
                    aggregate.Provider,
                    "unknown",
                    AgentMetadata.MaxProviderLength),
                AgentMetadata.NormalizeLabel(
                    aggregate.Model,
                    "unknown",
                    AgentMetadata.MaxModelLength));
            _usage[key] = aggregate.Usage.Sanitize();
        }
    }
}

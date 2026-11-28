namespace AgentPet.Core;

public sealed record UsageAggregate(
    DateOnly Day,
    AgentKind Agent,
    string Provider,
    string Model,
    TokenUsage Usage);

public sealed class UsageLedger
{
    private readonly Dictionary<(DateOnly Day, AgentKind Agent, string Provider, string Model), TokenUsage> _usage = [];
    private readonly Dictionary<(DateOnly Day, AgentKind Agent, string Provider, string Model), HashSet<string>> _dedupe = [];

    public bool Add(AgentEvent agentEvent, TimeZoneInfo? timeZone = null)
    {
        ArgumentNullException.ThrowIfNull(agentEvent);

        if (agentEvent.Usage.IsZero)
        {
            return false;
        }

        var effectiveTimeZone = timeZone ?? TimeZoneInfo.Local;
        var localTimestamp = TimeZoneInfo.ConvertTime(agentEvent.Timestamp, effectiveTimeZone);
        var day = DateOnly.FromDateTime(localTimestamp.DateTime);
        var provider = string.IsNullOrWhiteSpace(agentEvent.Provider) ? "unknown" : agentEvent.Provider;
        var model = string.IsNullOrWhiteSpace(agentEvent.Model) ? "unknown" : agentEvent.Model;
        var key = (day, agentEvent.Agent, provider, model);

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
        }

        _usage[key] = _usage.TryGetValue(key, out var current)
            ? current.Add(agentEvent.Usage)
            : agentEvent.Usage;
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
        foreach (var aggregate in aggregates)
        {
            var key = (
                aggregate.Day,
                aggregate.Agent,
                aggregate.Provider,
                aggregate.Model);
            _usage[key] = aggregate.Usage;
        }
    }
}
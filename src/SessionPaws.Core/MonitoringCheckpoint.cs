namespace SessionPaws.Core;

public sealed class MonitoringCheckpoint
{
    public int Version { get; set; } = 1;

    public long Generation { get; set; }

    public Dictionary<string, long> FileOffsets { get; set; } = new(StringComparer.Ordinal);

    public Dictionary<string, string> FileFingerprints { get; set; } =
        new(StringComparer.Ordinal);

    public List<string> SeenDedupeKeys { get; set; } = [];

    public List<UsageAggregate> Usage { get; set; } = [];

    public List<SessionState> Sessions { get; set; } = [];

    public Dictionary<string, PersistedParserContext> ParserContexts { get; set; } =
        new(StringComparer.Ordinal);
}

public sealed class PersistedParserContext
{
    public AgentKind Agent { get; set; }

    public string SessionId { get; set; } = string.Empty;

    public string? Model { get; set; }

    public string? Provider { get; set; }

    public Dictionary<string, string> TurnModels { get; set; } =
        new(StringComparer.Ordinal);
}
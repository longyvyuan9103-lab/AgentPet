namespace SessionPaws.Core;

public sealed record AgentEvent(
    AgentKind Agent,
    string SessionId,
    string? TurnId,
    string? Model,
    string? Provider,
    ActivityKind Activity,
    TokenUsage Usage,
    DateTimeOffset Timestamp,
    string? Detail = null,
    string? DedupeKey = null);
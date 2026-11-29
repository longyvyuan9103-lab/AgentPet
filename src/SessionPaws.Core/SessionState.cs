namespace SessionPaws.Core;

public sealed record SessionState(
    AgentKind Agent,
    string SessionId,
    string? Model,
    string? Provider,
    ActivityKind Activity,
    TokenUsage Usage,
    TokenUsage LastUsage,
    DateTimeOffset LastActivity,
    string? Detail)
{
    public SessionState Apply(AgentEvent agentEvent)
    {
        ArgumentNullException.ThrowIfNull(agentEvent);

        return this with
        {
            Model = string.IsNullOrWhiteSpace(agentEvent.Model) ? Model : agentEvent.Model,
            Provider = string.IsNullOrWhiteSpace(agentEvent.Provider) ? Provider : agentEvent.Provider,
            Activity = agentEvent.Activity,
            Usage = Usage.Add(agentEvent.Usage),
            LastUsage = agentEvent.Usage.IsZero ? LastUsage : agentEvent.Usage,
            LastActivity = agentEvent.Timestamp > LastActivity
                ? agentEvent.Timestamp
                : LastActivity,
            Detail = agentEvent.Detail,
        };
    }
}

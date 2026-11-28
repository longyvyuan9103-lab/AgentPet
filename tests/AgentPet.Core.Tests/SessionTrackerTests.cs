using AgentPet.Core;

namespace AgentPet.Core.Tests;

public sealed class SessionTrackerTests
{
    [Fact]
    public void Apply_IgnoresDuplicateDedupeKey()
    {
        var tracker = new SessionTracker();
        var timestamp = DateTimeOffset.Parse("2026-11-24T12:00:00+08:00");
        var agentEvent = new AgentEvent(
            AgentKind.Codex,
            "session-1",
            "turn-1",
            "deepseek-flash",
            "custom",
            ActivityKind.Working,
            new TokenUsage(10, 2, 0, 3, 1, 13),
            timestamp,
            DedupeKey: "response-1");

        Assert.True(tracker.Apply(agentEvent));
        Assert.False(tracker.Apply(agentEvent));

        var state = Assert.Single(tracker.Snapshot(timestamp, TimeSpan.FromMinutes(5)));
        Assert.Equal(13, state.Usage.TotalTokens);
        Assert.Equal("deepseek-flash", state.Model);
    }

    [Fact]
    public void Snapshot_ExcludesSessionsOlderThanIdleTimeout()
    {
        var tracker = new SessionTracker();
        var timestamp = DateTimeOffset.Parse("2026-11-24T12:00:00+08:00");
        tracker.Apply(new AgentEvent(
            AgentKind.ClaudeCode,
            "session-1",
            null,
            "claude-sonnet-5-5",
            "anthropic",
            ActivityKind.Working,
            TokenUsage.Zero,
            timestamp));

        Assert.Empty(tracker.Snapshot(timestamp.AddMinutes(3), TimeSpan.FromMinutes(2)));
    }

    [Fact]
    public void Apply_TracksLastResponseUsageSeparatelyFromSessionTotal()
    {
        var tracker = new SessionTracker();
        var timestamp = DateTimeOffset.Parse("2026-11-24T12:00:00+08:00");
        tracker.Apply(new AgentEvent(
            AgentKind.Codex,
            "session-1",
            "turn-1",
            "deepseek-flash",
            "custom",
            ActivityKind.Working,
            new TokenUsage(10, 2, 0, 3, 1, 13),
            timestamp));
        tracker.Apply(new AgentEvent(
            AgentKind.Codex,
            "session-1",
            "turn-1",
            "deepseek-flash",
            "custom",
            ActivityKind.Idle,
            TokenUsage.Zero,
            timestamp.AddSeconds(1)));

        var state = Assert.Single(tracker.Snapshot(
            timestamp.AddSeconds(2),
            TimeSpan.FromMinutes(5)));

        Assert.Equal(13, state.Usage.TotalTokens);
        Assert.Equal(13, state.LastUsage.TotalTokens);
    }
}
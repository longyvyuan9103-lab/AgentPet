using SessionPaws.Core;

namespace SessionPaws.Core.Tests;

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

    [Fact]
    public void Apply_OlderTimestampDoesNotMoveLastActivityBackwards()
    {
        var tracker = new SessionTracker();
        var latest = DateTimeOffset.Parse("2026-11-24T12:01:00+08:00");
        tracker.Apply(new AgentEvent(
            AgentKind.Codex,
            "session-1",
            "turn-1",
            "deepseek-flash",
            "custom",
            ActivityKind.Working,
            new TokenUsage(1, 0, 0, 1, 0, 2),
            latest));

        tracker.Apply(new AgentEvent(
            AgentKind.Codex,
            "session-1",
            "turn-0",
            "deepseek-flash",
            "custom",
            ActivityKind.Idle,
            TokenUsage.Zero,
            latest.AddMinutes(-10)));

        var state = Assert.Single(tracker.Snapshot(
            latest.AddSeconds(1),
            TimeSpan.FromMinutes(5)));
        Assert.Equal(latest, state.LastActivity);
    }

    [Fact]
    public void Apply_RetainsOnlyBoundedNumberOfSessions()
    {
        var tracker = new SessionTracker();
        var start = DateTimeOffset.Parse("2026-11-24T12:00:00+08:00");

        for (var index = 0;
             index < SessionTracker.MaxRetainedSessions + 20;
             index++)
        {
            tracker.Apply(new AgentEvent(
                AgentKind.Codex,
                $"session-{index}",
                null,
                "deepseek-flash",
                "custom",
                ActivityKind.Idle,
                new TokenUsage(1, 0, 0, 1, 0, 2),
                start.AddSeconds(index)));
        }

        var sessions = tracker.ExportSessions();
        Assert.Equal(SessionTracker.MaxRetainedSessions, sessions.Count);
        Assert.DoesNotContain(
            sessions,
            static session => session.SessionId == "session-0");
        Assert.Contains(
            sessions,
            session => session.SessionId ==
                       $"session-{SessionTracker.MaxRetainedSessions + 19}");
    }
}

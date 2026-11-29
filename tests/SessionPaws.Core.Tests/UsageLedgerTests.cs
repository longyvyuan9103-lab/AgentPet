using SessionPaws.Core;

namespace SessionPaws.Core.Tests;

public sealed class UsageLedgerTests
{
    [Fact]
    public void Add_AggregatesByLocalDayAndModelWithoutDuplicates()
    {
        var ledger = new UsageLedger();
        var timeZone = TimeZoneInfo.CreateCustomTimeZone(
            "UTC+08",
            TimeSpan.FromHours(8),
            "UTC+08",
            "UTC+08");
        var timestamp = DateTimeOffset.Parse("2026-11-24T00:30:00+08:00");
        var agentEvent = new AgentEvent(
            AgentKind.Codex,
            "session-1",
            "turn-1",
            "deepseek-flash",
            "custom",
            ActivityKind.Working,
            new TokenUsage(100, 50, 0, 20, 5, 120),
            timestamp,
            DedupeKey: "response-1");

        Assert.True(ledger.Add(agentEvent, timeZone));
        Assert.False(ledger.Add(agentEvent, timeZone));

        var aggregate = Assert.Single(ledger.GetDay(new DateOnly(2026, 11, 24)));
        Assert.Equal("deepseek-flash", aggregate.Model);
        Assert.Equal(120, aggregate.Usage.TotalTokens);
    }

    [Fact]
    public void Import_ReplacesExistingAggregates()
    {
        var ledger = new UsageLedger();
        ledger.Import(
        [
            new UsageAggregate(
                new DateOnly(2026, 11, 24),
                AgentKind.Codex,
                "custom",
                "deepseek-flash",
                new TokenUsage(50, 10, 0, 5, 0, 55)),
        ]);

        ledger.Import(
        [
            new UsageAggregate(
                new DateOnly(2026, 11, 24),
                AgentKind.Codex,
                "custom",
                "deepseek-flash",
                new TokenUsage(100, 20, 0, 10, 0, 110)),
        ]);

        var aggregate = Assert.Single(ledger.GetDay(new DateOnly(2026, 11, 24)));
        Assert.Equal(110, aggregate.Usage.TotalTokens);
    }

    [Fact]
    public void Add_RejectsNegativeTokenUsage()
    {
        var ledger = new UsageLedger();
        var added = ledger.Add(new AgentEvent(
            AgentKind.Codex,
            "session-1",
            "turn-1",
            "deepseek-flash",
            "custom",
            ActivityKind.Working,
            new TokenUsage(-1, 0, 0, 1, 0, 1),
            DateTimeOffset.Parse("2026-11-24T12:00:00+08:00")));

        Assert.False(added);
        Assert.Empty(ledger.Export());
    }

    [Fact]
    public void Add_BoundsAggregateKeysAndMetadataLength()
    {
        var ledger = new UsageLedger();
        var day = DateTimeOffset.Parse("2026-11-24T12:00:00+08:00");
        var longModel = new string('m', AgentMetadata.MaxModelLength - 5);

        for (var index = 0;
             index < UsageLedger.MaxAggregateKeys + 8;
             index++)
        {
            Assert.True(ledger.Add(new AgentEvent(
                AgentKind.Codex,
                "session-1",
                null,
                $"{longModel}-{index:D4}",
                "provider",
                ActivityKind.Working,
                new TokenUsage(1, 0, 0, 1, 0, 2),
                day)));
        }

        var aggregates = ledger.GetDay(new DateOnly(2026, 11, 24));
        Assert.True(aggregates.Count <= UsageLedger.MaxAggregateKeys);
        Assert.All(
            aggregates,
            aggregate => Assert.True(
                aggregate.Model.Length <= AgentMetadata.MaxModelLength));
    }
}

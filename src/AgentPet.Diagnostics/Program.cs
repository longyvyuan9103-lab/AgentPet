using System.Text.Json;

using AgentPet.App.Services;

try
{
    await RunAsync(args);
}
catch (Exception exception) when (exception is not OutOfMemoryException)
{
    await Console.Error.WriteLineAsync(
        $"AgentPet diagnostics failed: {exception.GetType().Name}: {exception.Message}");
    Environment.ExitCode = 1;
}

static async Task RunAsync(string[] args)
{
    var positionalArgs = args
        .Where(static arg => !arg.StartsWith("--", StringComparison.Ordinal))
        .ToArray();
    var includeHistory = args.Contains("--include-history", StringComparer.Ordinal);
    var options = AgentLogMonitorOptions.CreateDefault();
    if (positionalArgs.Length >= 2)
    {
        options = options with
        {
            CodexSessionsPath = positionalArgs[0],
            ClaudeProjectsPath = positionalArgs[1],
        };
    }

    var statePath = positionalArgs.Length >= 3
        ? positionalArgs[2]
        : Path.Combine(
            Path.GetTempPath(),
            "agentpet-diagnostics",
            $"state-{Environment.ProcessId}-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}.json");
    options = options with { StatePath = statePath };
    if (includeHistory)
    {
        options = options with { DiscoveryStartDate = DateOnly.MinValue };
    }

    using var monitor = new AgentLogMonitor(options);
    var snapshot = await monitor.RefreshAsync();
    var todayUsage = monitor.GetUsage(DateOnly.FromDateTime(DateTime.Today));
    var usageByAgent = todayUsage
        .GroupBy(static item => item.Agent)
        .Select(group => new
        {
            Agent = group.Key.ToString(),
            Tokens = group.Sum(static item => item.Usage.TotalTokens),
            Models = group.Select(static item => item.Model).Distinct().ToArray(),
        })
        .ToArray();
    var allUsageByAgent = monitor
        .GetAllUsage()
        .GroupBy(static item => item.Agent)
        .Select(group => new
        {
            Agent = group.Key.ToString(),
            Tokens = group.Sum(static item => item.Usage.TotalTokens),
            Days = group
                .OrderBy(static item => item.Day)
                .Select(static item => new
                {
                    item.Day,
                    Tokens = item.Usage.TotalTokens,
                    item.Model,
                })
                .ToArray(),
        })
        .ToArray();
    Console.WriteLine(JsonSerializer.Serialize(new
    {
        snapshot.ShouldShow,
        snapshot.SkinId,
        snapshot.ActivityText,
        snapshot.ModelText,
        snapshot.SessionText,
        snapshot.TodayTokens,
        snapshot.TodayCostUsd,
        snapshot.LastTurnTokens,
        snapshot.LastTurnCostUsd,
        snapshot.SessionCount,
        snapshot.Sequence,
        monitor.CheckpointWriteCount,
        options.CodexSessionsPath,
        options.ClaudeProjectsPath,
        statePath,
        usageByAgent,
        allUsageByAgent,
    }));
}

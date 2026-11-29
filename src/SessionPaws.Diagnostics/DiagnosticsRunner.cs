using System.Text.Json;

using SessionPaws.App.Services;

namespace SessionPaws.Diagnostics;

public static class DiagnosticsRunner
{
    public static async Task<int> RunAsync(
        string[] args,
        TextWriter stdout,
        TextWriter stderr,
        string? generatedStateRoot = null)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);

        try
        {
            await RunCoreAsync(args, stdout, generatedStateRoot);
            return 0;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            await stderr.WriteLineAsync(DescribeFailure(exception));
            return 1;
        }
    }

    public static string DescribeFailure(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return $"SessionPaws diagnostics failed: {exception.GetType().Name}";
    }

    private static async Task RunCoreAsync(
        string[] args,
        TextWriter stdout,
        string? generatedStateRoot)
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

        var hasExplicitStatePath = positionalArgs.Length >= 3;
        var effectiveStateRoot = generatedStateRoot ??
                                 Path.Combine(
                                     Path.GetTempPath(),
                                     "sessionpaws-diagnostics");
        var statePath = hasExplicitStatePath
            ? positionalArgs[2]
            : Path.Combine(
                effectiveStateRoot,
                $"state-{Environment.ProcessId}-{DateTimeOffset.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.json");
        options = options with { StatePath = statePath };
        if (includeHistory)
        {
            options = options with { DiscoveryStartDate = DateOnly.MinValue };
        }

        try
        {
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
            await stdout.WriteLineAsync(JsonSerializer.Serialize(new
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
                monitor.CheckpointSaveFailureCount,
                CodexSessionsAvailable = Directory.Exists(options.CodexSessionsPath),
                ClaudeProjectsAvailable = Directory.Exists(options.ClaudeProjectsPath),
                StateStorage = hasExplicitStatePath ? "explicit" : "temporary",
                usageByAgent,
                allUsageByAgent,
            }));
        }
        finally
        {
            if (!hasExplicitStatePath)
            {
                TryDeleteGeneratedState(statePath, effectiveStateRoot);
            }
        }
    }

    private static void TryDeleteGeneratedState(
        string statePath,
        string generatedStateRoot)
    {
        try
        {
            var fullStatePath = Path.GetFullPath(statePath);
            var fullRoot = Path.TrimEndingDirectorySeparator(
                               Path.GetFullPath(generatedStateRoot)) +
                           Path.DirectorySeparatorChar;
            if (!fullStatePath.StartsWith(
                    fullRoot,
                    StringComparison.OrdinalIgnoreCase) ||
                !Path.GetFileName(fullStatePath).StartsWith(
                    "state-",
                    StringComparison.Ordinal))
            {
                return;
            }

            if (File.Exists(fullStatePath))
            {
                File.Delete(fullStatePath);
            }

            var directory = Path.GetDirectoryName(fullStatePath);
            if (directory is not null &&
                Directory.Exists(directory) &&
                !Directory.EnumerateFileSystemEntries(directory).Any())
            {
                Directory.Delete(directory);
            }
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException)
        {
            // Diagnostic cleanup must not hide the report or its exit status.
        }
    }
}

using System.Text.Json.Nodes;
using System.Text.Json;

using SessionPaws.App.Services;
using SessionPaws.Core;

namespace SessionPaws.App.Tests;

public sealed class AgentLogMonitorTests
{
    [Fact]
    public async Task Restart_ResumesFromCheckpointWithoutDoubleCounting()
    {
        var directory = CreateSandbox();
        try
        {
            var logPath = Path.Combine(directory, "codex", "sessions", "session.jsonl");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            File.WriteAllText(logPath, BuildCodexLog("response-1", 120));
            var options = BuildOptions(directory);

            using (var first = new AgentLogMonitor(options))
            {
                var snapshot = await first.RefreshAsync();
                Assert.True(snapshot.ShouldShow);
                Assert.Equal("deepseek-flash", snapshot.ModelText);
                Assert.Equal(120, snapshot.TodayTokens);
            }

            using (var second = new AgentLogMonitor(options))
            {
                var snapshot = await second.RefreshAsync();
                Assert.Equal(120, snapshot.TodayTokens);
                Assert.True(snapshot.ShouldShow);
                Assert.Equal("deepseek-flash", snapshot.ModelText);
            }

            File.AppendAllText(logPath, BuildCodexLog("response-2", 50));
            using (var third = new AgentLogMonitor(options))
            {
                var snapshot = await third.RefreshAsync();
                Assert.Equal(170, snapshot.TodayTokens);
                Assert.True(snapshot.ShouldShow);
                Assert.Equal("deepseek-flash", snapshot.ModelText);
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Refresh_IgnoresMalformedLinesAndKeepsValidUsage()
    {
        var directory = CreateSandbox();
        try
        {
            var logPath = Path.Combine(directory, "codex", "sessions", "session.jsonl");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            File.WriteAllText(
                logPath,
                "[]\n123\n" + BuildCodexLog("response-1", 120));

            using var monitor = new AgentLogMonitor(BuildOptions(directory));
            var snapshot = await monitor.RefreshAsync();

            Assert.Equal(120, snapshot.TodayTokens);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Refresh_DoesNotCountIncompleteFinalLineUntilCompleted()
    {
        var directory = CreateSandbox();
        try
        {
            var logPath = Path.Combine(directory, "codex", "sessions", "session.jsonl");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            var completePrefix =
                """{"type":"session_meta","payload":{"id":"session-1","model_provider":"custom"}}""" + "\n" +
                """{"type":"turn_context","payload":{"turn_id":"turn-1","model":"deepseek-flash"}}""" + "\n";
            var usageLine =
                """{"type":"token_usage_record","payload":{"session_id":"session-1","turn_id":"turn-1","response_id":"response-1","usage":{"input_tokens":100,"cached_input_tokens":50,"cache_write_input_tokens":0,"output_tokens":20,"reasoning_output_tokens":5,"total_tokens":120}}}""";
            File.WriteAllText(logPath, completePrefix + usageLine[..20]);
            var options = BuildOptions(directory);

            using (var first = new AgentLogMonitor(options))
            {
                var snapshot = await first.RefreshAsync();
                Assert.Equal(0, snapshot.TodayTokens);
            }

            File.AppendAllText(logPath, usageLine[20..] + "\n");
            using (var second = new AgentLogMonitor(options))
            {
                var snapshot = await second.RefreshAsync();
                Assert.Equal(120, snapshot.TodayTokens);
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Refresh_DoesNotPersistPromptContentOrAbsolutePaths()
    {
        var directory = CreateSandbox();
        try
        {
            var logPath = Path.Combine(directory, "codex", "sessions", "private-session.jsonl");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            File.WriteAllText(
                logPath,
                """{"type":"response_item","payload":{"content":"private sentinel"}}""" + "\n" +
                BuildCodexLog("response-1", 120));
            var statePath = Path.Combine(directory, "state", "monitor-state.json");

            using (var monitor = new AgentLogMonitor(BuildOptions(directory)))
            {
                await monitor.RefreshAsync();
            }

            var stateText = File.ReadAllText(statePath);
            Assert.DoesNotContain("private sentinel", stateText, StringComparison.Ordinal);
            Assert.DoesNotContain(directory, stateText, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("private-session.jsonl", stateText, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Refresh_BoundsUntrustedIdentifiersBeforeCheckpoint()
    {
        var directory = CreateSandbox();
        try
        {
            var logPath = Path.Combine(directory, "codex", "sessions", "session.jsonl");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            var longSession = "sha256:" + new string('x', 1000);
            var longModel = new string('m', 300);
            var longProvider = new string('p', 200);
            var lines = new[]
            {
                JsonSerializer.Serialize(new
                {
                    type = "session_meta",
                    payload = new
                    {
                        id = longSession,
                        model_provider = longProvider,
                    },
                }),
                JsonSerializer.Serialize(new
                {
                    type = "turn_context",
                    payload = new
                    {
                        turn_id = "turn-1",
                        model = longModel,
                    },
                }),
                """{"type":"token_usage_record","payload":{"turn_id":"turn-1","response_id":"response-1","usage":{"input_tokens":10,"output_tokens":5,"total_tokens":15}}}""",
            };
            File.WriteAllText(logPath, string.Join('\n', lines) + "\n");
            var statePath = Path.Combine(directory, "state", "monitor-state.json");

            using (var monitor = new AgentLogMonitor(BuildOptions(directory)))
            {
                await monitor.RefreshAsync();
            }

            var stateText = File.ReadAllText(statePath);
            var state = JsonNode.Parse(stateText)!;
            var session = state["sessions"]![0]!;
            var sessionId = session["sessionId"]!.GetValue<string>();
            var model = session["model"]!.GetValue<string>();
            var provider = session["provider"]!.GetValue<string>();

            Assert.Matches("^sha256:[0-9A-F]{64}$", sessionId);
            Assert.Equal(AgentMetadata.MaxModelLength, model.Length);
            Assert.Equal(AgentMetadata.MaxProviderLength, provider.Length);
            Assert.DoesNotContain(longSession, stateText, StringComparison.Ordinal);
            Assert.DoesNotContain(longModel, stateText, StringComparison.Ordinal);
            Assert.DoesNotContain(longProvider, stateText, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Restart_PreservesLatestParserModelBeyondWarmupPrefix()
    {
        var directory = CreateSandbox();
        try
        {
            var logPath = Path.Combine(directory, "codex", "sessions", "session.jsonl");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            var builder = new System.Text.StringBuilder();
            builder.AppendLine(
                """{"type":"session_meta","payload":{"id":"session-1","model_provider":"custom"}}""");
            for (var index = 0; index < 105; index++)
            {
                builder.AppendLine("""{"type":"response_item","payload":{}}""");
            }

            builder.AppendLine(
                """{"type":"turn_context","payload":{"turn_id":"turn-latest","model":"deepseek-latest"}}""");
            builder.AppendLine(BuildUsageLine("response-1", "turn-latest", 120));
            File.WriteAllText(logPath, builder.ToString());
            var options = BuildOptions(directory);

            using (var first = new AgentLogMonitor(options))
            {
                var snapshot = await first.RefreshAsync();
                Assert.Equal("deepseek-latest", snapshot.ModelText);
                Assert.Equal(120, snapshot.TodayTokens);
            }

            File.AppendAllText(logPath, BuildUsageLine("response-2", "turn-latest", 50));
            using (var second = new AgentLogMonitor(options))
            {
                var snapshot = await second.RefreshAsync();
                Assert.Equal("deepseek-latest", snapshot.ModelText);
                Assert.Equal(170, snapshot.TodayTokens);
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Restart_FallbackDedupeKeyUsesStableByteOffset()
    {
        var directory = CreateSandbox();
        try
        {
            var logPath = Path.Combine(directory, "codex", "sessions", "session.jsonl");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            File.WriteAllText(
                logPath,
                """
                {"type":"session_meta","payload":{"id":"session-1","model_provider":"custom"}}
                {"type":"turn_context","payload":{"turn_id":"turn-1","model":"deepseek-flash"}}
                {"type":"token_usage_record","payload":{"session_id":"session-1","turn_id":"turn-1","usage":{"input_tokens":100,"output_tokens":20,"total_tokens":120}}}
                """ + "\n");
            var options = BuildOptions(directory);

            using (var first = new AgentLogMonitor(options))
            {
                var snapshot = await first.RefreshAsync();
                Assert.Equal(120, snapshot.TodayTokens);
            }

            var statePath = Path.Combine(directory, "state", "monitor-state.json");
            var state = JsonNode.Parse(File.ReadAllText(statePath))!.AsObject();
            state["fileOffsets"] = new JsonObject();
            File.WriteAllText(
                statePath,
                state.ToJsonString(new System.Text.Json.JsonSerializerOptions
                {
                    WriteIndented = true,
                }));
            Assert.Empty(new MonitorStateStore(statePath).Load().FileOffsets);

            using (var second = new AgentLogMonitor(options))
            {
                var snapshot = await second.RefreshAsync();
                Assert.Equal(120, snapshot.TodayTokens);
                Assert.True(snapshot.ShouldShow);
            }

            state = JsonNode.Parse(File.ReadAllText(statePath))!.AsObject();
            state["fileOffsets"] = new JsonObject();
            state["seenDedupeKeys"] = new JsonArray();
            File.WriteAllText(
                statePath,
                state.ToJsonString(new System.Text.Json.JsonSerializerOptions
                {
                    WriteIndented = true,
                }));

            // Control case: clearing the key proves the cursor re-read from zero;
            // 240 is intentionally not the production dedupe expectation.
            using (var third = new AgentLogMonitor(options))
            {
                var snapshot = await third.RefreshAsync();
                Assert.Equal(240, snapshot.TodayTokens);
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Start_ContinuousWritesPublishWithinTwoSeconds()
    {
        var directory = CreateSandbox();
        try
        {
            var codexRoot = Path.Combine(directory, "codex", "sessions");
            var claudeRoot = Path.Combine(directory, "claude", "projects");
            Directory.CreateDirectory(codexRoot);
            Directory.CreateDirectory(claudeRoot);
            var logPath = Path.Combine(codexRoot, "session.jsonl");
            File.WriteAllText(
                logPath,
                """
                {"type":"session_meta","payload":{"id":"session-1","model_provider":"custom"}}
                {"type":"turn_context","payload":{"turn_id":"turn-1","model":"deepseek-flash"}}
                """ + "\n");
            var options = BuildOptions(directory);
            using var monitor = new AgentLogMonitor(options);
            var initialSnapshot = new TaskCompletionSource<PetSnapshot>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            var updatedSnapshot = new TaskCompletionSource<PetSnapshot>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            monitor.SnapshotChanged += (_, snapshot) =>
            {
                initialSnapshot.TrySetResult(snapshot);
                if (snapshot.TodayTokens >= 120)
                {
                    updatedSnapshot.TrySetResult(snapshot);
                }
            };

            monitor.Start();
            await initialSnapshot.Task.WaitAsync(TimeSpan.FromSeconds(3));
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            using var writerCancellation = new CancellationTokenSource();
            var writer = Task.Run(
                async () =>
                {
                    for (var index = 0; index < 40; index++)
                    {
                        File.AppendAllText(
                            logPath,
                            BuildUsageLine($"response-{index}", "turn-1", 120));
                        await Task.Delay(100, writerCancellation.Token);
                    }
                },
                writerCancellation.Token);

            var updated = await updatedSnapshot.Task.WaitAsync(
                TimeSpan.FromSeconds(6));
            stopwatch.Stop();
            writerCancellation.Cancel();
            try
            {
                await writer;
            }
            catch (OperationCanceledException)
            {
                // The assertion below verifies the first debounced update.
            }

            Assert.True(updated.TodayTokens >= 120);
            Assert.True(
                stopwatch.Elapsed < TimeSpan.FromSeconds(2),
                $"Watcher update took {stopwatch.Elapsed}.");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Replacement_ResetsCursorWithoutDoubleCounting()
    {
        var directory = CreateSandbox();
        try
        {
            var logPath = Path.Combine(directory, "codex", "sessions", "session.jsonl");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            File.WriteAllText(logPath, BuildCodexLog("response-1", 120));
            using var monitor = new AgentLogMonitor(BuildOptions(directory));
            var first = await monitor.RefreshAsync();
            Assert.Equal(120, first.TodayTokens);

            var replacementPath = $"{logPath}.replacement";
            File.WriteAllText(
                replacementPath,
                """
                {"type":"session_meta","payload":{"id":"session-2","model_provider":"custom"}}
                {"type":"turn_context","payload":{"turn_id":"turn-1","model":"deepseek-flash"}}
                """ + "\n" +
                BuildUsageLine("response-1", "turn-1", 120) +
                BuildUsageLine("response-2", "turn-1", 70));
            File.Move(replacementPath, logPath, overwrite: true);

            var second = await monitor.RefreshAsync();

            Assert.Equal(190, second.TodayTokens);
            Assert.Equal("deepseek-flash", second.ModelText);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Replacement_KeylessUsageAtSameOffsetIsNotDropped()
    {
        var directory = CreateSandbox();
        try
        {
            var logPath = Path.Combine(directory, "codex", "sessions", "session.jsonl");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            File.WriteAllText(logPath, BuildKeylessCodexLog("session-1", 120));
            using var monitor = new AgentLogMonitor(BuildOptions(directory));
            var first = await monitor.RefreshAsync();
            Assert.Equal(120, first.TodayTokens);

            var replacementPath = $"{logPath}.replacement";
            File.WriteAllText(
                replacementPath,
                BuildKeylessCodexLog("session-2", 70));
            File.Move(replacementPath, logPath, overwrite: true);

            var second = await monitor.RefreshAsync();

            Assert.Equal(190, second.TodayTokens);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Restart_FileReplacedWhileClosedResetsCursor()
    {
        var directory = CreateSandbox();
        try
        {
            var logPath = Path.Combine(directory, "codex", "sessions", "session.jsonl");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            File.WriteAllText(logPath, BuildCodexLog("response-1", 120));
            var options = BuildOptions(directory);

            using (var first = new AgentLogMonitor(options))
            {
                Assert.Equal(120, (await first.RefreshAsync()).TodayTokens);
            }

            var replacementPath = $"{logPath}.replacement";
            File.WriteAllText(
                replacementPath,
                BuildKeylessCodexLog("session-2", 70) +
                string.Concat(
                    Enumerable.Repeat(
                        """{"type":"response_item","payload":{}}""" + "\n",
                        20)));
            File.Move(replacementPath, logPath, overwrite: true);

            using var second = new AgentLogMonitor(options);
            var snapshot = await second.RefreshAsync();

            Assert.Equal(190, snapshot.TodayTokens);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Fingerprint_LargeFirstLineStillDetectsReplacement()
    {
        var directory = CreateSandbox();
        try
        {
            var logPath = Path.Combine(directory, "codex", "sessions", "session.jsonl");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            File.WriteAllText(
                logPath,
                BuildLargeFirstLineCodexLog(
                    "session-1",
                    "response-1",
                    120,
                    'a'));
            var options = BuildOptions(directory);

            using (var first = new AgentLogMonitor(options))
            {
                Assert.Equal(120, (await first.RefreshAsync()).TodayTokens);
            }

            var creationTime = File.GetCreationTimeUtc(logPath);
            var replacementPath = $"{logPath}.replacement";
            File.WriteAllText(
                replacementPath,
                BuildLargeFirstLineCodexLog(
                    "session-2",
                    "response-2",
                    70,
                    'b') +
                string.Concat(
                    Enumerable.Repeat(
                        """{"type":"response_item","payload":{}}""" + "\n",
                        20)));
            File.SetCreationTimeUtc(replacementPath, creationTime);
            File.Move(replacementPath, logPath, overwrite: true);

            using var second = new AgentLogMonitor(options);
            var snapshot = await second.RefreshAsync();

            Assert.Equal(190, snapshot.TodayTokens);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Fingerprint_FirstLineWrittenInTwoChunksCountedOnce()
    {
        var directory = CreateSandbox();
        try
        {
            var logPath = Path.Combine(directory, "codex", "sessions", "session.jsonl");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            var completeLog = BuildCodexLog("response-1", 120);
            var firstNewline = completeLog.IndexOf('\n');
            var firstLine = completeLog[..(firstNewline + 1)];
            var remainder = completeLog[(firstNewline + 1)..];
            File.WriteAllText(logPath, firstLine[..50]);
            using var monitor = new AgentLogMonitor(BuildOptions(directory));

            Assert.Equal(0, (await monitor.RefreshAsync()).TodayTokens);
            File.AppendAllText(logPath, firstLine[50..] + remainder);
            Assert.Equal(120, (await monitor.RefreshAsync()).TodayTokens);
            Assert.Equal(120, (await monitor.RefreshAsync()).TodayTokens);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Restart_CheckpointWithoutFingerprintsMigratesAndResumes()
    {
        var directory = CreateSandbox();
        try
        {
            var logPath = Path.Combine(directory, "codex", "sessions", "session.jsonl");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            File.WriteAllText(logPath, BuildCodexLog("response-1", 120));
            var options = BuildOptions(directory);

            using (var first = new AgentLogMonitor(options))
            {
                Assert.Equal(120, (await first.RefreshAsync()).TodayTokens);
            }

            var statePath = options.StatePath!;
            var state = JsonNode.Parse(File.ReadAllText(statePath))!.AsObject();
            state["fileFingerprints"] = new JsonObject();
            state["seenDedupeKeys"] = new JsonArray();
            File.WriteAllText(
                statePath,
                state.ToJsonString(new System.Text.Json.JsonSerializerOptions
                {
                    WriteIndented = true,
                }));
            File.AppendAllText(logPath, BuildUsageLine("response-2", "turn-1", 50));

            using var second = new AgentLogMonitor(options);
            var snapshot = await second.RefreshAsync();

            Assert.Equal(170, snapshot.TodayTokens);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Restart_FingerprintMismatchKeyedLinesNotDoubleCounted()
    {
        var directory = CreateSandbox();
        try
        {
            var logPath = Path.Combine(directory, "codex", "sessions", "session.jsonl");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            File.WriteAllText(logPath, BuildCodexLog("response-1", 120));
            var options = BuildOptions(directory);

            using (var first = new AgentLogMonitor(options))
            {
                Assert.Equal(120, (await first.RefreshAsync()).TodayTokens);
            }

            var replacementPath = $"{logPath}.replacement";
            File.WriteAllText(
                replacementPath,
                """
                {"type":"session_meta","payload":{"id":"session-2","model_provider":"custom"}}
                {"type":"turn_context","payload":{"turn_id":"turn-1","model":"deepseek-flash"}}
                """ + "\n" +
                BuildUsageLine("response-1", "turn-1", 70) +
                string.Concat(
                    Enumerable.Repeat(
                        """{"type":"response_item","payload":{}}""" + "\n",
                        20)));
            File.Move(replacementPath, logPath, overwrite: true);

            using var second = new AgentLogMonitor(options);
            var snapshot = await second.RefreshAsync();

            Assert.Equal(120, snapshot.TodayTokens);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ClaudeMonitor_DeduplicatesMessageIdAcrossFiles()
    {
        var directory = CreateSandbox();
        try
        {
            var claudeRoot = Path.Combine(directory, "claude", "projects");
            Directory.CreateDirectory(claudeRoot);
            const string assistantRecord =
                """{"type":"assistant","sessionId":"session-a","uuid":"uuid-a","message":{"id":"msg-duplicate","model":"claude-sonnet-5-5","usage":{"input_tokens":10,"cache_creation_input_tokens":0,"cache_read_input_tokens":0,"output_tokens":5}}}""";
            File.WriteAllText(
                Path.Combine(claudeRoot, "first.jsonl"),
                assistantRecord + "\n" +
                assistantRecord.Replace(
                    "\"uuid-a\"",
                    "\"uuid-inside-file\"",
                    StringComparison.Ordinal) + "\n");
            File.WriteAllText(
                Path.Combine(claudeRoot, "second.jsonl"),
                assistantRecord.Replace(
                    "\"uuid-a\"",
                    "\"uuid-b\"",
                    StringComparison.Ordinal) + "\n");

            using var monitor = new AgentLogMonitor(BuildOptions(directory));
            var snapshot = await monitor.RefreshAsync();

            Assert.Equal("claude-sonnet-5-5", snapshot.ModelText);
            Assert.Equal(15, snapshot.TodayTokens);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ClaudeMonitor_DuplicateMessageIdUsesFirstUsage()
    {
        var directory = CreateSandbox();
        try
        {
            var claudeRoot = Path.Combine(directory, "claude", "projects");
            Directory.CreateDirectory(claudeRoot);
            const string firstRecord =
                """{"type":"assistant","sessionId":"session-a","uuid":"uuid-a","message":{"id":"msg-duplicate","model":"claude-sonnet-5-5","usage":{"input_tokens":10,"cache_creation_input_tokens":0,"cache_read_input_tokens":0,"output_tokens":5}}}""";
            const string conflictingRecord =
                """{"type":"assistant","sessionId":"session-a","uuid":"uuid-b","message":{"id":"msg-duplicate","model":"claude-sonnet-5-5","usage":{"input_tokens":100,"cache_creation_input_tokens":0,"cache_read_input_tokens":0,"output_tokens":50}}}""";
            File.WriteAllText(
                Path.Combine(claudeRoot, "duplicates.jsonl"),
                firstRecord + "\n" + conflictingRecord + "\n");

            using var monitor = new AgentLogMonitor(BuildOptions(directory));
            var snapshot = await monitor.RefreshAsync();

            Assert.Equal(15, snapshot.TodayTokens);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task DiscoveryStartDate_IncludesHistoricalClaudeUsage()
    {
        var directory = CreateSandbox();
        try
        {
            var claudeRoot = Path.Combine(directory, "claude", "projects");
            Directory.CreateDirectory(claudeRoot);
            var day = DateOnly.FromDateTime(DateTime.Today).AddDays(-1);
            var timestamp = day.ToDateTime(new TimeOnly(12, 0));
            var logPath = Path.Combine(claudeRoot, "history.jsonl");
            const string recordTemplate =
                """{"type":"assistant","timestamp":"__TIMESTAMP__","sessionId":"session-a","uuid":"uuid-a","message":{"id":"msg-history","model":"claude-sonnet-5-5","usage":{"input_tokens":10,"cache_creation_input_tokens":0,"cache_read_input_tokens":0,"output_tokens":5}}}""";
            File.WriteAllText(
                logPath,
                recordTemplate.Replace(
                    "__TIMESTAMP__",
                    timestamp.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
                    StringComparison.Ordinal) + "\n");
            File.SetLastWriteTime(logPath, timestamp);
            var options = BuildOptions(directory) with
            {
                DiscoveryStartDate = day,
            };

            using var monitor = new AgentLogMonitor(options);
            var snapshot = await monitor.RefreshAsync();

            Assert.Equal(0, snapshot.TodayTokens);
            var usage = Assert.Single(monitor.GetAllUsage());
            Assert.Equal(day, usage.Day);
            Assert.Equal(15, usage.Usage.TotalTokens);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task CheckpointPreservesMetadataForUnvisitedFiles()
    {
        var directory = CreateSandbox();
        try
        {
            var oldDay = DateOnly.FromDateTime(DateTime.Today).AddDays(-10);
            var logPath = Path.Combine(directory, "codex", "sessions", "old.jsonl");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            File.WriteAllText(logPath, BuildCodexLog("response-old", 120));
            var oldTimestamp = oldDay.ToDateTime(new TimeOnly(12, 0));
            File.SetLastWriteTime(logPath, oldTimestamp);

            var options = BuildOptions(directory) with
            {
                DiscoveryStartDate = oldDay,
            };
            using (var first = new AgentLogMonitor(options))
            {
                await first.RefreshAsync();
            }

            var statePath = options.StatePath!;
            var firstState = new MonitorStateStore(statePath).Load();
            Assert.Single(firstState.FileOffsets);
            Assert.Single(firstState.FileFingerprints);

            using (var second = new AgentLogMonitor(
                       options with
                       {
                           DiscoveryStartDate = DateOnly.FromDateTime(DateTime.Today),
                       }))
            {
                await second.RefreshAsync();
            }

            var secondState = new MonitorStateStore(statePath).Load();
            Assert.Single(secondState.FileOffsets);
            Assert.Single(secondState.FileFingerprints);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Start_UsesRetryBackoffWithoutAnotherFileChange()
    {
        var directory = CreateSandbox();
        try
        {
            var logPath = Path.Combine(directory, "codex", "sessions", "session.jsonl");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            File.WriteAllText(logPath, BuildCodexLog("response-1", 120));
            using var monitor = new AgentLogMonitor(BuildOptions(directory));
            var initialSnapshot = new TaskCompletionSource<PetSnapshot>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            var recoveredSnapshot = new TaskCompletionSource<PetSnapshot>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            monitor.SnapshotChanged += (_, snapshot) =>
            {
                initialSnapshot.TrySetResult(snapshot);
                if (snapshot.TodayTokens >= 120)
                {
                    recoveredSnapshot.TrySetResult(snapshot);
                }
            };

            using (new FileStream(
                       logPath,
                       FileMode.Open,
                       FileAccess.Read,
                       FileShare.None))
            {
                monitor.Start();
                var blocked = await initialSnapshot.Task.WaitAsync(
                    TimeSpan.FromSeconds(3));
                Assert.Equal(0, blocked.TodayTokens);
            }

            var recovered = await recoveredSnapshot.Task.WaitAsync(
                TimeSpan.FromSeconds(7));

            Assert.Equal(120, recovered.TodayTokens);
            Assert.Equal("deepseek-flash", recovered.ModelText);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ConcurrentRefreshes_PersistLatestCheckpointGeneration()
    {
        var directory = CreateSandbox();
        try
        {
            var codexRoot = Path.Combine(directory, "codex", "sessions");
            Directory.CreateDirectory(codexRoot);
            for (var index = 0; index < 5; index++)
            {
                File.WriteAllText(
                    Path.Combine(codexRoot, $"session-{index}.jsonl"),
                    BuildCodexLog($"response-{index}", 10));
            }

            var options = BuildOptions(directory);
            using (var monitor = new AgentLogMonitor(options))
            {
                var refreshes = Enumerable.Range(0, 20)
                    .Select(_ => monitor.RefreshAsync())
                    .ToArray();
                await Task.WhenAll(refreshes);
                Assert.Equal(50, monitor.GetUsage(
                    DateOnly.FromDateTime(DateTime.Today)).Sum(
                    static item => item.Usage.TotalTokens));
                Assert.True(monitor.CheckpointWriteCount > 0);
            }

            var state = new MonitorStateStore(options.StatePath!).Load();
            Assert.True(state.Generation > 0);
            Assert.Equal(50, state.Usage.Sum(static item => item.Usage.TotalTokens));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Idle_NoCheckpointWrites()
    {
        var directory = CreateSandbox();
        try
        {
            var codexRoot = Path.Combine(directory, "codex", "sessions");
            var claudeRoot = Path.Combine(directory, "claude", "projects");
            Directory.CreateDirectory(codexRoot);
            Directory.CreateDirectory(claudeRoot);
            using var monitor = new AgentLogMonitor(BuildOptions(directory));
            var initialSnapshot = new TaskCompletionSource<PetSnapshot>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            monitor.SnapshotChanged += (_, snapshot) =>
                initialSnapshot.TrySetResult(snapshot);

            monitor.Start();
            await initialSnapshot.Task.WaitAsync(TimeSpan.FromSeconds(3));
            var baseline = monitor.CheckpointWriteCount;
            await Task.Delay(TimeSpan.FromSeconds(12));

            Assert.Equal(baseline, monitor.CheckpointWriteCount);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Checkpoint_DeletedFilePrunedOnNextSave()
    {
        var directory = CreateSandbox();
        try
        {
            var logPath = Path.Combine(directory, "codex", "sessions", "session.jsonl");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            File.WriteAllText(logPath, BuildCodexLog("response-1", 120));
            var options = BuildOptions(directory);
            using (var monitor = new AgentLogMonitor(options))
            {
                await monitor.RefreshAsync();
                File.Delete(logPath);
                await monitor.RefreshAsync();
            }

            var state = new MonitorStateStore(options.StatePath!).Load();
            Assert.Empty(state.FileOffsets);
            Assert.Empty(state.FileFingerprints);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Checkpoint_WatcherDeletionIsPrunedOnShutdown()
    {
        var directory = CreateSandbox();
        try
        {
            var logPath = Path.Combine(directory, "codex", "sessions", "session.jsonl");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            File.WriteAllText(logPath, BuildCodexLog("response-1", 120));
            var options = BuildOptions(directory);
            var monitor = new AgentLogMonitor(options);
            var initialSnapshot = new TaskCompletionSource<PetSnapshot>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            monitor.SnapshotChanged += (_, snapshot) =>
                initialSnapshot.TrySetResult(snapshot);
            monitor.Start();
            await initialSnapshot.Task.WaitAsync(TimeSpan.FromSeconds(3));

            File.Delete(logPath);
            await Task.Delay(TimeSpan.FromSeconds(1));
            monitor.Dispose();

            var state = new MonitorStateStore(options.StatePath!).Load();
            Assert.Empty(state.FileOffsets);
            Assert.Empty(state.FileFingerprints);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Checkpoint_DeletedThenRecreatedPathPersistsNewCursor()
    {
        var directory = CreateSandbox();
        try
        {
            var logPath = Path.Combine(directory, "codex", "sessions", "session.jsonl");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            File.WriteAllText(logPath, BuildCodexLog("response-1", 120));
            var options = BuildOptions(directory);
            using (var monitor = new AgentLogMonitor(options))
            {
                await monitor.RefreshAsync();
                File.Delete(logPath);
                await monitor.RefreshAsync();
                File.WriteAllText(logPath, BuildCodexLog("response-2", 70));
                var snapshot = await monitor.RefreshAsync();
                Assert.Equal(190, snapshot.TodayTokens);
            }

            var state = new MonitorStateStore(options.StatePath!).Load();
            Assert.Single(state.FileOffsets);
            Assert.Single(state.FileFingerprints);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task CheckpointSaveFailure_IsCounted()
    {
        var directory = CreateSandbox();
        try
        {
            var blockedStatePath = Path.Combine(directory, "state-as-directory");
            Directory.CreateDirectory(blockedStatePath);
            var options = BuildOptions(directory) with
            {
                StatePath = blockedStatePath,
            };

            using var monitor = new AgentLogMonitor(options);
            _ = await monitor.RefreshAsync();

            Assert.True(monitor.CheckpointSaveFailureCount > 0);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Dispose_IsIdempotentAndRejectsFurtherWork()
    {
        var directory = CreateSandbox();
        try
        {
            var monitor = new AgentLogMonitor(BuildOptions(directory));
            monitor.Dispose();
            monitor.Dispose();

            Assert.Throws<ObjectDisposedException>(() => monitor.Start());
            Assert.Throws<ObjectDisposedException>(() =>
            {
                _ = monitor.RefreshAsync();
            });
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task SnapshotSubscriberFailure_DoesNotFailRefresh()
    {
        var directory = CreateSandbox();
        try
        {
            Directory.CreateDirectory(Path.Combine(directory, "codex", "sessions"));
            Directory.CreateDirectory(Path.Combine(directory, "claude", "projects"));
            using var monitor = new AgentLogMonitor(BuildOptions(directory));
            monitor.SnapshotChanged += (_, _) =>
                throw new InvalidOperationException("subscriber failure");

            var snapshot = await monitor.RefreshAsync();

            Assert.True(snapshot.Sequence > 0);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static AgentLogMonitorOptions BuildOptions(string directory) =>
        new(
            Path.Combine(directory, "codex", "sessions"),
            Path.Combine(directory, "claude", "projects"),
            Path.Combine(directory, "state", "monitor-state.json"));

    private static string CreateSandbox()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"sessionpaws-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static string BuildCodexLog(string responseId, long totalTokens)
    {
        return
            """{"type":"session_meta","payload":{"id":"session-1","model_provider":"custom"}}""" + "\n" +
            """{"type":"turn_context","payload":{"turn_id":"turn-1","model":"deepseek-flash"}}""" + "\n" +
            BuildUsageLine(responseId, "turn-1", totalTokens);
    }

    private static string BuildKeylessCodexLog(
        string sessionId,
        long totalTokens)
    {
        const string sessionTemplate =
            """{"type":"session_meta","payload":{"id":"__SESSION_ID__","model_provider":"custom"}}""";
        const string usageTemplate =
            """{"type":"token_usage_record","payload":{"session_id":"__SESSION_ID__","turn_id":"turn-1","usage":{"input_tokens":100,"output_tokens":20,"total_tokens":__TOTAL__}}}""";
        return
            sessionTemplate.Replace("__SESSION_ID__", sessionId, StringComparison.Ordinal) + "\n" +
            """{"type":"turn_context","payload":{"turn_id":"turn-1","model":"deepseek-flash"}}""" + "\n" +
            usageTemplate
                .Replace("__SESSION_ID__", sessionId, StringComparison.Ordinal)
                .Replace(
                    "__TOTAL__",
                    totalTokens.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    StringComparison.Ordinal) +
            "\n";
    }

    private static string BuildLargeFirstLineCodexLog(
        string sessionId,
        string responseId,
        long totalTokens,
        char paddingCharacter)
    {
        const string metaTemplate =
            """{"type":"session_meta","payload":{"id":"__SESSION_ID__","model_provider":"custom","padding":"__PADDING__"}}""";
        var padding = new string(paddingCharacter, 9000);
        var sessionMeta = metaTemplate
            .Replace("__SESSION_ID__", sessionId, StringComparison.Ordinal)
            .Replace("__PADDING__", padding, StringComparison.Ordinal);
        return sessionMeta + "\n" +
            """{"type":"turn_context","payload":{"turn_id":"turn-1","model":"deepseek-flash"}}""" + "\n" +
            BuildUsageLine(responseId, "turn-1", totalTokens);
    }

    private static string BuildUsageLine(
        string responseId,
        string turnId,
        long totalTokens)
    {
        const string usageTemplate =
            """{"type":"token_usage_record","payload":{"session_id":"session-1","turn_id":"__TURN_ID__","response_id":"__RESPONSE_ID__","usage":{"input_tokens":100,"cached_input_tokens":50,"cache_write_input_tokens":0,"output_tokens":20,"reasoning_output_tokens":5,"total_tokens":__TOTAL__}}}""";
        return usageTemplate
            .Replace("__TURN_ID__", turnId, StringComparison.Ordinal)
            .Replace("__RESPONSE_ID__", responseId, StringComparison.Ordinal)
            .Replace(
                "__TOTAL__",
                totalTokens.ToString(System.Globalization.CultureInfo.InvariantCulture),
                StringComparison.Ordinal) +
            "\n";
    }
}

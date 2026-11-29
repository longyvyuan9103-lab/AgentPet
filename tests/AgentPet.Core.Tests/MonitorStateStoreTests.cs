using AgentPet.Core;

namespace AgentPet.Core.Tests;

public sealed class MonitorStateStoreTests
{
    [Fact]
    public void SaveAndLoad_RoundTripsOffsetsKeysAndUsage()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"agentpet-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "state.json");
        try
        {
            var store = new MonitorStateStore(path);
            store.Save(new MonitoringCheckpoint
            {
                Generation = 17,
                FileOffsets = new Dictionary<string, long>
                {
                    ["file-hash"] = 42,
                },
                FileFingerprints = new Dictionary<string, string>
                {
                    ["file-hash"] = "123:line:ABCDEF",
                },
                SeenDedupeKeys = ["response-1"],
                Usage =
                [
                    new UsageAggregate(
                        new DateOnly(2026, 11, 24),
                        AgentKind.Codex,
                        "custom",
                        "deepseek-flash",
                        new TokenUsage(100, 80, 0, 20, 5, 120)),
                ],
            });

            var loaded = store.Load();

            Assert.Equal(17, loaded.Generation);
            Assert.Equal(42, loaded.FileOffsets["file-hash"]);
            Assert.Equal(
                "123:line:ABCDEF",
                loaded.FileFingerprints["file-hash"]);
            Assert.Contains("response-1", loaded.SeenDedupeKeys);
            Assert.Equal(120, Assert.Single(loaded.Usage).Usage.TotalTokens);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public void Load_CorruptCheckpointIsArchivedAndRebuilt()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"agentpet-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "state.json");
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, "{not-json");
            var store = new MonitorStateStore(path);

            var checkpoint = store.Load();

            Assert.Empty(checkpoint.FileOffsets);
            Assert.False(File.Exists(path));
            Assert.Single(
                Directory.EnumerateFiles(directory, "state.json.corrupt-*"));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public void Save_WhenReplacementFails_RemovesTemporaryFile()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"agentpet-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "state.json");
        try
        {
            Directory.CreateDirectory(path);
            var store = new MonitorStateStore(path);

            var exception = Record.Exception(() =>
                store.Save(new MonitoringCheckpoint()));

            Assert.NotNull(exception);
            Assert.True(exception is IOException or UnauthorizedAccessException);
            Assert.Empty(Directory.EnumerateFiles(directory, "*.tmp"));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}

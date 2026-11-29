using SessionPaws.Core;

namespace SessionPaws.Core.Tests;

public sealed class MonitorStateStoreTests
{
    [Fact]
    public void SaveAndLoad_RoundTripsOffsetsKeysAndUsage()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"sessionpaws-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "state.json");
        try
        {
            var store = new MonitorStateStore(path);
            var dedupeKey = "sha256:" + new string('A', 64);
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
                SeenDedupeKeys = [dedupeKey],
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
            Assert.Contains(dedupeKey, loaded.SeenDedupeKeys);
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
        var directory = Path.Combine(Path.GetTempPath(), $"sessionpaws-{Guid.NewGuid():N}");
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

    [Theory]
    [InlineData("""{"version":1,"sessions":null}""")]
    [InlineData("""{"version":1,"usage":null}""")]
    [InlineData("""{"version":1,"fileOffsets":null}""")]
    [InlineData("""{"version":1,"fileFingerprints":null}""")]
    [InlineData("""{"version":1,"parserContexts":null}""")]
    [InlineData("""{"version":1,"sessions":[null]}""")]
    [InlineData("""{"version":1,"usage":[null]}""")]
    [InlineData("""{"version":1,"parserContexts":{"file":null}}""")]
    [InlineData("""{"version":1,"parserContexts":{"file":{"agent":0,"sessionId":"s","turnModels":null}}}""")]
    [InlineData("""{"version":1,"seenDedupeKeys":["response-1"]}""")]
    public void Load_SemanticallyInvalidCheckpointIsArchivedAndRebuilt(
        string json)
    {
        var directory = Path.Combine(Path.GetTempPath(), $"sessionpaws-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "state.json");
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, json);
            var store = new MonitorStateStore(path);

            var checkpoint = store.Load();

            Assert.Empty(checkpoint.FileOffsets);
            Assert.Empty(checkpoint.FileFingerprints);
            Assert.Empty(checkpoint.Sessions);
            Assert.Empty(checkpoint.Usage);
            Assert.Empty(checkpoint.ParserContexts);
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
    public void Load_NullSeenDedupeKeysIsNormalizedToEmpty()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"sessionpaws-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "state.json");
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, """{"version":1,"seenDedupeKeys":null}""");
            var store = new MonitorStateStore(path);

            var checkpoint = store.Load();

            Assert.Empty(checkpoint.SeenDedupeKeys);
            Assert.True(File.Exists(path));
            Assert.Empty(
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
    public void Load_UnsupportedVersionIsArchivedWithoutOverwritingIt()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"sessionpaws-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "state.json");
        try
        {
            Directory.CreateDirectory(directory);
            const string unsupported = """{"version":2,"sessions":[]}""";
            File.WriteAllText(path, unsupported);
            var store = new MonitorStateStore(path);

            var checkpoint = store.Load();

            Assert.Equal(1, checkpoint.Version);
            Assert.False(File.Exists(path));
            var archived = Assert.Single(
                Directory.EnumerateFiles(directory, "state.json.corrupt-*"));
            Assert.Equal(unsupported, File.ReadAllText(archived));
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
    public void Load_GenerationAtMaximumIsArchived()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"sessionpaws-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "state.json");
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(
                path,
                $$"""{"version":1,"generation":{{long.MaxValue}}}""");
            var store = new MonitorStateStore(path);

            var checkpoint = store.Load();

            Assert.Equal(0, checkpoint.Generation);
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
        var directory = Path.Combine(Path.GetTempPath(), $"sessionpaws-{Guid.NewGuid():N}");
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

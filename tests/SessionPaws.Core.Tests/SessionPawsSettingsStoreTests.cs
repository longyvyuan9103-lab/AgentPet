using SessionPaws.Core;

namespace SessionPaws.Core.Tests;

public sealed class SessionPawsSettingsStoreTests
{
    [Fact]
    public void Defaults_DoNotEnableCommunitySkins()
    {
        Assert.False(new SessionPawsSettings().UseCommunitySkins);
    }

    [Fact]
    public void Normalize_IgnoresNumericKeysAndClampsStatusLines()
    {
        var longText = new string('x', 100);
        var settings = new SessionPawsSettings(
            CustomStatusLines: $"3=ignored\nworking={longText}\ndone=完成")
            .Normalize();

        var lines = settings.CustomStatusLines.Split('\n');
        Assert.Equal(2, lines.Length);
        Assert.Equal($"working={new string('x', 80)}", lines[0]);
        Assert.Equal("done=完成", lines[1]);
    }

    [Fact]
    public void SaveAndLoad_PreservesToneAndBubblePreferences()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"sessionpaws-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "settings.json");
        try
        {
            var store = new SessionPawsSettingsStore(path);
            store.Save(new SessionPawsSettings(
                PetSize: 300,
                Tone: SpeechTone.Playful,
                Nickname: "主人",
                CustomSuffix: "继续冲！",
                CustomStatusLines: "working=火力全开！",
                ShowModel: false,
                ShowSession: true,
                ShowTokens: false,
                UseCommunitySkins: false));

            var loaded = store.Load();

            Assert.Equal(300, loaded.PetSize);
            Assert.Equal(SpeechTone.Playful, loaded.Tone);
            Assert.Equal("主人", loaded.Nickname);
            Assert.Equal("working=火力全开！", loaded.CustomStatusLines);
            Assert.False(loaded.ShowModel);
            Assert.False(loaded.ShowTokens);
            Assert.False(loaded.UseCommunitySkins);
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
    public void Load_MigratesLegacySettingsWithoutDeletingTheSource()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"sessionpaws-{Guid.NewGuid():N}");
        var currentPath = Path.Combine(directory, "SessionPaws", "settings.json");
        var legacyPath = Path.Combine(directory, "AgentPet", "settings.json");
        try
        {
            new SessionPawsSettingsStore(legacyPath).Save(new SessionPawsSettings(
                PetSize: 301,
                Tone: SpeechTone.Playful,
                Nickname: "旧配置"));

            var loaded = new SessionPawsSettingsStore(currentPath, legacyPath).Load();

            Assert.Equal(301, loaded.PetSize);
            Assert.Equal(SpeechTone.Playful, loaded.Tone);
            Assert.Equal("旧配置", loaded.Nickname);
            Assert.True(File.Exists(currentPath));
            Assert.True(File.Exists(legacyPath));
            Assert.Empty(Directory.EnumerateFiles(
                directory,
                "*.migrate.tmp",
                SearchOption.AllDirectories));
            Assert.Equal(
                SpeechTone.Playful,
                new SessionPawsSettingsStore(currentPath, legacyPath).Load().Tone);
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
    public void Load_PrefersCurrentSettingsOverLegacySettings()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"sessionpaws-{Guid.NewGuid():N}");
        var currentPath = Path.Combine(directory, "SessionPaws", "settings.json");
        var legacyPath = Path.Combine(directory, "AgentPet", "settings.json");
        try
        {
            new SessionPawsSettingsStore(legacyPath).Save(
                new SessionPawsSettings(Tone: SpeechTone.Professional));
            new SessionPawsSettingsStore(currentPath).Save(
                new SessionPawsSettings(Tone: SpeechTone.Dry));

            var loaded = new SessionPawsSettingsStore(currentPath, legacyPath).Load();

            Assert.Equal(SpeechTone.Dry, loaded.Tone);
            Assert.Equal(
                SpeechTone.Professional,
                new SessionPawsSettingsStore(legacyPath).Load().Tone);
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
    public void Load_DoesNotHideACorruptCurrentSettingsFileBehindLegacySettings()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"sessionpaws-{Guid.NewGuid():N}");
        var currentPath = Path.Combine(directory, "SessionPaws", "settings.json");
        var legacyPath = Path.Combine(directory, "AgentPet", "settings.json");
        try
        {
            new SessionPawsSettingsStore(legacyPath).Save(
                new SessionPawsSettings(Tone: SpeechTone.Playful));
            Directory.CreateDirectory(Path.GetDirectoryName(currentPath)!);
            File.WriteAllText(currentPath, "{not-json");

            var loaded = new SessionPawsSettingsStore(currentPath, legacyPath).Load();

            Assert.Equal(SpeechTone.Gentle, loaded.Tone);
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
    public void Load_WhenMigrationCannotBeWrittenStillReturnsLegacySettings()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"sessionpaws-{Guid.NewGuid():N}");
        var currentPath = Path.Combine(directory, "SessionPaws", "settings.json");
        var legacyPath = Path.Combine(directory, "AgentPet", "settings.json");
        try
        {
            new SessionPawsSettingsStore(legacyPath).Save(
                new SessionPawsSettings(Tone: SpeechTone.Playful));
            Directory.CreateDirectory(currentPath);

            var loaded = new SessionPawsSettingsStore(currentPath, legacyPath).Load();

            Assert.Equal(SpeechTone.Playful, loaded.Tone);
            Assert.Empty(Directory.EnumerateFiles(
                directory,
                "*.migrate.tmp",
                SearchOption.AllDirectories));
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
        var path = Path.Combine(directory, "settings.json");
        try
        {
            Directory.CreateDirectory(path);
            var store = new SessionPawsSettingsStore(path);

            var exception = Record.Exception(() => store.Save(new SessionPawsSettings()));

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

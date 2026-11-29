using AgentPet.Core;

namespace AgentPet.Core.Tests;

public sealed class AgentPetSettingsStoreTests
{
    [Fact]
    public void Defaults_DoNotEnableCommunitySkins()
    {
        Assert.False(new AgentPetSettings().UseCommunitySkins);
    }

    [Fact]
    public void Normalize_IgnoresNumericKeysAndClampsStatusLines()
    {
        var longText = new string('x', 100);
        var settings = new AgentPetSettings(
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
        var directory = Path.Combine(Path.GetTempPath(), $"agentpet-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "settings.json");
        try
        {
            var store = new AgentPetSettingsStore(path);
            store.Save(new AgentPetSettings(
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
    public void Save_WhenReplacementFails_RemovesTemporaryFile()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"agentpet-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "settings.json");
        try
        {
            Directory.CreateDirectory(path);
            var store = new AgentPetSettingsStore(path);

            var exception = Record.Exception(() => store.Save(new AgentPetSettings()));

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

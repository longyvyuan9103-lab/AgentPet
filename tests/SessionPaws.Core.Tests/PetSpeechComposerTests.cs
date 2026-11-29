using SessionPaws.Core;

namespace SessionPaws.Core.Tests;

public sealed class PetSpeechComposerTests
{
    private readonly PetSpeechComposer _composer = new();

    [Fact]
    public void Compose_UsesToneNicknameAndSuffix()
    {
        var text = _composer.Compose(
            ActivityKind.Done,
            new SessionPawsSettings(
                Tone: SpeechTone.Playful,
                Nickname: "船长",
                CustomSuffix: "下一单继续！"));

        Assert.Equal("船长，搞定，收工！ 下一单继续！", text);
    }

    [Fact]
    public void Compose_ChangesStyleForProfessionalTone()
    {
        var text = _composer.Compose(
            ActivityKind.Working,
            new SessionPawsSettings(Tone: SpeechTone.Professional));

        Assert.Equal("正在处理", text);
    }

    [Fact]
    public void Compose_CustomStatusLineOverridesTonePreset()
    {
        var text = _composer.Compose(
            ActivityKind.Done,
            new SessionPawsSettings(
                Tone: SpeechTone.Gentle,
                Nickname: "阿洛",
                CustomStatusLines: "done=炖好一锅代码汤啦！\nerror=汤糊了。"));

        Assert.Equal("阿洛，炖好一锅代码汤啦！", text);
    }

    [Fact]
    public void Compose_NumericCustomKeyIsIgnored()
    {
        var text = _composer.Compose(
            ActivityKind.Working,
            new SessionPawsSettings(
                Tone: SpeechTone.Professional,
                CustomStatusLines: "3=invalid"));

        Assert.Equal("正在处理", text);
    }
}

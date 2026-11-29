using SessionPaws.App.Services;

namespace SessionPaws.App.Tests;

public sealed class ClaudeDesktopPresenceDetectorTests
{
    [Theory]
    [InlineData("Claude", true)]
    [InlineData("Claude - Sonnet 5.5", true)]
    [InlineData("claude", true)]
    [InlineData("Claude Code", false)]
    [InlineData("Claude Code - terminal", false)]
    [InlineData("SessionPaws 设置", false)]
    [InlineData("", false)]
    public void IsWindowTitleMatch_RecognizesDesktopOnly(
        string title,
        bool expected)
    {
        Assert.Equal(
            expected,
            ClaudeDesktopPresenceDetector.IsWindowTitleMatch(title));
    }
}
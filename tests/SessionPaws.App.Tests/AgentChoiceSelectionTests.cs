using SessionPaws.App.Services;
using SessionPaws.Core;

namespace SessionPaws.App.Tests;

public sealed class AgentChoiceSelectionTests
{
    [Fact]
    public void Apply_ManualChoiceOverridesLatestAgent()
    {
        var snapshot = new PetSnapshot(
            Sequence: 1,
            ShouldShow: true,
            SkinId: "deepseek",
            Activity: ActivityKind.Working,
            ActivityText: "正在工作",
            ModelText: "deepseek-flash",
            SessionText: "Codex · custom",
            TodayTokens: 500,
            TodayCostUsd: 1m,
            LastTurnTokens: 50,
            LastTurnCostUsd: 0.1m,
            SessionCount: 2,
            IsDesktopPresence: false,
            Choices: []);
        var claude = new PetChoice(
            Key: "ClaudeCode",
            Label: "Claude Code · claude-sonnet-5-5",
            SkinId: "claude",
            Activity: ActivityKind.Thinking,
            ActivityText: "正在思考",
            ModelText: "claude-sonnet-5-5",
            SessionText: "Claude Code · anthropic",
            LastTurnTokens: 20,
            LastTurnCostUsd: 0.03m);

        var selected = AgentChoiceSelection.Apply(snapshot, claude);

        Assert.Equal("claude", selected.SkinId);
        Assert.Equal("claude-sonnet-5-5", selected.ModelText);
        Assert.Equal(20, selected.LastTurnTokens);
        Assert.Equal(0.03m, selected.LastTurnCostUsd);
    }
}
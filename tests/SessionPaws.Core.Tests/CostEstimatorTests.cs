using SessionPaws.Core;

namespace SessionPaws.Core.Tests;

public sealed class CostEstimatorTests
{
    [Fact]
    public void Estimate_CodexCachedInputIsSubsetOfInput()
    {
        var usage = new TokenUsage(
            InputTokens: 1_000_000,
            CachedInputTokens: 200_000,
            CacheWriteInputTokens: 0,
            OutputTokens: 100_000,
            ReasoningOutputTokens: 20_000,
            TotalTokens: 1_120_000);

        var cost = CostEstimator.Estimate(
            AgentKind.Codex,
            "deepseek-flash",
            usage);

        Assert.Equal(0.2716m, cost);
    }

    [Fact]
    public void Estimate_ClaudeUsesSeparateCacheCategories()
    {
        var usage = new TokenUsage(
            InputTokens: 1_000_000,
            CachedInputTokens: 1_000_000,
            CacheWriteInputTokens: 1_000_000,
            OutputTokens: 1_000_000,
            ReasoningOutputTokens: 0,
            TotalTokens: 4_000_000);

        var cost = CostEstimator.Estimate(
            AgentKind.ClaudeCode,
            "claude-sonnet-5-5",
            usage);

        Assert.Equal(22.05m, cost);
    }

    [Fact]
    public void Estimate_UnknownModelReturnsNull()
    {
        Assert.Null(CostEstimator.Estimate(
            AgentKind.Codex,
            "custom-model",
            new TokenUsage(1, 0, 0, 1, 0, 2)));
    }
}
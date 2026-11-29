using SessionPaws.Core;

namespace SessionPaws.Core.Tests;

public sealed class ModelThemeResolverTests
{
    private readonly ModelThemeResolver _resolver = new();

    [Theory]
    [InlineData("deepseek-flash", "custom", AgentKind.Codex, "deepseek")]
    [InlineData("claude-sonnet-5-5", "custom", AgentKind.ClaudeCode, "claude")]
    [InlineData("gpt-5", "openai", AgentKind.Codex, "codex")]
    [InlineData("unknown-model", "anthropic", AgentKind.Codex, "claude")]
    [InlineData("unknown-model", "other", AgentKind.ClaudeCode, "claude")]
    [InlineData("unknown-model", "other", AgentKind.Codex, "codex")]
    [InlineData("foo-o3bar", "anthropic", AgentKind.Codex, "claude")]
    public void Resolve_UsesModelBeforeProviderAndAgent(
        string model,
        string provider,
        AgentKind agent,
        string expected)
    {
        Assert.Equal(expected, _resolver.Resolve(model, provider, agent));
    }
}
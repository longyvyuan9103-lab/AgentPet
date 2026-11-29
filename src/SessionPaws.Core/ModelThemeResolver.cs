namespace SessionPaws.Core;

public sealed class ModelThemeResolver
{
    public string Resolve(string? model, string? provider, AgentKind agent)
    {
        var modelText = model ?? string.Empty;
        if (Contains(modelText, "deepseek"))
        {
            return "deepseek";
        }

        if (Contains(modelText, "claude"))
        {
            return "claude";
        }

        if (Contains(modelText, "gpt") ||
            Contains(modelText, "codex") ||
            ContainsToken(modelText, "o3") ||
            ContainsToken(modelText, "o4"))
        {
            return "codex";
        }

        var providerText = provider ?? string.Empty;
        if (Contains(providerText, "deepseek"))
        {
            return "deepseek";
        }

        if (Contains(providerText, "anthropic"))
        {
            return "claude";
        }

        if (Contains(providerText, "openai"))
        {
            return "codex";
        }

        return agent switch
        {
            AgentKind.ClaudeCode => "claude",
            AgentKind.Codex => "codex",
            _ => "generic",
        };
    }

    private static bool Contains(string value, string token) =>
        value.Contains(token, StringComparison.OrdinalIgnoreCase);

    private static bool ContainsToken(string value, string token)
    {
        var padded = $"-{value.ToLowerInvariant()}-";
        return padded.Contains($"-{token}-", StringComparison.Ordinal);
    }
}
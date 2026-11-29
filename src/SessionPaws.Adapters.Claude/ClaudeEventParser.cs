using System.Text.Json;

using SessionPaws.Core;

namespace SessionPaws.Adapters.Claude;

public sealed class ClaudeEventParser
{
    private string _sessionId;

    public ClaudeEventParser(string? fallbackSessionId = null)
    {
        _sessionId = AgentMetadata.NormalizeLabel(
            fallbackSessionId,
            "claude-unknown",
            AgentMetadata.MaxSessionIdLength);
    }

    public AgentEvent? ParseLine(
        string line,
        DateTimeOffset fallbackTimestamp)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return null;
        }

        using var document = JsonDocument.Parse(line);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var type = root.GetStringOrNull("type");
        _sessionId = AgentMetadata.NormalizeLabel(
            root.GetStringOrNull("sessionId") ??
            root.GetStringOrNull("session_id"),
            _sessionId,
            AgentMetadata.MaxSessionIdLength);
        var timestamp = root.GetTimestampOr(fallbackTimestamp);

        if (type == "user")
        {
            var isToolResult = ContainsToolResult(root);
            return new AgentEvent(
                AgentKind.ClaudeCode,
                _sessionId,
                TurnId: null,
                Model: null,
                Provider: null,
                isToolResult ? ActivityKind.Working : ActivityKind.Thinking,
                TokenUsage.Zero,
                timestamp,
                Detail: isToolResult ? "tool-result" : "user-submit");
        }

        if (type == "result")
        {
            return new AgentEvent(
                AgentKind.ClaudeCode,
                _sessionId,
                TurnId: null,
                Model: null,
                Provider: null,
                ActivityKind.Done,
                TokenUsage.Zero,
                timestamp,
                Detail: "turn-complete");
        }

        if (type != "assistant" ||
            !root.TryGetProperty("message", out var message) ||
            message.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var model = AgentMetadata.NormalizeOptionalLabel(
            message.GetStringOrNull("model"),
            AgentMetadata.MaxModelLength);
        var usage = TokenUsage.Zero;
        if (message.TryGetProperty("usage", out var usageElement) &&
            usageElement.ValueKind == JsonValueKind.Object)
        {
            var input = usageElement.GetInt64OrDefault("input_tokens");
            var cacheCreate = usageElement.GetInt64OrDefault("cache_creation_input_tokens");
            var cacheRead = usageElement.GetInt64OrDefault("cache_read_input_tokens");
            var output = usageElement.GetInt64OrDefault("output_tokens");
            usage = new TokenUsage(
                input,
                CachedInputTokens: cacheRead,
                CacheWriteInputTokens: cacheCreate,
                OutputTokens: output,
                ReasoningOutputTokens: 0,
                TotalTokens: TokenUsage.ComputeTotal(
                    input,
                    cacheCreate,
                    cacheRead,
                    output));
        }

        var messageId = AgentMetadata.NormalizeOptionalLabel(
            message.GetStringOrNull("id") ??
            root.GetStringOrNull("uuid"),
            AgentMetadata.MaxResponseIdLength);

        return new AgentEvent(
            AgentKind.ClaudeCode,
            _sessionId,
            TurnId: null,
            Model: model,
            Provider: null,
            Activity: ActivityKind.Working,
            Usage: usage,
            Timestamp: timestamp,
            Detail: "model-response",
            DedupeKey: string.IsNullOrWhiteSpace(messageId)
                ? null
                : $"claude:{messageId}");
    }

    public PersistedParserContext ExportContext()
    {
        return new PersistedParserContext
        {
            Agent = AgentKind.ClaudeCode,
            SessionId = _sessionId,
        };
    }

    public void RestoreContext(PersistedParserContext context)
    {
        _sessionId = string.IsNullOrWhiteSpace(context.SessionId)
            ? "claude-unknown"
            : context.SessionId;
    }

    private static bool ContainsToolResult(JsonElement root)
    {
        if (!root.TryGetProperty("message", out var message) ||
            message.ValueKind != JsonValueKind.Object ||
            !message.TryGetProperty("content", out var content) ||
            content.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        foreach (var item in content.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Object &&
                string.Equals(
                    item.GetStringOrNull("type"),
                    "tool_result",
                    StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

}

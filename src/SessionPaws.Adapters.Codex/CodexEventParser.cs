using System.Text.Json;

using SessionPaws.Core;

namespace SessionPaws.Adapters.Codex;

public sealed class CodexEventParser
{
    private readonly Dictionary<string, string> _turnModels = new(StringComparer.Ordinal);
    private readonly Queue<string> _turnOrder = new();
    private string? _sessionModel;
    private string? _provider;
    private string _sessionId;

    public CodexEventParser(string? fallbackSessionId = null)
    {
        _sessionId = AgentMetadata.NormalizeLabel(
            fallbackSessionId,
            "codex-unknown",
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
        if (string.IsNullOrWhiteSpace(type) ||
            !root.TryGetProperty("payload", out var payload) ||
            payload.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var timestamp = root.GetTimestampOr(fallbackTimestamp);

        switch (type)
        {
            case "session_meta":
                return ParseSessionMeta(payload, timestamp);
            case "turn_context":
                return ParseTurnContext(payload, timestamp);
            case "token_usage_record":
                return ParseTokenUsage(payload, timestamp);
            default:
                return null;
        }
    }

    public PersistedParserContext ExportContext()
    {
        return new PersistedParserContext
        {
            Agent = AgentKind.Codex,
            SessionId = _sessionId,
            Model = _sessionModel,
            Provider = _provider,
            TurnModels = new Dictionary<string, string>(_turnModels, StringComparer.Ordinal),
        };
    }

    public void RestoreContext(PersistedParserContext context)
    {
        _sessionId = string.IsNullOrWhiteSpace(context.SessionId)
            ? "codex-unknown"
            : context.SessionId;
        _sessionModel = context.Model;
        _provider = context.Provider;
        _turnModels.Clear();
        _turnOrder.Clear();
        foreach (var pair in context.TurnModels)
        {
            _turnModels[pair.Key] = pair.Value;
            _turnOrder.Enqueue(pair.Key);
        }
    }

    private AgentEvent? ParseSessionMeta(
        JsonElement payload,
        DateTimeOffset timestamp)
    {
        _sessionId = AgentMetadata.NormalizeLabel(
            payload.GetStringOrNull("id") ??
            payload.GetStringOrNull("session_id"),
            _sessionId,
            AgentMetadata.MaxSessionIdLength);
        _provider = AgentMetadata.NormalizeOptionalLabel(
            payload.GetStringOrNull("model_provider") ?? _provider,
            AgentMetadata.MaxProviderLength);

        return null;
    }

    private AgentEvent ParseTurnContext(
        JsonElement payload,
        DateTimeOffset timestamp)
    {
        var turnId = AgentMetadata.NormalizeOptionalLabel(
            payload.GetStringOrNull("turn_id"),
            AgentMetadata.MaxTurnIdLength);
        var model = AgentMetadata.NormalizeOptionalLabel(
            payload.GetStringOrNull("model"),
            AgentMetadata.MaxModelLength);
        if (!string.IsNullOrWhiteSpace(model))
        {
            _sessionModel = model;
            if (!string.IsNullOrWhiteSpace(turnId))
            {
                var isNewTurn = !_turnModels.ContainsKey(turnId);
                _turnModels[turnId] = model;
                if (isNewTurn)
                {
                    _turnOrder.Enqueue(turnId);
                    while (_turnOrder.Count > 10_000)
                    {
                        _turnModels.Remove(_turnOrder.Dequeue());
                    }
                }
            }
        }

        return new AgentEvent(
            AgentKind.Codex,
            _sessionId,
            turnId,
            string.IsNullOrWhiteSpace(model) ? _sessionModel : model,
            _provider,
            ActivityKind.Idle,
            TokenUsage.Zero,
            timestamp,
            Detail: "model-context");
    }

    private AgentEvent ParseTokenUsage(
        JsonElement payload,
        DateTimeOffset timestamp)
    {
        if (!payload.TryGetProperty("usage", out var usageElement) ||
            usageElement.ValueKind != JsonValueKind.Object)
        {
            return new AgentEvent(
                AgentKind.Codex,
                _sessionId,
                payload.GetStringOrNull("turn_id"),
                _sessionModel,
                _provider,
                ActivityKind.Working,
                TokenUsage.Zero,
                timestamp);
        }

        var turnId = AgentMetadata.NormalizeOptionalLabel(
            payload.GetStringOrNull("turn_id"),
            AgentMetadata.MaxTurnIdLength);
        var model = !string.IsNullOrWhiteSpace(turnId) &&
                    _turnModels.TryGetValue(turnId, out var turnModel)
            ? turnModel
            : _sessionModel;
        var input = usageElement.GetInt64OrDefault("input_tokens");
        var cachedInput = usageElement.GetInt64OrDefault("cached_input_tokens");
        var cacheWrite = usageElement.GetInt64OrDefault("cache_write_input_tokens");
        var output = usageElement.GetInt64OrDefault("output_tokens");
        var reasoning = usageElement.GetInt64OrDefault("reasoning_output_tokens");
        var total = usageElement.GetInt64OrDefault("total_tokens");
        if (total == 0)
        {
            total = TokenUsage.ComputeTotal(input, cacheWrite, output);
        }
        var usage = new TokenUsage(
            input,
            cachedInput,
            cacheWrite,
            output,
            reasoning,
            total);
        var responseId = AgentMetadata.NormalizeOptionalLabel(
            payload.GetStringOrNull("response_id"),
            AgentMetadata.MaxResponseIdLength);

        return new AgentEvent(
            AgentKind.Codex,
            _sessionId,
            turnId,
            model,
            _provider,
            ActivityKind.Working,
            usage,
            timestamp,
            Detail: "model-response",
            DedupeKey: string.IsNullOrWhiteSpace(responseId)
                ? null
                : $"codex:{responseId}");
    }
}

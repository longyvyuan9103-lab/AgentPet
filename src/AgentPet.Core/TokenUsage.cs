namespace AgentPet.Core;

/// <summary>
/// Provider-normalized usage for one model response.
/// Cached input is reported separately for diagnostics, while TotalTokens is
/// taken from the provider total when available or computed by the adapter.
/// </summary>
public readonly record struct TokenUsage(
    long InputTokens,
    long CachedInputTokens,
    long CacheWriteInputTokens,
    long OutputTokens,
    long ReasoningOutputTokens,
    long TotalTokens)
{
    public static TokenUsage Zero { get; } = new(0, 0, 0, 0, 0, 0);

    public bool IsZero =>
        InputTokens == 0 &&
        CachedInputTokens == 0 &&
        CacheWriteInputTokens == 0 &&
        OutputTokens == 0 &&
        ReasoningOutputTokens == 0 &&
        TotalTokens == 0;

    public TokenUsage Add(TokenUsage other) =>
        new(
            InputTokens + other.InputTokens,
            CachedInputTokens + other.CachedInputTokens,
            CacheWriteInputTokens + other.CacheWriteInputTokens,
            OutputTokens + other.OutputTokens,
            ReasoningOutputTokens + other.ReasoningOutputTokens,
            TotalTokens + other.TotalTokens);
}
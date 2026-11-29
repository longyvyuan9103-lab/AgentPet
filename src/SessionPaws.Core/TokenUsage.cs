namespace SessionPaws.Core;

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

    public bool IsValid =>
        IsComponentValid(InputTokens) &&
        IsComponentValid(CachedInputTokens) &&
        IsComponentValid(CacheWriteInputTokens) &&
        IsComponentValid(OutputTokens) &&
        IsComponentValid(ReasoningOutputTokens) &&
        IsComponentValid(TotalTokens);

    public TokenUsage Add(TokenUsage other) =>
        new(
            SaturatingAdd(InputTokens, other.InputTokens),
            SaturatingAdd(CachedInputTokens, other.CachedInputTokens),
            SaturatingAdd(CacheWriteInputTokens, other.CacheWriteInputTokens),
            SaturatingAdd(OutputTokens, other.OutputTokens),
            SaturatingAdd(ReasoningOutputTokens, other.ReasoningOutputTokens),
            SaturatingAdd(TotalTokens, other.TotalTokens));

    public TokenUsage Sanitize() =>
        new(
            AgentMetadata.NormalizeTokenValue(InputTokens),
            AgentMetadata.NormalizeTokenValue(CachedInputTokens),
            AgentMetadata.NormalizeTokenValue(CacheWriteInputTokens),
            AgentMetadata.NormalizeTokenValue(OutputTokens),
            AgentMetadata.NormalizeTokenValue(ReasoningOutputTokens),
            AgentMetadata.NormalizeTokenValue(TotalTokens));

    public static long ComputeTotal(params long[] components) =>
        Math.Min(
            AgentMetadata.MaxTokenValue,
            SaturatingAddMany(components));

    private static bool IsComponentValid(long value) =>
        value is >= 0 and <= AgentMetadata.MaxTokenValue;

    private static long SaturatingAdd(long left, long right)
    {
        var normalizedLeft = Math.Max(0, left);
        var normalizedRight = Math.Max(0, right);
        return normalizedLeft > long.MaxValue - normalizedRight
            ? long.MaxValue
            : normalizedLeft + normalizedRight;
    }

    private static long SaturatingAddMany(IEnumerable<long> values)
    {
        var total = 0L;
        foreach (var value in values)
        {
            total = SaturatingAdd(total, value);
        }

        return total;
    }
}

namespace SessionPaws.Core;

public sealed record TokenPrice(
    decimal InputPerMillion,
    decimal CachedInputPerMillion,
    decimal CacheWritePerMillion,
    decimal OutputPerMillion);

public static class CostEstimator
{
    private const decimal Million = 1_000_000m;

    public static decimal? Estimate(
        AgentKind agent,
        string? model,
        TokenUsage usage)
    {
        if (usage.IsZero)
        {
            return 0m;
        }

        var price = ResolvePrice(model);
        if (price is null)
        {
            return null;
        }

        var uncachedInput = agent == AgentKind.Codex
            ? Math.Max(0, usage.InputTokens - usage.CachedInputTokens)
            : usage.InputTokens;
        return (
            (uncachedInput * price.InputPerMillion) +
            (usage.CachedInputTokens * price.CachedInputPerMillion) +
            (usage.CacheWriteInputTokens * price.CacheWritePerMillion) +
            (usage.OutputTokens * price.OutputPerMillion)) / Million;
    }

    public static decimal? Estimate(IEnumerable<UsageAggregate> aggregates)
    {
        decimal total = 0;
        foreach (var aggregate in aggregates)
        {
            var cost = Estimate(
                aggregate.Agent,
                aggregate.Model,
                aggregate.Usage);
            if (cost is null)
            {
                return null;
            }

            total += cost.Value;
        }

        return total;
    }

    private static TokenPrice? ResolvePrice(string? model)
    {
        if (string.IsNullOrWhiteSpace(model))
        {
            return null;
        }

        var normalized = model.Trim().ToLowerInvariant();
        if (normalized.Contains("deepseek", StringComparison.Ordinal))
        {
            return new TokenPrice(0.28m, 0.028m, 0.28m, 0.42m);
        }

        if (normalized.Contains("claude", StringComparison.Ordinal))
        {
            if (normalized.Contains("haiku", StringComparison.Ordinal))
            {
                return new TokenPrice(0.80m, 0.08m, 1.00m, 4.00m);
            }

            if (normalized.Contains("opus", StringComparison.Ordinal))
            {
                return new TokenPrice(15m, 1.50m, 18.75m, 75m);
            }

            return new TokenPrice(3m, 0.30m, 3.75m, 15m);
        }

        return null;
    }
}
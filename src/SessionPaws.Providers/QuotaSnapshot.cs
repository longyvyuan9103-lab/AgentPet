namespace SessionPaws.Providers;

public enum QuotaState
{
    Unknown = 0,
    Available = 1,
    Exhausted = 2,
    Stale = 3,
    Error = 4,
}

public sealed record QuotaSnapshot(
    string ProviderId,
    QuotaState State,
    decimal? RemainingBalance,
    string? Currency,
    decimal? UsedPercent,
    decimal? EstimatedCost,
    DateTimeOffset CheckedAt,
    string? Message = null);
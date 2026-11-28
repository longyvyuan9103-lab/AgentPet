namespace AgentPet.App.Services;

public sealed record PetChoice(
    string Key,
    string Label,
    string SkinId,
    AgentPet.Core.ActivityKind Activity,
    string ActivityText,
    string ModelText,
    string SessionText,
    long LastTurnTokens,
    decimal? LastTurnCostUsd,
    bool IsDesktopPresence = false);

public sealed record PetSnapshot(
    long Sequence,
    bool ShouldShow,
    string SkinId,
    AgentPet.Core.ActivityKind Activity,
    string ActivityText,
    string ModelText,
    string SessionText,
    long TodayTokens,
    decimal? TodayCostUsd,
    long LastTurnTokens,
    decimal? LastTurnCostUsd,
    int SessionCount,
    bool IsDesktopPresence,
    IReadOnlyList<PetChoice> Choices);
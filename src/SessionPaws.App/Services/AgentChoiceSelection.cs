namespace SessionPaws.App.Services;

public static class AgentChoiceSelection
{
    public static PetSnapshot Apply(
        PetSnapshot snapshot,
        PetChoice? selectedChoice)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (selectedChoice is null)
        {
            return snapshot;
        }

        return snapshot with
        {
            ShouldShow = true,
            SkinId = selectedChoice.SkinId,
            Activity = selectedChoice.Activity,
            ActivityText = selectedChoice.ActivityText,
            ModelText = selectedChoice.ModelText,
            SessionText = selectedChoice.SessionText,
            LastTurnTokens = selectedChoice.LastTurnTokens,
            LastTurnCostUsd = selectedChoice.LastTurnCostUsd,
            IsDesktopPresence = selectedChoice.IsDesktopPresence,
        };
    }
}
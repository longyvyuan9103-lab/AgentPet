namespace SessionPaws.Skins;

public static class SkinPackageValidator
{
    private static readonly string[] RequiredStates =
    [
        "idle",
        "thinking",
        "working",
        "waiting",
        "done",
        "error",
        "limit",
    ];

    public static IReadOnlyList<string> Validate(SkinManifest manifest)
    {
        var errors = new List<string>();
        if (manifest is null)
        {
            errors.Add("Skin manifest is required.");
            return errors;
        }

        if (string.IsNullOrWhiteSpace(manifest.Id))
        {
            errors.Add("Skin id is required.");
        }
        else if (manifest.Id.Length > 64 ||
                 manifest.Id.Any(character =>
                     !char.IsAsciiLetterOrDigit(character) &&
                     character is not '-' and not '_' and not '.'))
        {
            errors.Add("Skin id may contain only letters, digits, '-', '_' and '.'.");
        }

        if (string.IsNullOrWhiteSpace(manifest.Name))
        {
            errors.Add("Skin name is required.");
        }

        if (string.IsNullOrWhiteSpace(manifest.License))
        {
            errors.Add("Skin license is required.");
        }

        if (manifest.States is null)
        {
            errors.Add("Skin states are required.");
            return errors;
        }

        foreach (var state in RequiredStates)
        {
            if (!manifest.States.TryGetValue(state, out var definition))
            {
                errors.Add($"Required state '{state}' is missing.");
                continue;
            }

            if (definition.Row < 0 || definition.Row > 63)
            {
                errors.Add($"State '{state}' row must be between 0 and 63.");
            }

            if (definition.Frames is <= 0 or > 64)
            {
                errors.Add($"State '{state}' must contain between 1 and 64 frames.");
            }

            if (definition.Fps is <= 0 or > 60)
            {
                errors.Add($"State '{state}' FPS must be between 1 and 60.");
            }
        }

        return errors;
    }
}
namespace SessionPaws.Core;

public sealed record SessionPawsSettings(
    int PetSize = 272,
    SpeechTone Tone = SpeechTone.Gentle,
    string Nickname = "",
    string CustomSuffix = "",
    string CustomStatusLines = "",
    bool ShowModel = true,
    bool ShowSession = true,
    bool ShowTokens = true,
    bool UseCommunitySkins = false)
{
    public SessionPawsSettings Normalize()
    {
        return this with
        {
            PetSize = Math.Clamp(PetSize, 180, 320),
            Tone = Enum.IsDefined(Tone) ? Tone : SpeechTone.Gentle,
            Nickname = (Nickname ?? string.Empty).Trim()[..Math.Min(
                (Nickname ?? string.Empty).Trim().Length,
                24)],
            CustomSuffix = (CustomSuffix ?? string.Empty).Trim()[..Math.Min(
                (CustomSuffix ?? string.Empty).Trim().Length,
                80)],
            CustomStatusLines = NormalizeStatusLines(CustomStatusLines),
        };
    }

    private static string NormalizeStatusLines(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = new List<string>();
        foreach (var rawLine in value.Split('\n'))
        {
            var line = rawLine.Trim();
            var separator = line.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            var key = line[..separator].Trim();
            var canonical = Enum.GetNames<ActivityKind>()
                .FirstOrDefault(name => string.Equals(
                    name,
                    key,
                    StringComparison.OrdinalIgnoreCase));
            if (canonical is null)
            {
                continue;
            }

            var phrase = line[(separator + 1)..].Trim();
            if (phrase.Length == 0)
            {
                continue;
            }

            normalized.Add(
                $"{canonical.ToLowerInvariant()}={phrase[..Math.Min(phrase.Length, 80)]}");
        }

        var result = string.Join('\n', normalized);
        return result[..Math.Min(result.Length, 2000)];
    }
}

using System.Globalization;
using System.Text;

namespace SessionPaws.Core;

public static class AgentMetadata
{
    public const int MaxSessionIdLength = 256;
    public const int MaxTurnIdLength = 256;
    public const int MaxModelLength = 128;
    public const int MaxProviderLength = 64;
    public const int MaxResponseIdLength = 256;
    public const long MaxTokenValue = 1_000_000_000_000;

    public static string NormalizeLabel(
        string? value,
        string fallback,
        int maxLength)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxLength);
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        var builder = new StringBuilder(Math.Min(value.Length, maxLength));
        foreach (var rune in value.EnumerateRunes())
        {
            var category = Rune.GetUnicodeCategory(rune);
            if (category is UnicodeCategory.Control or
                UnicodeCategory.Format or
                UnicodeCategory.LineSeparator or
                UnicodeCategory.ParagraphSeparator)
            {
                continue;
            }

            if (builder.Length + rune.Utf16SequenceLength > maxLength)
            {
                break;
            }

            builder.Append(rune);
        }

        var normalized = builder.ToString().Trim();
        return normalized.Length == 0 ? fallback : normalized;
    }

    public static string? NormalizeOptionalLabel(
        string? value,
        int maxLength)
    {
        var normalized = NormalizeLabel(value, string.Empty, maxLength);
        return normalized.Length == 0 ? null : normalized;
    }

    public static bool IsNormalizedSha256(string? value)
    {
        if (value is null ||
            value.Length != 71 ||
            !value.StartsWith("sha256:", StringComparison.Ordinal))
        {
            return false;
        }

        for (var index = 7; index < value.Length; index++)
        {
            if (!char.IsAsciiHexDigit(value[index]))
            {
                return false;
            }
        }

        return true;
    }

    public static long NormalizeTokenValue(long value) =>
        Math.Clamp(value, 0, MaxTokenValue);

    public static DateTimeOffset NormalizeTimestamp(DateTimeOffset value)
    {
        var now = DateTimeOffset.UtcNow;
        var minimum = now.AddDays(-400);
        var maximum = now.AddMinutes(5);
        return value < minimum ? minimum : value > maximum ? maximum : value;
    }
}

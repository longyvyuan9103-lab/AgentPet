using System.Globalization;
using System.Text.Json;

namespace SessionPaws.Core;

public static class JsonElementExtensions
{
    public static string? GetStringOrNull(
        this JsonElement element,
        string propertyName)
    {
        return element.TryGetProperty(propertyName, out var property) &&
               property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
    }

    public static long GetInt64OrDefault(
        this JsonElement element,
        string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property))
        {
            return 0;
        }

        return property.ValueKind switch
        {
            JsonValueKind.Number when property.TryGetInt64(out var value) =>
                AgentMetadata.NormalizeTokenValue(value),
            JsonValueKind.String when long.TryParse(property.GetString(), out var value) =>
                AgentMetadata.NormalizeTokenValue(value),
            _ => 0,
        };
    }

    public static DateTimeOffset GetTimestampOr(
        this JsonElement element,
        DateTimeOffset fallback)
    {
        var value = element.GetStringOrNull("timestamp");
        var parsed = DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var timestamp)
            ? timestamp
            : fallback;
        return AgentMetadata.NormalizeTimestamp(parsed);
    }
}

namespace DynaDocs.Services.Usage;

using System.Globalization;
using System.Text.Json;

/// <summary>
/// Reads fields the proxy and the providers may leave out, send as null, or fill with a sentinel. Each
/// reader answers null for all of those, so nothing downstream can take one for a real value.
/// </summary>
internal static class UsageJson
{
    public static JsonElement? Field(this JsonElement? element, string name) => element?.Field(name);

    public static JsonElement? Field(this JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null
            ? value
            : null;

    public static string? AsText(this JsonElement? element) =>
        element is { ValueKind: JsonValueKind.String } text ? text.GetString() : null;

    public static double? AsNumber(this JsonElement? element)
    {
        if (element is { ValueKind: JsonValueKind.Number } number && number.TryGetDouble(out var value))
            return value;
        return double.TryParse(element.AsText(), NumberStyles.Float, CultureInfo.InvariantCulture, out value) ? value : null;
    }

    /// <summary>
    /// A time sent as Unix seconds or as a full ISO date and time with an offset. -1, 0 and any other
    /// time that is not after 1970 means "no time" (LC-1421), as does one beyond year 9999 or one that
    /// lacks its date, its time or its offset.
    /// </summary>
    public static DateTimeOffset? AsTime(this JsonElement? element)
    {
        if (element.AsNumber() is { } seconds)
        {
            return seconds >= 1 && seconds <= DateTimeOffset.MaxValue.ToUnixTimeSeconds()
                ? DateTimeOffset.FromUnixTimeSeconds((long)seconds)
                : null;
        }

        return element is { ValueKind: JsonValueKind.String } text && text.TryGetDateTime(out var time)
            && time.Kind != DateTimeKind.Unspecified && time.ToUniversalTime() > DateTime.UnixEpoch
                ? new DateTimeOffset(time.ToUniversalTime())
                : null;
    }
}

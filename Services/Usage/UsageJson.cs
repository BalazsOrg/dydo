namespace DynaDocs.Services.Usage;

using System.Globalization;
using System.Text.Json;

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

namespace DynaDocs.Services.GuardClient;

using System.Globalization;
using System.Text;
using System.Text.Json;

/// <summary>
/// One fallback in the log, as one JSON line: when it happened, the project it happened in (the nearest dydo.json
/// above the call's working directory, as the guard finds its own), its cause and what the client saw, and the argv
/// after <c>guard</c>.
/// </summary>
public sealed record GuardFallbackEntry(DateTimeOffset Time, string? ProjectRoot, string Cause, string Detail, IReadOnlyList<string> Argv)
{
    public static GuardFallbackEntry Of(GuardCall call, GuardFallbackReason reason, DateTimeOffset time) =>
        Of(call, reason.Id, reason.Detail, time);

    /// <summary>An entry of <paramref name="cause"/>, such as <c>replaced</c>, which no fallback reason names.</summary>
    public static GuardFallbackEntry Of(GuardCall call, string cause, string detail, DateTimeOffset time) =>
        new(time, ProjectRootAbove(call.Cwd), cause, detail.Trim(), call.Argv);

    /// <summary>The entry a log line holds; null for a line that holds none.</summary>
    public static GuardFallbackEntry? Parse(string line)
    {
        try
        {
            using var document = JsonDocument.Parse(line);
            var entry = document.RootElement;
            var time = DateTimeOffset.Parse(entry.GetProperty("time").GetString()!, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
            var root = entry.GetProperty("projectRoot");
            var argv = entry.GetProperty("argv").EnumerateArray().Select(argument => argument.GetString()!).ToList();
            return new(time, root.ValueKind == JsonValueKind.Null ? null : root.GetString(),
                entry.GetProperty("cause").GetString()!, entry.GetProperty("detail").GetString()!, argv);
        }
        catch (Exception ex) when (ex is JsonException or FormatException or InvalidOperationException or KeyNotFoundException or ArgumentNullException)
        {
            return null;
        }
    }

    public string ToJsonLine()
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteString("time", Time.UtcDateTime.ToString("O", CultureInfo.InvariantCulture));
            json.WriteString("projectRoot", ProjectRoot);
            json.WriteString("cause", Cause);
            json.WriteString("detail", Detail);
            json.WriteStartArray("argv");
            foreach (var argument in Argv)
                json.WriteStringValue(argument);
            json.WriteEndArray();
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static string? ProjectRootAbove(string cwd)
    {
        if (cwd.Length == 0)
            return null;
        for (var directory = new DirectoryInfo(cwd); directory != null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "dydo.json")))
                return directory.FullName;
        return null;
    }
}

namespace DynaDocs.Services.Usage;

using System.Text.Json;

/// <summary>
/// One quota window of an account, such as its week. A null <see cref="LeftPercent"/> or
/// <see cref="ResetsAt"/> was not reported. A window whose reset has passed keeps that time and loses
/// its percentage, which belonged to the window before.
/// </summary>
internal sealed record UsageWindow(string Name, double? LeftPercent, DateTimeOffset? ResetsAt)
{
    private const int Week = 7 * 24 * 3600;

    /// <summary>
    /// The account-wide windows in a provider's usage answer. The week, or a longer window, is always
    /// first and a shorter one always follows: one the provider leaves out is listed as not reported,
    /// so no other window can be taken for it.
    /// </summary>
    public static List<UsageWindow> Read(string provider, JsonElement usage, DateTimeOffset now) => provider == "claude"
        ?
        [
            Create("weekly", usage.Field("seven_day"), "utilization", "resets_at", now),
            Create("5h", usage.Field("five_hour"), "utilization", "resets_at", now),
        ]
        : ReadCodex(usage.Field("rate_limit"), now);

    /// <summary>
    /// Whether the provider itself says the account is at a limit. Codex says so for any window, one it
    /// leaves out of the answer included; Claude's answer has no such field.
    /// </summary>
    public static bool LimitReached(JsonElement usage)
    {
        var limit = usage.Field("rate_limit");
        return limit.Field("allowed") is { ValueKind: JsonValueKind.False } || limit.Field("limit_reached") is { ValueKind: JsonValueKind.True };
    }

    // Codex puts either window in either place, and says which it is only by its length.
    private static List<UsageWindow> ReadCodex(JsonElement? limit, DateTimeOffset now)
    {
        List<(JsonElement? Window, double Seconds)> reported = [.. new[] { "primary_window", "secondary_window" }
            .Select(name => limit.Field(name))
            .Where(window => window != null)
            .Select(window => (window, window.Field("limit_window_seconds").AsNumber() ?? 0))
            .OrderByDescending(entry => entry.Item2)];
        List<UsageWindow> windows = [.. reported.Select(entry => Create(NameOf(entry.Seconds), entry.Window, "used_percent", "reset_at", now))];
        if (!reported.Exists(entry => entry.Seconds >= Week))
            windows.Insert(0, new UsageWindow("weekly", null, null));
        if (!reported.Exists(entry => entry.Seconds is > 0 and < Week))
            windows.Insert(1, new UsageWindow("5h", null, null));
        return windows;
    }

    private static UsageWindow Create(string name, JsonElement? window, string used, string reset, DateTimeOffset now)
    {
        var usedPercent = window.Field(used).AsNumber();
        var resetsAt = window.Field(reset).AsTime();
        double? left = usedPercent >= 0 && !(resetsAt <= now) ? Math.Max(0, 100 - usedPercent.Value) : null;
        return new UsageWindow(name, left, resetsAt);
    }

    private static string NameOf(double seconds) => seconds switch
    {
        Week => "weekly",
        <= 0 => "unnamed window",
        >= 24 * 3600 => $"{seconds / (24 * 3600):0.#}d",
        _ => $"{seconds / 3600:0.#}h",
    };
}

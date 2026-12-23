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

    /// <summary>The account-wide windows in a provider's usage answer, the longest first.</summary>
    public static List<UsageWindow> Read(string provider, JsonElement usage, DateTimeOffset now) => provider == "claude"
        ?
        [
            Create("weekly", usage.Field("seven_day"), "utilization", "resets_at", now),
            Create("5h", usage.Field("five_hour"), "utilization", "resets_at", now),
        ]
        : [.. new[] { "primary_window", "secondary_window" }
            .Select(name => usage.Field("rate_limit").Field(name))
            .Where(window => window != null)
            .Select(window => (Window: window, Seconds: window.Field("limit_window_seconds").AsNumber() ?? 0))
            .OrderByDescending(entry => entry.Seconds)
            .Select(entry => Create(NameOf(entry.Seconds), entry.Window, "used_percent", "reset_at", now))];

    /// <summary>
    /// Whether the provider itself says the account is at a limit. Codex says so for any window, one it
    /// leaves out of the answer included; Claude's answer has no such field.
    /// </summary>
    public static bool LimitReached(JsonElement usage)
    {
        var limit = usage.Field("rate_limit");
        return limit.Field("allowed") is { ValueKind: JsonValueKind.False } || limit.Field("limit_reached") is { ValueKind: JsonValueKind.True };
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

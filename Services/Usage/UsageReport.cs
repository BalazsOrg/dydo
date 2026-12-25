namespace DynaDocs.Services.Usage;

using System.Globalization;
using System.Text;
using System.Text.Json;

/// <summary>
/// What <c>dydo usage</c> prints: one line per provider, led by the one with room, and its accounts
/// under it. A provider's state is its best account's, and its return the earliest one they prove.
/// Times are UTC.
/// </summary>
internal sealed class UsageReport(IReadOnlyList<AccountUsage> accounts, DateTimeOffset now)
{
    // Accounts come in order, so the groups do too, and each group's first account is its best.
    private readonly List<IGrouping<string, AccountUsage>> _providers = [.. accounts.GroupBy(account => account.Provider)];

    public string Text()
    {
        var text = new StringBuilder().Append("dydo usage ").Append(Stamp(now)).Append('\n');
        if (_providers.Count == 0)
            text.Append("the proxy lists no enabled account\n");
        foreach (var provider in _providers)
        {
            text.Append(provider.Key).Append(": ").Append(State(provider.First().State, ReturnOf(provider))).Append('\n');
            foreach (var account in provider)
                text.Append("  ").Append(Line(account)).Append('\n');
        }
        return text.ToString();
    }

    public string Json(string? error = null)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            WriteTime(json, "checkedAt", now);
            json.WriteString("error", error);
            json.WriteStartArray("providers");
            foreach (var provider in _providers)
            {
                json.WriteStartObject();
                json.WriteString("provider", provider.Key);
                WriteState(json, provider.First().State, ReturnOf(provider));
                json.WriteStartArray("accounts");
                foreach (var account in provider)
                    WriteAccount(json, account);
                json.WriteEndArray();
                json.WriteEndObject();
            }
            json.WriteEndArray();
            json.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private void WriteAccount(Utf8JsonWriter json, AccountUsage account)
    {
        json.WriteStartObject();
        json.WriteString("account", account.Name);
        WriteState(json, account.State, account.Return);
        json.WriteBoolean("expiringSoon", account.ExpiringSoon(now));
        json.WriteBoolean("cooling", account.Cooldown != null);
        WriteTime(json, "coolingUntil", account.Cooldown?.ReportedEnd);
        json.WriteString("problem", account.Problem);
        json.WriteStartArray("windows");
        foreach (var window in account.Windows)
        {
            json.WriteStartObject();
            json.WriteString("window", window.Name);
            if (window.LeftPercent is { } left)
                json.WriteNumber("leftPercent", Math.Round(left, 2));
            else
                json.WriteNull("leftPercent");
            WriteTime(json, "resetsAt", window.ResetsAt);
            json.WriteEndObject();
        }
        json.WriteEndArray();
        json.WriteEndObject();
    }

    private static ReturnTime? ReturnOf(IGrouping<string, AccountUsage> provider) =>
        provider.First().State == UsageState.Out ? ReturnTime.Earliest([.. provider.Select(account => account.Return)]) : null;

    private static void WriteState(Utf8JsonWriter json, UsageState state, ReturnTime? returns)
    {
        json.WriteString("state", state switch
        {
            UsageState.Room => "room",
            UsageState.Low => "low",
            UsageState.Out => "out",
            _ => "unknown",
        });
        WriteTime(json, "backAt", returns is { Proven: true } ? returns.At : null);
        WriteTime(json, "notBefore", returns is { Proven: false } ? returns.At : null);
    }

    private static void WriteTime(Utf8JsonWriter json, string name, DateTimeOffset? time) =>
        json.WriteString(name, time?.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));

    private string Line(AccountUsage account)
    {
        List<string> parts = [State(account.State, account.Return), .. account.Windows.Select(Window)];
        if (account.ExpiringSoon(now))
            parts[1] += ", expiring soon";
        if (account.Cooldown is { } cooldown)
            parts.Add(Line(cooldown));
        if (account.Problem != null)
            parts.Add(account.Problem);
        return $"{account.Name}: {string.Join("; ", parts)}";
    }

    private string Line(Cooldown cooldown) => cooldown.ReportedEnd switch
    {
        null => "cooling down, no end reported",
        { } end when cooldown.Passed => $"cooling down past its reported end {Stamp(end)}",
        { } end => $"cooling down until {When(end)}",
    };

    private string State(UsageState state, ReturnTime? returns) => state switch
    {
        UsageState.Room => "room now",
        UsageState.Low => "low",
        UsageState.Out when returns != null => $"no room, {(returns.Proven ? "back" : "not before")} {When(returns.At)}",
        UsageState.Out => "no room, return time not known",
        _ => "unknown",
    };

    private string Window(UsageWindow window)
    {
        if (window.LeftPercent is { } left)
        {
            var percent = left is > 0 and < 1 ? "<1" : Math.Floor(left).ToString(CultureInfo.InvariantCulture);
            return $"{window.Name} {percent}% left, {(window.ResetsAt is { } reset ? $"resets {When(reset)}" : "no reset time reported")}";
        }

        var missing = $"{window.Name} quota not reported";
        if (window.ResetsAt is not { } at)
            return missing;
        return at <= now ? $"{missing} since its reset {Stamp(at)}" : $"{missing}, resets {When(at)}";
    }

    private string When(DateTimeOffset time)
    {
        var minutes = (int)Math.Ceiling((time - now).TotalMinutes);
        var (days, hours, rest) = (minutes / 1440, minutes / 60 % 24, minutes % 60);
        string[] units = days > 0 ? [$"{days}d", $"{hours}h"] : [$"{hours}h", $"{rest}m"];
        return $"{Stamp(time)} (in {string.Join(' ', units.Where(unit => unit[0] != '0'))})";
    }

    private static string Stamp(DateTimeOffset time) => time.UtcDateTime.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);
}

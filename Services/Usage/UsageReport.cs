namespace DynaDocs.Services.Usage;

using System.Globalization;
using System.Text;
using System.Text.Json;

/// <summary>
/// What <c>dydo usage</c> prints: one line per provider, led by the one with room, and its accounts
/// under it. A provider's state is its best account's. Times are UTC.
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
            text.Append(provider.Key).Append(": ").Append(State(provider.First())).Append('\n');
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
                WriteState(json, provider.First());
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
        WriteState(json, account);
        json.WriteBoolean("expiringSoon", account.ExpiringSoon(now));
        WriteTime(json, "coolingUntil", account.CoolingUntil);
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

    private static void WriteState(Utf8JsonWriter json, AccountUsage account)
    {
        json.WriteString("state", account.State switch
        {
            UsageState.Room => "room",
            UsageState.Low => "low",
            UsageState.Out => "out",
            _ => "unknown",
        });
        WriteTime(json, "backAt", account.BackAt);
    }

    private static void WriteTime(Utf8JsonWriter json, string name, DateTimeOffset? time) =>
        json.WriteString(name, time?.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));

    private string Line(AccountUsage account)
    {
        List<string> parts = [State(account), .. account.Windows.Select(Window)];
        if (account.ExpiringSoon(now))
            parts[1] += ", expiring soon";
        if (account.Cooling)
            parts.Add(account.CoolingUntil is { } until ? $"cooling down until {When(until)}" : "cooling down, no end reported");
        if (account.Problem != null)
            parts.Add(account.Problem);
        return $"{account.Name}: {string.Join("; ", parts)}";
    }

    private string State(AccountUsage account) => account.State switch
    {
        UsageState.Room => "room now",
        UsageState.Low => "low",
        UsageState.Out => account.BackAt is { } back ? $"no room, back {When(back)}" : "no room, return time not known",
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

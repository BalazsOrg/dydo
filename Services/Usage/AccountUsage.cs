namespace DynaDocs.Services.Usage;

/// <summary>
/// One enabled account's usage. The account is known only as its provider and a number, never by the
/// name or e-mail address the proxy lists. <see cref="LimitReached"/> is the provider's own word, and
/// <see cref="CoolingUntil"/> is null when the proxy gives no time for the cooldown.
/// </summary>
internal sealed record AccountUsage(
    string Provider, int Number, IReadOnlyList<UsageWindow> Windows, string? Problem, bool LimitReached, bool Cooling, DateTimeOffset? CoolingUntil)
{
    private const double LowPercent = 20;
    private static readonly TimeSpan Soon = TimeSpan.FromHours(24);

    public string Name => $"{Provider} {Number}";

    public UsageState State
    {
        get
        {
            if (LimitReached || Cooling || Spent.Any())
                return UsageState.Out;
            if (Longest?.LeftPercent == null)
                return UsageState.Unknown;
            return Windows.Any(window => window.LeftPercent < LowPercent) ? UsageState.Low : UsageState.Room;
        }
    }

    /// <summary>When an account that is out has room again: once its last block ends, or null when no end, or not every end, is reported.</summary>
    public DateTimeOffset? BackAt
    {
        get
        {
            // A limit with no spent window has no reported end, whatever the proxy's own retry time; and a
            // short window's reset frees nothing for certain while the longest window is not reported.
            if (Spent.Any() ? Longest?.LeftPercent == null : LimitReached)
                return null;

            List<DateTimeOffset?> ends = [.. Spent.Select(window => window.ResetsAt)];
            if (Cooling)
                ends.Add(CoolingUntil);
            return ends.Contains(null) ? null : ends.Max();
        }
    }

    private UsageWindow? Longest => Windows.Count > 0 ? Windows[0] : null;

    private IEnumerable<UsageWindow> Spent => Windows.Where(window => window.LeftPercent <= 0);

    /// <summary>Quota in the longest window that is lost unless it is used within a day.</summary>
    public bool ExpiringSoon(DateTimeOffset now) => Longest is { LeftPercent: > 0, ResetsAt: { } reset } && reset - now <= Soon;

    /// <summary>
    /// Spec R14's order: room first, then the soonest reset (or return, for an account that is out),
    /// then the most quota left.
    /// </summary>
    public static IEnumerable<AccountUsage> InOrder(IEnumerable<AccountUsage> accounts) => accounts
        .OrderBy(account => account.State)
        .ThenBy(account => (account.State == UsageState.Out ? account.BackAt : account.Longest?.ResetsAt) ?? DateTimeOffset.MaxValue)
        .ThenByDescending(account => account.Longest?.LeftPercent ?? 0)
        .ThenBy(account => account.Provider, StringComparer.Ordinal)
        .ThenBy(account => account.Number);
}

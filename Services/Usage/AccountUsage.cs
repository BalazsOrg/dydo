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
            if (Week?.LeftPercent == null)
                return UsageState.Unknown;
            return Windows.Any(window => window.LeftPercent < LowPercent) ? UsageState.Low : UsageState.Room;
        }
    }

    /// <summary>
    /// When an account that is out has room again: once its last block ends. It is null unless the
    /// answer proves it, so when any window is unknown, a spent window or the cooldown has no reported
    /// end, or the provider reports a limit that no spent window explains.
    /// </summary>
    public DateTimeOffset? BackAt
    {
        get
        {
            var unproven = Windows.Count == 0 || Windows.Any(window => window.LeftPercent == null) || (LimitReached && !Spent.Any());
            List<DateTimeOffset?> ends = [.. Spent.Select(window => window.ResetsAt)];
            if (Cooling)
                ends.Add(CoolingUntil);
            return unproven || ends.Contains(null) ? null : ends.Max();
        }
    }

    // UsageWindow.Read lists the week first, reported or not; there is no window at all when the usage could not be read.
    private UsageWindow? Week => Windows.Count > 0 ? Windows[0] : null;

    private IEnumerable<UsageWindow> Spent => Windows.Where(window => window.LeftPercent <= 0);

    /// <summary>Weekly quota that is lost unless it is used within a day.</summary>
    public bool ExpiringSoon(DateTimeOffset now) => Week is { LeftPercent: > 0, ResetsAt: { } reset } && reset - now <= Soon;

    /// <summary>
    /// Spec R14's order: room first, then the soonest reset (or return, for an account that is out),
    /// then the most quota left.
    /// </summary>
    public static IEnumerable<AccountUsage> InOrder(IEnumerable<AccountUsage> accounts) => accounts
        .OrderBy(account => account.State)
        .ThenBy(account => account.BackAt ?? account.Week?.ResetsAt ?? DateTimeOffset.MaxValue)
        .ThenByDescending(account => account.Week?.LeftPercent ?? 0)
        .ThenBy(account => account.Provider, StringComparer.Ordinal)
        .ThenBy(account => account.Number);
}

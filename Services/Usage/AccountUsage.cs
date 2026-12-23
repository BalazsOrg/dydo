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
    /// When an account that is out has room again: back once its last block ends, if every window and
    /// every end is reported. Otherwise it is sure not to be back before the latest reset among its
    /// spent windows, and null, so not known, when none of them reports one.
    /// </summary>
    public ReturnTime? Return
    {
        get
        {
            var latestReset = Spent.Max(window => window.ResetsAt); // Passes over a reset that is not reported.
            if (!EveryEndIsReported)
                return latestReset is { } reset ? new ReturnTime(reset, Proven: false) : null;
            var lastEnd = Cooling && !(latestReset > CoolingUntil) ? CoolingUntil : latestReset;
            return lastEnd is { } end ? new ReturnTime(end, Proven: true) : null;
        }
    }

    // A limit the provider reports has no known end unless a spent window explains it.
    private bool EveryEndIsReported =>
        Windows.Count > 0 && Windows.All(window => window.LeftPercent != null) && Spent.All(window => window.ResetsAt != null)
        && !(Cooling && CoolingUntil == null) && (!LimitReached || Spent.Any());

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
        .ThenBy(account => (account.State == UsageState.Out ? account.Return?.At : account.Week?.ResetsAt) ?? DateTimeOffset.MaxValue)
        .ThenByDescending(account => account.Week?.LeftPercent ?? 0)
        .ThenBy(account => account.Provider, StringComparer.Ordinal)
        .ThenBy(account => account.Number);
}

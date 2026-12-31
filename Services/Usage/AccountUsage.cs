namespace DynaDocs.Services.Usage;

internal sealed record AccountUsage(
    string Provider, int Number, IReadOnlyList<UsageWindow> Windows, string? Problem, bool LimitReached, Cooldown? Cooldown)
{
    private const double LowPercent = 20;
    private static readonly TimeSpan Soon = TimeSpan.FromHours(24);

    public string Name => $"{Provider} {Number}";

    public UsageState State
    {
        get
        {
            if (LimitReached || Cooldown != null || Spent.Any())
                return UsageState.Out;
            if (Week?.LeftPercent == null)
                return UsageState.Unknown;
            return Windows.Any(window => window.LeftPercent < LowPercent) ? UsageState.Low : UsageState.Room;
        }
    }

    public ReturnTime? Return
    {
        get
        {
            var latestReset = Spent.Max(window => window.ResetsAt);
            if (!EveryEndIsReported)
                return latestReset is { } reset ? new ReturnTime(reset, Proven: false) : null;
            var lastEnd = Cooldown != null && !(latestReset > Cooldown.End) ? Cooldown.End : latestReset;
            return lastEnd is { } end ? new ReturnTime(end, Proven: true) : null;
        }
    }

    private bool EveryEndIsReported =>
        Windows.Count > 0 && Windows.All(window => window.LeftPercent != null) && Spent.All(window => window.ResetsAt != null)
        && Cooldown is not { End: null } && (!LimitReached || Spent.Any());

    private UsageWindow? Week => Windows.Count > 0 ? Windows[0] : null;

    private IEnumerable<UsageWindow> Spent => Windows.Where(window => window.LeftPercent <= 0);

    public bool ExpiringSoon(DateTimeOffset now) => Week is { LeftPercent: > 0, ResetsAt: { } reset } && reset - now <= Soon;

    public static IEnumerable<AccountUsage> InOrder(IEnumerable<AccountUsage> accounts) => accounts
        .OrderBy(account => account.State)
        .ThenBy(account => (account.State == UsageState.Out ? account.Return?.At : account.Week?.ResetsAt) ?? DateTimeOffset.MaxValue)
        .ThenByDescending(account => account.Week?.LeftPercent ?? 0)
        .ThenBy(account => account.Provider, StringComparer.Ordinal)
        .ThenBy(account => account.Number);
}

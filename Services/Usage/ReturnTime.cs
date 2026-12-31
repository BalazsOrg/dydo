namespace DynaDocs.Services.Usage;

internal sealed record ReturnTime(DateTimeOffset At, bool Proven)
{
    public static ReturnTime? Earliest(IReadOnlyCollection<ReturnTime?> accounts) => accounts
        .Where(time => time != null && (time.Proven || !accounts.Contains(null)))
        .OrderBy(time => time!.At)
        .ThenByDescending(time => time!.Proven)
        .FirstOrDefault();
}

namespace DynaDocs.Services.Usage;

/// <summary>
/// What is known of when an account, or a provider, has room again. When <see cref="Proven"/>, it is
/// back at <see cref="At"/>; otherwise it is only sure not to be back before then.
/// </summary>
internal sealed record ReturnTime(DateTimeOffset At, bool Proven)
{
    /// <summary>
    /// The earliest of a provider's accounts, null standing for one whose return is not known. Such an
    /// account may be back first, so beside it only a proven return says anything about the provider.
    /// </summary>
    public static ReturnTime? Earliest(IReadOnlyCollection<ReturnTime?> accounts) => accounts
        .Where(time => time != null && (time.Proven || !accounts.Contains(null)))
        .OrderBy(time => time!.At)
        .ThenByDescending(time => time!.Proven)
        .FirstOrDefault();
}

namespace DynaDocs.Services.Usage;

/// <summary>
/// The proxy's cooldown of an account. <see cref="ReportedEnd"/> is the time the proxy gives for its
/// end, null when it gives none; <see cref="Passed"/> says that time is behind the clock.
/// </summary>
internal sealed record Cooldown(DateTimeOffset? ReportedEnd, bool Passed)
{
    /// <summary>The end still to come, which alone can say when the account is back.</summary>
    public DateTimeOffset? End => Passed ? null : ReportedEnd;
}

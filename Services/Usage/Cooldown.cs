namespace DynaDocs.Services.Usage;

internal sealed record Cooldown(DateTimeOffset? ReportedEnd, bool Passed)
{
    public DateTimeOffset? End => Passed ? null : ReportedEnd;
}

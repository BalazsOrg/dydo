namespace DynaDocs.Services.GuardClient;

/// <summary>Why one call fell back: its cause, and what the client saw.</summary>
public sealed record GuardFallbackReason(GuardFallbackCause Cause, string Detail)
{
    /// <summary>The cause as the fallback log and <c>dydo check</c> name it.</summary>
    public string Id => Cause switch
    {
        GuardFallbackCause.Unreachable => "unreachable",
        GuardFallbackCause.StartTimeout => "start-timeout",
        GuardFallbackCause.ReplyTimeout => "reply-timeout",
        GuardFallbackCause.Unserved => "unserved",
        GuardFallbackCause.Lost => "lost",
        _ => "version-refused",
    };

    public override string ToString() => $"{Id}: {Detail.Trim()}";
}

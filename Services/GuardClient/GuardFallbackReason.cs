namespace DynaDocs.Services.GuardClient;

/// <summary>Why the daemon did not answer one call: its cause, and what the client saw.</summary>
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
        GuardFallbackCause.VersionRefused => "version-refused",
        GuardFallbackCause.Busy => "busy",
        GuardFallbackCause.Unresponsive => "unresponsive",
        _ => "uncertain",
    };

    public override string ToString() => $"{Id}: {Detail.Trim()}";
}

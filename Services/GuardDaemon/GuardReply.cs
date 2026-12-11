namespace DynaDocs.Services.GuardDaemon;

/// <summary>The daemon's answer. Only <see cref="GuardReplyStatus.Answered"/> carries the guard's result.</summary>
public sealed record GuardReply(GuardReplyStatus Status, int ExitCode, string Stdout, string Stderr)
{
    public static GuardReply Unserved(string reason) => new(GuardReplyStatus.Unserved, 0, "", reason);
}

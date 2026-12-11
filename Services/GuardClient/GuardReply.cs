namespace DynaDocs.Services.GuardClient;

/// <summary>
/// The daemon's answer. Only <see cref="GuardReplyStatus.Answered"/> carries the guard's result.
/// <see cref="Retiring"/> says the daemon exits after this reply and serves no other call.
/// </summary>
public sealed record GuardReply(GuardReplyStatus Status, int ExitCode, string Stdout, string Stderr, bool Retiring = false)
{
    public static GuardReply Unserved(string reason) => new(GuardReplyStatus.Unserved, 0, "", reason);

    public static GuardReply Uncertain(string reason) => new(GuardReplyStatus.Uncertain, 0, "", reason);
}

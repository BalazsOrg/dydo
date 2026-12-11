namespace DynaDocs.Services.GuardClient;

/// <summary>How long the client waits for its daemon before it runs the guard itself (DR 075 §8).</summary>
/// <param name="Startup">
/// Once the first connection fails, the longest the client keeps trying to connect: to a daemon it started, one
/// another client started, or, on Windows, one busy with another call. A start that fails outright ends it at once.
/// </param>
/// <param name="Reply">
/// From the connection to the daemon's reply, queueing behind other calls included. Spent before the daemon read the
/// whole call, the client falls back; spent after, the call may have run, and the client refuses it instead.
/// </param>
public sealed record GuardClientBudgets(TimeSpan Startup, TimeSpan Reply)
{
    /// <summary>
    /// The longest a call in progress may have run for the client still to queue its own call behind it. Past it, the
    /// client sends the busy daemon nothing and runs the guard itself, which is safe for a call never sent. 10 s, twice
    /// the guard's own longest ordinary wait, the post-write check's 5 s deadline.
    /// </summary>
    public TimeSpan Queue { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// How long a call in progress may run before the client takes its daemon for stuck, stops it, and starts another:
    /// the reply budget, past which the call's own client has stopped waiting for it and refused it, as has every call
    /// queued behind it. A daemon on a shorter call is never stopped.
    /// </summary>
    public TimeSpan Stuck { get; init; } = Reply;

    /// <summary>
    /// 3 s to start, about six times a cold JIT dydo's start on a heavily loaded machine (DYD-2424), paid in full only by a
    /// daemon that neither serves nor exits. 60 s to reply, twice the guard's own longest wait (a safe-delete check's 30 s GitHub query),
    /// so a healthy daemon never runs into it; with a fallback after it, still far inside the 600 s Claude Code and Codex
    /// each give a command hook before they let the tool call through.
    /// </summary>
    public static GuardClientBudgets Default { get; } = new(TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(60));
}

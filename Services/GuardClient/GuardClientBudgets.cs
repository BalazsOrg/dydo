namespace DynaDocs.Services.GuardClient;

/// <summary>How long the client waits for its daemon before it runs the guard itself, or refuses the call (DR 075 §8).</summary>
/// <param name="Startup">
/// The longest the client waits for a daemon to take the call: one it started, one another client started, one that
/// holds the endpoint and answers no liveness probe yet, or, on Windows, one busy with another call. A start that fails
/// outright ends it at once. Spent, the client runs the guard itself, safe for a call never sent.
/// </param>
/// <param name="Reply">
/// From the connection to the daemon's reply, queueing behind other calls included. Spent before the call is sent whole,
/// the client runs the guard itself; spent after, the call may have run, so the client refuses it once instead. Each
/// call keeps its own deadline, queued behind another or not.
/// </param>
public sealed record GuardClientBudgets(TimeSpan Startup, TimeSpan Reply)
{
    /// <summary>
    /// The longest a call in progress may have run for the client still to queue its own call behind it. Past it, the
    /// client sends the busy daemon nothing and runs the guard itself, which is safe for a call never sent. 10 s, twice
    /// the guard's own longest ordinary wait, the post-write check's 5 s deadline. A call queued in time behind one that
    /// then runs to the daemon's stuck budget meets the retiring daemon's closing connection, and is refused once.
    /// </summary>
    public TimeSpan Queue { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// 3 s to start, about six times a cold JIT dydo's start on a heavily loaded machine (DYD-2424), paid in full only by a
    /// daemon that neither serves nor exits. 60 s to reply, twice the guard's own longest wait (a safe-delete check's 30 s
    /// GitHub query), so a healthy daemon never runs into it; with the refusal after it, still far inside the 600 s
    /// Claude Code and Codex each give a command hook before they let the tool call through.
    /// </summary>
    public static GuardClientBudgets Default { get; } = new(TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(60));
}

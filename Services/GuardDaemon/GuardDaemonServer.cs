namespace DynaDocs.Services.GuardDaemon;

using System.Globalization;
using DynaDocs.Services.GuardClient;
using DynaDocs.Services.Hooks.Plugins;
using DynaDocs.Utils;

/// <summary>
/// The warm guard daemon (DR 075 §8): one per user, serving calls one at a time on its endpoint, and
/// exiting after an idle spell, on a client of another dydo version, when stopped, or when one call runs
/// past the stuck budget. A daemon that finds another one serving exits at once.
/// </summary>
public static class GuardDaemonServer
{
    public static readonly TimeSpan DefaultIdleTimeout = TimeSpan.FromMinutes(10);

    /// <summary>
    /// How long one call may run before the daemon takes itself for stuck: it stops the call's hooks, retires and exits,
    /// and the next client starts a new daemon. The client's reply budget, so the call's own client has stopped waiting
    /// and refused it. A call queued behind it keeps its own reply deadline and meets the closing connection, refused
    /// once as uncertain. No client ever stops a daemon.
    /// </summary>
    public static readonly TimeSpan DefaultStuckBudget = GuardClientBudgets.Default.Reply;

    // A client that connects and then sends nothing holds the daemon no longer than this.
    private static readonly TimeSpan CallDeadline = TimeSpan.FromSeconds(30);

    public static async Task<int> RunAsync(GuardDaemonEndpoint endpoint, TimeSpan idleTimeout, TimeSpan stuckBudget,
        GuardCallHandler handler, TextWriter log, CancellationToken stop)
    {
        endpoint.PrepareDirectory();
        // The lock is held for the daemon's life and released by the OS when it dies, so a crash
        // never leaves a daemon nobody can replace.
        using var held = TryLock(endpoint.LockPath);
        if (held == null)
        {
            log.WriteLine($"dydo guard daemon: another daemon already serves {endpoint}.");
            return ExitCodes.Success;
        }

        // The daemon builds its calls' C# hook libraries, in the background and never as a call's own work, so a
        // build neither retires it nor holds off its idle exit: a build still running when it exits is stopped,
        // before the lock goes.
        using var builds = PluginBuilds.Enable();

        // Between calls the daemon sits in its own directory, never in a worktree someone may remove.
        Environment.CurrentDirectory = endpoint.Directory;
        try
        {
            IGuardDaemonListener listener;
            try
            {
                listener = endpoint.Listen();
            }
            catch (Exception ex) when (OperatingSystem.IsWindows() && ex is IOException or UnauthorizedAccessException)
            {
                // The pipe's name is the user's, so only its first instance can exist.
                log.WriteLine($"dydo guard daemon: another daemon already serves {endpoint}.");
                return ExitCodes.Success;
            }

            using (listener)
            using (var statusListener = endpoint.ListenForStatus())
            using (var probing = CancellationTokenSource.CreateLinkedTokenSource(stop))
            {
                var serving = new Serving(handler, new GuardDaemonLiveness(), stuckBudget, log);
                var probes = serving.Liveness.AnswerAsync(statusListener, probing.Token);
                log.WriteLine($"dydo guard daemon {DydoVersion.Current}: serving {endpoint}.");
                try
                {
                    return await ServeUntilDoneAsync(listener, idleTimeout, serving, stop);
                }
                finally
                {
                    serving.Liveness.Retire();
                    await probing.CancelAsync();
                    await probes;
                }
            }
        }
        finally
        {
            // Before the lock goes, so the socket of a daemon that starts next is never removed.
            endpoint.RemoveSocket();
        }
    }

    private sealed record Serving(GuardCallHandler Handler, GuardDaemonLiveness Liveness, TimeSpan StuckBudget, TextWriter Log);

    private static async Task<int> ServeUntilDoneAsync(IGuardDaemonListener listener, TimeSpan idleTimeout, Serving serving, CancellationToken stop)
    {
        // Only a served call moves the idle deadline: a connection that brings no call, such as a
        // client probing whether the daemon is up, leaves it where it was.
        var idleUntil = Environment.TickCount64 + (long)idleTimeout.TotalMilliseconds;
        while (true)
        {
            using var idle = CancellationTokenSource.CreateLinkedTokenSource(stop);
            idle.CancelAfter(TimeSpan.FromMilliseconds(Math.Max(0, idleUntil - Environment.TickCount64)));
            Stream connection;
            try
            {
                connection = await listener.AcceptAsync(idle.Token);
            }
            catch (OperationCanceledException)
            {
                serving.Log.WriteLine(stop.IsCancellationRequested
                    ? "dydo guard daemon: stopped."
                    : $"dydo guard daemon: no call for {idleTimeout.TotalSeconds:0} seconds, exiting.");
                return ExitCodes.Success;
            }

            await using (connection)
            {
                // The idle deadline also bounds reading the call: a connection that stalls mid-frame
                // brings no call. Once a call is read, it runs to its reply or to the stuck budget.
                switch (await ServeAsync(connection, serving, idle.Token))
                {
                    case Served.Call:
                        idleUntil = Environment.TickCount64 + (long)idleTimeout.TotalMilliseconds;
                        break;
                    case Served.LastCall:
                        return ExitCodes.Success;
                }
            }
        }
    }

    private enum Served
    {
        NoCall,
        Call,
        LastCall,
    }

    private static async Task<Served> ServeAsync(Stream connection, Serving serving, CancellationToken idle)
    {
        GuardCall? call;
        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(idle);
            deadline.CancelAfter(CallDeadline);
            call = await GuardDaemonProtocol.ReadCallAsync(connection, deadline.Token);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or OperationCanceledException)
        {
            await TryReplyAsync(connection, GuardReply.Unserved($"dydo guard daemon: unreadable call: {ex.Message}"));
            return Served.NoCall;
        }

        if (call == null)
            return Served.NoCall;

        if (call.DydoVersion != DydoVersion.Current)
        {
            serving.Log.WriteLine($"dydo guard daemon: a {call.DydoVersion} client called; exiting for its own daemon.");
            serving.Liveness.Retire();
            await TryReplyAsync(connection, new GuardReply(GuardReplyStatus.VersionMismatch, 0, "",
                $"dydo guard daemon {DydoVersion.Current} serves only dydo {DydoVersion.Current}, not {call.DydoVersion}; it has exited.", Retiring: true));
            return Served.LastCall;
        }

        if (call.Argv is ["daemon", ..])
        {
            await TryReplyAsync(connection, GuardReply.Unserved("dydo guard daemon does not start a daemon inside itself."));
            return Served.Call;
        }

        var outcome = await HandleAsync(call, serving);
        if (outcome.Retire)
            serving.Liveness.Retire();
        await TryReplyAsync(connection, outcome.Reply with { Retiring = outcome.Retire });
        if (!outcome.Retire)
            return Served.Call;
        serving.Log.WriteLine(outcome.Reply.Status == GuardReplyStatus.Uncertain
            ? $"{outcome.Reply.Stderr} It exits."
            : "dydo guard daemon: the last call left the process unfit for another; exiting.");
        return Served.LastCall;
    }

    // The call runs off the loop, which watches it against the stuck budget. Only the guard entry's own wrapper can tell
    // that a call never ran, and it says so with an unserved reply: a handler that throws, or a call given up as stuck,
    // may have run, so the client is told it cannot know.
    private static async Task<GuardOutcome> HandleAsync(GuardCall call, Serving serving)
    {
        using var abandon = new CancellationTokenSource();
        using var watching = new CancellationTokenSource();
        var abandoned = abandon.Token;
        serving.Liveness.Begin();
        try
        {
            var handling = Task.Run(() => serving.Handler(call, abandoned));
            var stuck = Task.Delay(serving.StuckBudget, watching.Token);
            if (await Task.WhenAny(handling, stuck) == stuck)
            {
                serving.Liveness.Retire();
                await abandon.CancelAsync();
                var budget = serving.StuckBudget.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture);
                return new(GuardReply.Uncertain($"dydo guard daemon gave up a call that ran past its {budget} s stuck budget, and stopped its hooks."), Retire: true);
            }

            await watching.CancelAsync();
            return await handling;
        }
        catch (Exception ex)
        {
            // A handler that threw may have left the process half restored; no other call meets it.
            return new(GuardReply.Uncertain($"dydo guard daemon could not finish the call: {ex.GetType().Name}: {ex.Message}"), Retire: true);
        }
        finally
        {
            serving.Liveness.End();
        }
    }

    // A client that hung up before its reply has no one to tell.
    private static async Task TryReplyAsync(Stream connection, GuardReply reply)
    {
        try
        {
            await GuardDaemonProtocol.WriteReplyAsync(connection, reply);
        }
        catch (IOException)
        {
        }
    }

    // On Unix, FileShare.None takes an advisory flock, which another daemon's open of the file refuses.
    private static FileStream? TryLock(string path)
    {
        try
        {
            return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            return null;
        }
    }
}

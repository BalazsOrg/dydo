namespace DynaDocs.Services.GuardDaemon;

using DynaDocs.Services.GuardClient;
using DynaDocs.Utils;

/// <summary>
/// The warm guard daemon (DR 075 §8): one per user, serving calls one at a time on its endpoint, and
/// exiting after an idle spell, on a client of another dydo version, or when stopped. A daemon that
/// finds another one serving exits at once.
/// </summary>
public static class GuardDaemonServer
{
    public static readonly TimeSpan DefaultIdleTimeout = TimeSpan.FromMinutes(10);

    // A client that connects and then sends nothing holds the daemon no longer than this.
    private static readonly TimeSpan CallDeadline = TimeSpan.FromSeconds(30);

    public static async Task<int> RunAsync(GuardDaemonEndpoint endpoint, TimeSpan idleTimeout,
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

        // Between calls the daemon sits in its own directory, never in a worktree someone may remove.
        Environment.CurrentDirectory = endpoint.Directory;
        WritePid(endpoint);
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
                var liveness = new GuardDaemonLiveness();
                var probes = liveness.AnswerAsync(statusListener, probing.Token);
                log.WriteLine($"dydo guard daemon {DydoVersion.Current}: serving {endpoint}.");
                try
                {
                    return await ServeUntilDoneAsync(listener, idleTimeout, handler, liveness, log, stop);
                }
                finally
                {
                    await probing.CancelAsync();
                    await probes;
                }
            }
        }
        finally
        {
            // Before the lock goes, so the socket of a daemon that starts next is never removed.
            endpoint.RemoveSocket();
            File.Delete(endpoint.PidPath);
        }
    }

    // A client that finds the daemon frozen, its liveness probe unanswered, stops it by this id.
    private static void WritePid(GuardDaemonEndpoint endpoint)
    {
        try
        {
            File.WriteAllText(endpoint.PidPath, Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A daemon whose id can't be read is replaced only through its liveness answer.
        }
    }

    private static async Task<int> ServeUntilDoneAsync(IGuardDaemonListener listener, TimeSpan idleTimeout,
        GuardCallHandler handler, GuardDaemonLiveness liveness, TextWriter log, CancellationToken stop)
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
                log.WriteLine(stop.IsCancellationRequested
                    ? "dydo guard daemon: stopped."
                    : $"dydo guard daemon: no call for {idleTimeout.TotalSeconds:0} seconds, exiting.");
                return ExitCodes.Success;
            }

            await using (connection)
            {
                // The idle deadline also bounds reading the call: a connection that stalls mid-frame
                // brings no call. Once a call is read, it runs to its reply whatever the deadline.
                switch (await ServeAsync(connection, handler, liveness, log, idle.Token))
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

    private static async Task<Served> ServeAsync(Stream connection, GuardCallHandler handler, GuardDaemonLiveness liveness,
        TextWriter log, CancellationToken idle)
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
            log.WriteLine($"dydo guard daemon: a {call.DydoVersion} client called; exiting for its own daemon.");
            await TryReplyAsync(connection, new GuardReply(GuardReplyStatus.VersionMismatch, 0, "",
                $"dydo guard daemon {DydoVersion.Current} serves only dydo {DydoVersion.Current}, not {call.DydoVersion}; it has exited.", Retiring: true));
            return Served.LastCall;
        }

        GuardOutcome outcome;
        liveness.Begin();
        try
        {
            outcome = call.Argv is ["daemon", ..]
                ? new(GuardReply.Unserved("dydo guard daemon does not start a daemon inside itself."))
                : await handler(call);
        }
        catch (Exception ex)
        {
            // A handler that threw may have left the process half restored; no other call meets it.
            outcome = new(GuardReply.Unserved($"dydo guard daemon could not run the call: {ex.GetType().Name}: {ex.Message}"), Retire: true);
        }
        finally
        {
            liveness.End();
        }

        await TryReplyAsync(connection, outcome.Reply with { Retiring = outcome.Retire });
        if (!outcome.Retire)
            return Served.Call;
        log.WriteLine("dydo guard daemon: the last call left the process unfit for another; exiting.");
        return Served.LastCall;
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

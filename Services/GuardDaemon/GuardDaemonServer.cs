namespace DynaDocs.Services.GuardDaemon;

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
        try
        {
            using var listener = endpoint.Listen();
            log.WriteLine($"dydo guard daemon {DydoVersion.Current}: serving {endpoint}.");
            while (true)
            {
                using var idle = CancellationTokenSource.CreateLinkedTokenSource(stop);
                idle.CancelAfter(idleTimeout);
                Stream connection;
                try
                {
                    connection = await listener.AcceptAsync(idle.Token);
                }
                catch (OperationCanceledException)
                {
                    log.WriteLine(stop.IsCancellationRequested
                        ? "dydo guard daemon: stopped."
                        : $"dydo guard daemon: idle for {idleTimeout.TotalSeconds:0} seconds, exiting.");
                    return ExitCodes.Success;
                }

                await using (connection)
                {
                    if (!await ServeAsync(connection, handler, log))
                        return ExitCodes.Success;
                }
            }
        }
        finally
        {
            // Before the lock goes, so the socket of a daemon that starts next is never removed.
            endpoint.RemoveSocket();
        }
    }

    // Serves one connection's call; false when the daemon must exit.
    private static async Task<bool> ServeAsync(Stream connection, GuardCallHandler handler, TextWriter log)
    {
        GuardCall? call;
        try
        {
            using var deadline = new CancellationTokenSource(CallDeadline);
            call = await GuardDaemonProtocol.ReadCallAsync(connection, deadline.Token);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or OperationCanceledException)
        {
            await TryReplyAsync(connection, GuardReply.Unserved($"dydo guard daemon: unreadable call: {ex.Message}"));
            return true;
        }

        if (call == null)
            return true;

        if (call.DydoVersion != DydoVersion.Current)
        {
            log.WriteLine($"dydo guard daemon: a {call.DydoVersion} client called; exiting for its own daemon.");
            await TryReplyAsync(connection, new GuardReply(GuardReplyStatus.VersionMismatch, 0, "",
                $"dydo guard daemon {DydoVersion.Current} serves only dydo {DydoVersion.Current}, not {call.DydoVersion}; it has exited."));
            return false;
        }

        GuardReply reply;
        try
        {
            reply = call.Argv is ["daemon", ..]
                ? GuardReply.Unserved("dydo guard daemon does not start a daemon inside itself.")
                : await handler(call);
        }
        catch (Exception ex)
        {
            reply = GuardReply.Unserved($"dydo guard daemon could not run the call: {ex.GetType().Name}: {ex.Message}");
        }

        await TryReplyAsync(connection, reply);
        return true;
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

namespace DynaDocs.Tests.Integration;

using DynaDocs.Services.GuardClient;
using DynaDocs.Services.GuardDaemon;

/// <summary>
/// A daemon that misbehaves as a real one can't be made to on cue: it takes the endpoint's lock at once, listens on the
/// real endpoint as the daemon does once its start is over, answers liveness probes as the daemon does, and handles each
/// connection as the case says: it reads the call with the real protocol and answers it, a null reply closing the
/// connection unanswered, or it never reads the call at all. A reply that says it retires marks it retiring, as the
/// daemon is. After its last call, and a linger with its listeners still open, it stops as the daemon does: listeners
/// closed, sockets removed, lock released.
/// </summary>
internal sealed class FakeGuardDaemon : IAsyncDisposable
{
    private readonly GuardDaemonEndpoint _endpoint;
    private readonly FileStream _lock;
    private readonly CancellationTokenSource _stop = new();
    private readonly GuardDaemonLiveness _liveness = new();
    private readonly Task _serving;
    private int _calls;

    private FakeGuardDaemon(GuardDaemonEndpoint endpoint, int calls, TimeSpan start, TimeSpan linger, Func<FakeGuardDaemon, Stream, CancellationToken, Task> handle)
    {
        _endpoint = endpoint;
        endpoint.PrepareDirectory();
        _lock = new FileStream(endpoint.LockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        _serving = ServeAsync(calls, start, linger, handle);
    }

    /// <summary>The calls it has taken: read, or held unread.</summary>
    public int Calls => Volatile.Read(ref _calls);

    /// <summary>Completes once it has stopped: listeners closed, sockets removed, lock released.</summary>
    public Task Stopped => _serving;

    /// <param name="start">How long it holds the lock before it listens, as a daemon starting up does.</param>
    public static FakeGuardDaemon Serve(GuardDaemonEndpoint endpoint, int calls, Func<GuardCall, CancellationToken, Task<GuardReply?>> answer,
        TimeSpan linger = default, TimeSpan start = default) =>
        new(endpoint, calls, start, linger, async (fake, connection, stop) =>
        {
            var call = await GuardDaemonProtocol.ReadCallAsync(connection, stop);
            if (call == null)
                return;
            fake.Take();
            var reply = await answer(call, stop);
            if (reply is { Retiring: true })
                fake._liveness.Retire();
            if (reply != null)
                await GuardDaemonProtocol.WriteReplyAsync(connection, reply, stop);
        });

    /// <summary>
    /// Takes each connection and never reads its call: it closes the connection at once, or, holding it, keeps it open
    /// until the stand-in stops.
    /// </summary>
    public static FakeGuardDaemon Unread(GuardDaemonEndpoint endpoint, int calls, bool holding) =>
        new(endpoint, calls, default, TimeSpan.FromSeconds(60), async (fake, _, stop) =>
        {
            fake.Take();
            if (holding)
                await Task.Delay(Timeout.Infinite, stop);
        });

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _serving;
        _stop.Dispose();
    }

    private void Take() => Interlocked.Increment(ref _calls);

    private async Task ServeAsync(int calls, TimeSpan start, TimeSpan linger, Func<FakeGuardDaemon, Stream, CancellationToken, Task> handle)
    {
        IGuardDaemonListener? listener = null;
        IGuardDaemonListener? statusListener = null;
        using var probing = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        var probes = Task.CompletedTask;
        try
        {
            await Task.Delay(start, _stop.Token);
            listener = _endpoint.Listen();
            statusListener = _endpoint.ListenForStatus();
            probes = _liveness.AnswerAsync(statusListener, probing.Token);
            while (Calls < calls)
            {
                await using var connection = await listener.AcceptAsync(_stop.Token);
                _liveness.Begin();
                try
                {
                    await handle(this, connection, _stop.Token);
                }
                finally
                {
                    _liveness.End();
                }
            }

            await Task.Delay(linger, _stop.Token);
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or InvalidDataException)
        {
            // Stopped, or a client that hung up: either way the stand-in stops.
        }
        finally
        {
            await probing.CancelAsync();
            await probes;
            listener?.Dispose();
            statusListener?.Dispose();
            _endpoint.RemoveSocket();
            await _lock.DisposeAsync();
        }
    }
}

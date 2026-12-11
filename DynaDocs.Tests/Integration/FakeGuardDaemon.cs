namespace DynaDocs.Tests.Integration;

using DynaDocs.Services.GuardClient;
using DynaDocs.Services.GuardDaemon;

/// <summary>
/// A daemon that misbehaves as a real one can't be made to on cue: it takes the endpoint's lock at once, listens on the
/// real endpoint as the daemon does once its start is over, reads each call with the real protocol, and answers it as
/// the case says, a null reply closing the connection unanswered. After its last call, and a linger with its listener
/// still open, it stops as the daemon does: listener closed, socket removed, lock released.
/// </summary>
internal sealed class FakeGuardDaemon : IAsyncDisposable
{
    private readonly GuardDaemonEndpoint _endpoint;
    private readonly FileStream _lock;
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _serving;
    private int _calls;

    private FakeGuardDaemon(GuardDaemonEndpoint endpoint, int calls, TimeSpan start, TimeSpan linger, Func<GuardCall, CancellationToken, Task<GuardReply?>> answer)
    {
        _endpoint = endpoint;
        endpoint.PrepareDirectory();
        _lock = new FileStream(endpoint.LockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        _serving = ServeAsync(calls, start, linger, answer);
    }

    /// <summary>The calls it has read.</summary>
    public int Calls => Volatile.Read(ref _calls);

    /// <param name="start">How long it holds the lock before it listens, as a daemon starting up does.</param>
    public static FakeGuardDaemon Serve(GuardDaemonEndpoint endpoint, int calls, Func<GuardCall, CancellationToken, Task<GuardReply?>> answer,
        TimeSpan linger = default, TimeSpan start = default) =>
        new(endpoint, calls, start, linger, answer);

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _serving;
        _stop.Dispose();
    }

    private async Task ServeAsync(int calls, TimeSpan start, TimeSpan linger, Func<GuardCall, CancellationToken, Task<GuardReply?>> answer)
    {
        IGuardDaemonListener? listener = null;
        try
        {
            await Task.Delay(start, _stop.Token);
            listener = _endpoint.Listen();
            while (Calls < calls)
            {
                await using var connection = await listener.AcceptAsync(_stop.Token);
                var call = await GuardDaemonProtocol.ReadCallAsync(connection, _stop.Token);
                if (call == null)
                    continue;
                Interlocked.Increment(ref _calls);
                var reply = await answer(call, _stop.Token);
                if (reply != null)
                    await GuardDaemonProtocol.WriteReplyAsync(connection, reply, _stop.Token);
            }

            await Task.Delay(linger, _stop.Token);
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or InvalidDataException)
        {
            // Stopped, or a client that hung up: either way the stand-in stops.
        }
        finally
        {
            listener?.Dispose();
            _endpoint.RemoveSocket();
            await _lock.DisposeAsync();
        }
    }
}

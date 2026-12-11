namespace DynaDocs.Services.GuardDaemon;

using System.Net.Sockets;
using DynaDocs.Services.GuardClient;

/// <summary>
/// What the daemon tells a liveness probe, on an endpoint of its own and off its serial call loop, so it answers while
/// a call runs: whether it retires, and how long that call has run. A client reads it before it sends a call
/// (<see cref="GuardDaemonHealth"/>).
/// </summary>
internal sealed class GuardDaemonLiveness
{
    // Environment.TickCount64 when the call in progress started; 0 while none runs.
    private long _callStarted;
    private int _retiring;

    public void Begin() => Volatile.Write(ref _callStarted, Math.Max(1, Environment.TickCount64));

    public void End() => Volatile.Write(ref _callStarted, 0);

    /// <summary>From now on the daemon takes no call, so a client waits for the next daemon instead.</summary>
    public void Retire() => Volatile.Write(ref _retiring, 1);

    public GuardDaemonStatus Status()
    {
        var started = Volatile.Read(ref _callStarted);
        return new(Volatile.Read(ref _retiring) == 1, started == 0 ? null : TimeSpan.FromMilliseconds(Environment.TickCount64 - started));
    }

    /// <summary>Answers every probe until <paramref name="stop"/>; a prober that hangs up is passed over.</summary>
    public async Task AnswerAsync(IGuardDaemonListener listener, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                await using var probe = await listener.AcceptAsync(stop);
                await GuardDaemonProtocol.WriteStatusAsync(probe, Status(), stop);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex) when (ex is IOException or SocketException)
            {
                // A prober that hung up before its answer.
            }
        }
    }
}

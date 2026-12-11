namespace DynaDocs.Services.GuardDaemon;

using System.Net.Sockets;
using DynaDocs.Services.GuardClient;

/// <summary>
/// What the daemon tells a liveness probe, on an endpoint of its own and off its serial call loop, so it answers while
/// a call runs: its process id, and how long that call has run. A client reads it to tell a daemon busy with a call
/// from one stuck on it (<see cref="GuardDaemonConnector"/>).
/// </summary>
internal sealed class GuardDaemonLiveness
{
    // Environment.TickCount64 when the call in progress started; 0 while none runs.
    private long _callStarted;

    public void Begin() => Volatile.Write(ref _callStarted, Math.Max(1, Environment.TickCount64));

    public void End() => Volatile.Write(ref _callStarted, 0);

    public GuardDaemonStatus Status()
    {
        var started = Volatile.Read(ref _callStarted);
        return new(Environment.ProcessId, started == 0 ? null : TimeSpan.FromMilliseconds(Environment.TickCount64 - started));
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

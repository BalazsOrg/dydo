namespace DynaDocs.Services.GuardClient;

using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Net.Sockets;

/// <summary>
/// Looks at the daemon before a call is sent to it, through its liveness probe, which it answers off its call queue
/// (DYD-2428). A call sent to a daemon stuck on another would wait out its reply budget and be refused, unrun; so:
/// <list type="bullet">
/// <item>A daemon on a call past the queue budget is sent nothing: the client runs the guard itself, safe for a call
/// never sent.</item>
/// <item>A daemon on one call past the stuck budget, its caller long gone, is stopped, and so is one that holds the
/// endpoint and leaves its probe unanswered; the call goes on to a new daemon.</item>
/// <item>A daemon on a shorter call is never stopped.</item>
/// </list>
/// </summary>
internal static class GuardDaemonHealth
{
    private static readonly TimeSpan ProbeBudget = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan StopWait = TimeSpan.FromSeconds(10);

    /// <summary>Why the call must not be sent to the daemon, or null; and, when a daemon was stopped, why.</summary>
    public static async Task<(GuardFallbackReason? Busy, string? Stopped)> CheckAsync(GuardDaemonEndpoint endpoint, TimeSpan queue, TimeSpan stuck)
    {
        if (!endpoint.DaemonHoldsLock())
            return (null, null);

        var (status, frozen) = await ProbeAsync(endpoint);
        if (frozen)
            return (null, Stop(ReadPid(endpoint), $"it left its liveness probe unanswered for {Seconds(ProbeBudget)} s"));
        if (status?.BusyFor is not { } busy)
            return (null, null);
        if (busy > stuck)
            return (null, Stop(status.Pid, $"it had been on one call for {Seconds(busy)} s, past the {Seconds(stuck)} s stuck budget"));
        return busy > queue
            ? (new(GuardFallbackCause.Busy, $"the daemon had been on another call for {Seconds(busy)} s, past the {Seconds(queue)} s queue budget"), null)
            : (null, null);
    }

    // Frozen when the daemon took the probe and gave no answer within the probe budget; neither, with no status, when
    // nothing listens for probes.
    private static async Task<(GuardDaemonStatus? Status, bool Frozen)> ProbeAsync(GuardDaemonEndpoint endpoint)
    {
        Stream probe;
        try
        {
            probe = await endpoint.ConnectStatusAsync(ProbeBudget);
        }
        catch (Exception ex) when (ex is IOException or SocketException or TimeoutException or OperationCanceledException or UnauthorizedAccessException)
        {
            return (null, false);
        }

        await using (probe)
        {
            using var deadline = new CancellationTokenSource(ProbeBudget);
            try
            {
                return (await GuardDaemonProtocol.ReadStatusAsync(probe, deadline.Token), false);
            }
            catch (OperationCanceledException)
            {
                return (null, true);
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or SocketException)
            {
                return (null, false);
            }
        }
    }

    private static int? ReadPid(GuardDaemonEndpoint endpoint)
    {
        try
        {
            return int.TryParse(File.ReadAllText(endpoint.PidPath).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var pid) ? pid : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // Stops the daemon and its hooks, and waits for it to let go of the endpoint.
    private static string? Stop(int? pid, string why)
    {
        if (pid is not { } id || id == Environment.ProcessId)
            return null;
        try
        {
            using var daemon = Process.GetProcessById(id);
            daemon.Kill(entireProcessTree: true);
            daemon.WaitForExit(StopWait);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
        {
            // Gone already, or not the client's to stop: the call goes on to whichever daemon serves.
        }

        return $"the client stopped daemon {id}, for {why}";
    }

    private static string Seconds(TimeSpan span) => span.TotalSeconds.ToString("0.#", CultureInfo.InvariantCulture);
}

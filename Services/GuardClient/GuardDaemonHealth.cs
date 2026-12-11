namespace DynaDocs.Services.GuardClient;

using System.Globalization;
using System.Net.Sockets;

/// <summary>
/// Looks at the daemon that holds the endpoint before a call is sent to it, through its liveness probe, which it
/// answers off its call queue (DYD-2428). The client sends a call only to a daemon that has just answered it, and never
/// stops one: a daemon stuck on a call retires itself at its stuck budget (DYD-2436).
/// <list type="bullet">
/// <item>Ready: idle, or on a call younger than the queue budget, so the call queues behind it.</item>
/// <item>Passed by: on a call past the queue budget, or holding the probe unanswered past the probe budget. The client
/// runs the guard itself, safe for a call never sent. A frozen daemon is passed by on every call until a person or the
/// OS ends it.</item>
/// <item>Waited for: retiring, or answering no probe yet, or no longer, because it is starting or exiting.</item>
/// </list>
/// </summary>
internal static class GuardDaemonHealth
{
    private static readonly TimeSpan ProbeBudget = TimeSpan.FromSeconds(2);

    /// <summary>Whether the call may be sent now; or why the daemon must be passed by; neither, to wait for it.</summary>
    public static async Task<(bool Ready, GuardFallbackReason? PassedBy)> CheckAsync(GuardDaemonEndpoint endpoint, TimeSpan queue)
    {
        var (status, unanswered) = await ProbeAsync(endpoint);
        if (unanswered)
            return (false, new(GuardFallbackCause.Unresponsive, $"the daemon holding {endpoint} took its liveness probe and left it unanswered for {Seconds(ProbeBudget)} s"));
        if (status is not { Retiring: false })
            return (false, null);
        return status.BusyFor is { } busy && busy > queue
            ? (false, new(GuardFallbackCause.Busy, $"the daemon had been on another call for {Seconds(busy)} s, past the {Seconds(queue)} s queue budget"))
            : (true, null);
    }

    // Unanswered when the daemon took the probe and gave no answer within the probe budget; no status, and not
    // unanswered, when nothing took it or the answer was cut off or unreadable.
    private static async Task<(GuardDaemonStatus? Status, bool Unanswered)> ProbeAsync(GuardDaemonEndpoint endpoint)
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

    private static string Seconds(TimeSpan span) => span.TotalSeconds.ToString("0.#", CultureInfo.InvariantCulture);
}

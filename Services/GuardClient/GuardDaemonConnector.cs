namespace DynaDocs.Services.GuardClient;

using System.Globalization;
using System.Net.Sockets;

/// <summary>
/// Connects one call to the user's daemon, and starts a daemon when none holds the endpoint. It connects only to a daemon
/// whose liveness probe has just answered ready (<see cref="GuardDaemonHealth"/>). One that is starting, exiting or
/// retiring is waited for within the startup budget, its lock last, so a new daemon starts only once the old has gone.
/// </summary>
internal sealed class GuardDaemonConnector(GuardDaemonEndpoint endpoint, Func<GuardDaemonLaunch> startDaemon, GuardClientBudgets budgets)
{
    private const int StartsPerCall = 3;

    private static readonly TimeSpan Attempt = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(20);

    private GuardDaemonLaunch? _started;
    private int _starts;

    /// <summary>A connection to a ready daemon, or why the call is sent to none.</summary>
    public async Task<(Stream? Connection, GuardFallbackReason? Unsent)> ConnectAsync()
    {
        var deadline = Environment.TickCount64 + (long)budgets.Startup.TotalMilliseconds;
        while (true)
        {
            if (endpoint.DaemonHoldsLock())
            {
                var (ready, passedBy) = await GuardDaemonHealth.CheckAsync(endpoint, budgets.Queue);
                if (passedBy != null)
                    return (null, passedBy);
                if (ready && await TryConnectAsync() is { } connection)
                    return (connection, null);
            }
            else if (StartUnlessOneStarts() is { } failure)
            {
                return (null, failure);
            }

            if (Environment.TickCount64 >= deadline)
                return (null, new(GuardFallbackCause.StartTimeout, TimedOut()));
            await Task.Delay(Pause);
        }
    }

    private async Task<Stream?> TryConnectAsync()
    {
        try
        {
            return await endpoint.ConnectAsync(Attempt);
        }
        catch (Exception ex) when (ex is IOException or SocketException or TimeoutException or OperationCanceledException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private GuardFallbackReason? StartUnlessOneStarts()
    {
        if (_started is { Process.HasExited: true } ended && ended.Process.ExitCode != 0)
            return new(GuardFallbackCause.Unreachable, $"the daemon it started exited without serving, {ended.ExitNote()}");
        if (_started is { Process.HasExited: false } || _starts == StartsPerCall)
            return null;

        _starts++;
        try
        {
            _started = startDaemon();
            return null;
        }
        catch (Exception ex)
        {
            return new(GuardFallbackCause.Unreachable, $"it could not start the daemon: {ex.Message}");
        }
    }

    private string TimedOut()
    {
        var budget = budgets.Startup.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture);
        return _starts == 0
            ? $"no daemon took the call within the {budget} s startup budget, while one held {endpoint}"
            : $"no daemon took the call within the {budget} s startup budget after it started one at {endpoint}";
    }
}

namespace DynaDocs.Services.GuardClient;

using System.Globalization;
using System.Net.Sockets;

/// <summary>
/// Connects one call to the user's daemon, and starts a daemon when none answers. Once the first connection fails it
/// keeps trying for the startup budget, and waits on a daemon that holds the endpoint's lock rather than start another.
/// </summary>
internal sealed class GuardDaemonConnector(GuardDaemonEndpoint endpoint, Func<GuardDaemonLaunch> startDaemon, TimeSpan startup)
{
    private const int StartsPerCall = 3;

    private static readonly TimeSpan Attempt = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(20);
    private static readonly TimeSpan RetirementWait = TimeSpan.FromSeconds(1);

    private GuardDaemonLaunch? _started;
    private int _starts;

    /// <summary>A connection to a daemon, or why there is none.</summary>
    public async Task<(Stream? Connection, GuardFallbackReason? Failure)> ConnectAsync()
    {
        long? deadline = null;
        while (true)
        {
            var connection = await TryConnectAsync(deadline);
            if (connection != null)
                return (connection, null);
            deadline ??= Environment.TickCount64 + (long)startup.TotalMilliseconds;
            var failure = StartUnlessOneLives();
            if (failure != null)
                return (null, failure);
            if (Environment.TickCount64 >= deadline)
                return (null, new(GuardFallbackCause.StartTimeout, TimedOut()));
            await Task.Delay(Pause);
        }
    }

    /// <summary>
    /// Waits, a second at most, for a daemon that said it retires to let go of the endpoint, its lock last. A call sent
    /// to its listener before then would reach a daemon on its way out, and could not be sent again.
    /// </summary>
    public async Task AwaitRetirementAsync()
    {
        var giveUp = Environment.TickCount64 + (long)RetirementWait.TotalMilliseconds;
        while (endpoint.DaemonHoldsLock() && Environment.TickCount64 < giveUp)
            await Task.Delay(Pause);
    }

    private async Task<Stream?> TryConnectAsync(long? deadline)
    {
        var left = deadline == null ? Attempt.TotalMilliseconds : deadline.Value - Environment.TickCount64;
        try
        {
            return await endpoint.ConnectAsync(TimeSpan.FromMilliseconds(Math.Clamp(left, 1, Attempt.TotalMilliseconds)));
        }
        catch (Exception ex) when (ex is IOException or SocketException or TimeoutException or OperationCanceledException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private GuardFallbackReason? StartUnlessOneLives()
    {
        if (_started is { Process.HasExited: true } ended && ended.Process.ExitCode != 0)
            return new(GuardFallbackCause.Unreachable, $"the daemon it started exited without serving, {ended.ExitNote()}");
        if (_started is { Process.HasExited: false } || _starts == StartsPerCall || endpoint.DaemonHoldsLock())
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
        var budget = startup.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture);
        return _starts == 0
            ? $"no daemon took the call within the {budget} s startup budget, while one held {endpoint}"
            : $"no daemon took the call within the {budget} s startup budget after it started one at {endpoint}";
    }
}

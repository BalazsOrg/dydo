namespace DynaDocs.Tests.Integration;

using System.Net.Sockets;
using DynaDocs.Services.GuardClient;
using DynaDocs.Services.GuardDaemon;
using DynaDocs.Utils;
using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// The test seam of the guard daemon (DYD-2394): with <c>DYDO_TEST_GUARD_VIA_DAEMON=1</c>, every guard
/// and guard lift call a test makes through <see cref="IntegrationTestBase"/> goes to a real daemon,
/// over its real endpoint, instead of running in this process. Running the guard tests both ways and
/// comparing them is the daemon's parity proof. Each test call is sent once: it is resent only when
/// it never reached a daemon, and a daemon that says it retires is replaced before the next call.
/// <para>
/// Four kinds of call stay in this process, because what they inject cannot cross into another one:
/// </para>
/// <list type="bullet">
/// <item><c>GuardSecurityTests.PythonFallbackTimeout_HookRefusesOnEveryAttempt</c> patches the guard's
/// dangerous rules by reflection. No daemon twin: no real command times a rule out cheaply.</item>
/// <item>The <c>GuardLiftCommandTests</c> cases whose answer reads the time (the record line, the printed
/// window and the lift queries) run the lift on a fixed clock in a fixed zone. Their daemon twins, on
/// the real clock, are in <c>GuardDaemonLiftTests</c>.</item>
/// <item><c>GuardHookLiftTests.Lift_ExpiresOnItsOwn</c> backdates its lift with a fixed clock; the guard
/// calls that judge the lift still go through the daemon.</item>
/// <item><c>GuardHookCompiledTests</c> compile a test hook into the guard they call; a daemon runs only the
/// hooks compiled into dydo. The process hooks of the other <c>GuardHook*</c> classes meet the same
/// dispatcher through the daemon.</item>
/// </list>
/// </summary>
public static class GuardDaemonSeam
{
    private static readonly TimeSpan ConnectBound = TimeSpan.FromSeconds(10);
    private static readonly Lock Gate = new();
    private static GuardDaemonProcess? _daemon;

    public static bool Enabled { get; } = Environment.GetEnvironmentVariable("DYDO_TEST_GUARD_VIA_DAEMON") == "1";

    public static async Task<CommandResult> GuardAsync(string stdin, string[] argv)
    {
        var daemon = Current();
        Stream connection;
        try
        {
            connection = await daemon.Endpoint.ConnectAsync(ConnectBound);
        }
        catch (Exception ex) when (ex is IOException or SocketException or OperationCanceledException
            && daemon.WaitForExit(ConnectBound))
        {
            // The call reached no daemon, so sending it to a new one runs it once.
            daemon = Current();
            connection = await daemon.Endpoint.ConnectAsync(ConnectBound);
        }

        // A failure past this point leaves it unknown whether the guard ran, so it fails the test.
        GuardReply reply;
        await using (connection)
            reply = await GuardDaemonProcess.ExchangeAsync(connection, GuardCall.FromThisProcess(DydoVersion.Current, argv, stdin));
        if (reply.Retiring)
            Assert.True(daemon.WaitForExit(ConnectBound), $"The guard daemon said it retires, and kept running:\n{daemon.Log}");
        Assert.True(reply.Status == GuardReplyStatus.Answered, $"The guard daemon answered {reply.Status}: {reply.Stderr}\n{daemon.Log}");
        return new CommandResult(reply.ExitCode, reply.Stdout, reply.Stderr);
    }

    private static GuardDaemonProcess Current()
    {
        lock (Gate)
        {
            if (_daemon is { Process.HasExited: false })
                return _daemon;
            if (_daemon == null)
                AppDomain.CurrentDomain.ProcessExit += (_, _) => _daemon?.Dispose();
            _daemon?.Dispose();
            _daemon = GuardDaemonProcess.StartServing(FixtureRoot.Path);
            return _daemon;
        }
    }
}

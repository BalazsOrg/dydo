namespace DynaDocs.Tests.Integration;

using System.Net.Sockets;
using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// The test seam of the guard daemon (DYD-2394): with <c>DYDO_TEST_GUARD_VIA_DAEMON=1</c>, every guard
/// and guard lift call a test makes through <see cref="IntegrationTestBase"/> goes to a real daemon,
/// over its real endpoint, instead of running in this process. Running the guard tests both ways and
/// comparing them is the daemon's parity proof.
/// <para>
/// Three kinds of call stay in this process, because what they inject cannot cross into another one:
/// </para>
/// <list type="bullet">
/// <item><c>GuardSecurityTests.PythonFallbackTimeout_HookRefusesOnEveryAttempt</c> patches the guard's
/// dangerous rules by reflection. No daemon twin: no real command times a rule out cheaply.</item>
/// <item>The <c>GuardLiftCommandTests</c> cases whose answer reads the time (the record line, the printed
/// window and the lift queries) run the lift on a fixed clock in a fixed zone. Their daemon twins, on
/// the real clock, are <c>GuardDaemonTests.Lift_ThroughTheDaemon_*</c>.</item>
/// <item><c>GuardHookLiftTests.Lift_ExpiresOnItsOwn</c> backdates its lift with a fixed clock; the guard
/// calls that judge the lift still go through the daemon.</item>
/// </list>
/// </summary>
public static class GuardDaemonSeam
{
    private static readonly Lock Gate = new();
    private static GuardDaemonProcess? _daemon;

    public static bool Enabled { get; } = Environment.GetEnvironmentVariable("DYDO_TEST_GUARD_VIA_DAEMON") == "1";

    public static async Task<CommandResult> GuardAsync(string stdin, string[] argv)
    {
        var daemon = Current();
        try
        {
            return await daemon.GuardAsync(stdin, argv);
        }
        catch (Exception ex) when (ex is IOException or SocketException or InvalidDataException
            && daemon.WaitForExit(TimeSpan.FromSeconds(10)))
        {
            // The daemon retired after its last call, as one that leaves work running makes it do.
            return await Current().GuardAsync(stdin, argv);
        }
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

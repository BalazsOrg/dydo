namespace DynaDocs.Tests.Integration;

using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// The test seam of the guard daemon (DYD-2394): with <c>DYDO_TEST_GUARD_VIA_DAEMON=1</c>, the guard
/// helpers of <see cref="IntegrationTestBase"/> send each call through one real daemon, over its real
/// endpoint, instead of running the guard in this process. Running the guard tests both ways and
/// comparing them is the daemon's parity proof.
/// </summary>
public static class GuardDaemonSeam
{
    private static readonly Lazy<GuardDaemonProcess> Shared = new(StartShared);

    public static bool Enabled { get; } = Environment.GetEnvironmentVariable("DYDO_TEST_GUARD_VIA_DAEMON") == "1";

    public static Task<CommandResult> GuardAsync(string stdin, string[] argv) => Shared.Value.GuardAsync(stdin, argv);

    private static GuardDaemonProcess StartShared()
    {
        var daemon = GuardDaemonProcess.StartServing(FixtureRoot.Path);
        AppDomain.CurrentDomain.ProcessExit += (_, _) => daemon.Dispose();
        return daemon;
    }
}

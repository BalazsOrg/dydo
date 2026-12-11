namespace DynaDocs.Tests.Integration;

/// <summary>Where a test's guard calls go: through the client (<see cref="GuardClientSeam"/>), the daemon (<see cref="GuardDaemonSeam"/>), or this process.</summary>
internal static class GuardSeams
{
    /// <summary>Whether guard calls leave this process, so a case that needs them in it runs them there itself.</summary>
    public static bool Routed => GuardClientSeam.Enabled || GuardDaemonSeam.Enabled;

    /// <summary><c>dydo guard &lt;argv&gt;</c> reading <paramref name="stdin"/>, through the seam in force.</summary>
    public static Task<CommandResult> GuardAsync(string stdin, string[] argv) =>
        GuardClientSeam.Enabled ? GuardClientSeam.GuardAsync(stdin, argv) : GuardDaemonSeam.GuardAsync(stdin, argv);
}

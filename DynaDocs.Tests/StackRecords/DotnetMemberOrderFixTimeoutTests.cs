namespace DynaDocs.Tests.StackRecords;

using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;

/// <summary>
/// The member-order fixture's process boundary on timeout. A stand-in command leaves a child working
/// in the fixture folder and stalls; when the limit passes, the timeout must carry the captured
/// output, no process started there may survive, and the folder must delete cleanly.
/// </summary>
[Trait("Job", "contract: DYD-3287 (a timed-out fixture run stops its whole process tree, reports its output, and leaves its folder removable)")]
public class DotnetMemberOrderFixTimeoutTests
{
    // The shell prints its child's PID, then waits on a child that never ends on its own.
    private const string Stall = """
        (while :; do echo . >> beat; sleep 0.05; done) >/dev/null 2>&1 &
        echo "child=$!"
        wait
        """;

    [SkippableFact]
    [UnsupportedOSPlatform("windows")]
    public async Task TimedOutRun_StopsItsProcessTree_ReportsOutput_AndLeavesTheFolderRemovable()
    {
        Skip.IfNot(OperatingSystem.IsLinux(), "The stand-in and the /proc scan run on Linux.");
        var fixture = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"dydo-member-order-timeout-{Guid.NewGuid():N}")).FullName;

        try
        {
            var timedOut = await Assert.ThrowsAsync<TimeoutException>(() =>
                DotnetMemberOrderFixTests.Run(new ProcessStartInfo("/bin/sh"), fixture, ["-c", Stall], TimeSpan.FromSeconds(3)));

            Assert.Contains("ran past", timedOut.Message, StringComparison.Ordinal);
            Assert.Matches(@"child=\d+", timedOut.Message);
            Assert.Empty(await SurvivorsIn(fixture));

            Directory.Delete(fixture, recursive: true);
            Assert.False(Directory.Exists(fixture));
        }
        finally
        {
            // A failing run must not leak its stand-in into the session.
            foreach (var pid in await SurvivorsIn(fixture, wait: false))
                Stop(pid);
            TestDirectory.Delete(fixture);
        }
    }

    // Every live process whose working directory lies in the folder. A killed process may take a
    // moment to become a zombie, whose cwd is no longer readable, so survivors get a short grace.
    private static async Task<int[]> SurvivorsIn(string directory, bool wait = true)
    {
        var elapsed = Stopwatch.StartNew();
        while (true)
        {
            var survivors = Directory.EnumerateDirectories("/proc")
                .Select(path => Path.GetFileName(path))
                .Where(name => name.All(char.IsAsciiDigit))
                .Select(name => int.Parse(name, CultureInfo.InvariantCulture))
                .Where(pid => WorksIn(pid, directory))
                .ToArray();
            if (survivors.Length == 0 || !wait || elapsed.Elapsed > TimeSpan.FromSeconds(5))
                return survivors;
            await Task.Delay(50);
        }
    }

    private static void Stop(int pid)
    {
        try
        {
            using var survivor = Process.GetProcessById(pid);
            survivor.Kill();
        }
        catch (ArgumentException)
        {
            // Already gone.
        }
        catch (InvalidOperationException)
        {
            // Exited between the scan and the kill.
        }
    }

    private static bool WorksIn(int pid, string directory)
    {
        try
        {
            var cwd = new DirectoryInfo($"/proc/{pid}/cwd").LinkTarget;
            return cwd is not null && (cwd == directory || cwd.StartsWith(directory + "/", StringComparison.Ordinal)
                || cwd.StartsWith(directory + " (deleted)", StringComparison.Ordinal));
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}

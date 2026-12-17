namespace DynaDocs.Tests.StackRecords;

using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;

/// <summary>
/// The member-order fixture's process boundary on timeout. A stand-in command leaves a child working
/// in the fixture folder and stalls; when the limit passes, the timeout must carry the captured
/// output, no process started there may survive, and the folder must delete cleanly, even when the
/// temporary root runs through a symlink.
/// </summary>
[Trait("Job", "contract: DYD-3287 (a timed-out fixture run stops its whole process tree, reports its output, and leaves its folder removable)")]
public class DotnetMemberOrderFixTimeoutTests
{
    // The shell records the folder's real path and its child's PID, then waits on the child, which
    // works in the folder for about 30 seconds so a broken detector cannot leak it for long.
    private const string Stall = """
        pwd -P > real.path
        (i=0; while [ "$i" -lt 600 ]; do echo . >> beat; sleep 0.05; i=$((i+1)); done) >/dev/null 2>&1 &
        echo "$!" > child.pid
        echo "child=$!"
        wait
        """;

    [SkippableFact]
    [UnsupportedOSPlatform("windows")]
    public async Task TimedOutRun_StopsItsProcessTree_ReportsOutput_AndLeavesTheFolderRemovable()
    {
        Skip.IfNot(OperatingSystem.IsLinux(), "The stand-in and the /proc scan run on Linux.");
        var fixture = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"dydo-member-order-timeout-{Guid.NewGuid():N}")).FullName;
        string? real = null;

        try
        {
            var run = DotnetMemberOrderFixTests.Run(new ProcessStartInfo("/bin/sh"), fixture, ["-c", Stall], TimeSpan.FromSeconds(3));

            // /proc reports cwd as a resolved path, so match against the folder's real path, and prove
            // the detector sees the live child before trusting an empty scan after the timeout.
            (real, var child) = await StandIn(fixture);
            Assert.True(WorksIn(child, real), $"The live child {child} is not seen working in {real}.");

            var timedOut = await Assert.ThrowsAsync<TimeoutException>(() => run);
            Assert.Contains("ran past", timedOut.Message, StringComparison.Ordinal);
            Assert.Contains($"child={child}", timedOut.Message, StringComparison.Ordinal);
            Assert.Empty(await SurvivorsIn(real));

            Directory.Delete(fixture, recursive: true);
            Assert.False(Directory.Exists(fixture));
        }
        finally
        {
            // A failing run must not leak its stand-in into the session.
            foreach (var pid in await SurvivorsIn(real ?? fixture, wait: false))
                Stop(pid);
            TestDirectory.Delete(fixture);
        }
    }

    private static async Task<(string Real, int Child)> StandIn(string fixture)
    {
        var elapsed = Stopwatch.StartNew();
        while (elapsed.Elapsed < TimeSpan.FromSeconds(3))
        {
            var real = Read(Path.Combine(fixture, "real.path"));
            var child = Read(Path.Combine(fixture, "child.pid"));
            if (real.Length > 0 && int.TryParse(child, NumberStyles.None, CultureInfo.InvariantCulture, out var pid))
                return (real, pid);
            await Task.Delay(20);
        }

        throw new TimeoutException($"The stand-in in {fixture} never recorded its real path and child.");
    }

    private static string Read(string path) => File.Exists(path) ? File.ReadAllText(path).Trim() : string.Empty;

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

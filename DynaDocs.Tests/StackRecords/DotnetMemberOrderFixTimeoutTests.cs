namespace DynaDocs.Tests.StackRecords;

using System.Diagnostics;
using System.Globalization;
using Integration.GuardHook;
using Dytest.TestTags;

public sealed class DotnetMemberOrderFixTimeoutTests
{
    [Fact]
    [Feature("dydo.assurance"), EndToEndTest, Contract("timeout stops the formatter and its child and drains both streams before cleanup")]
    [Trait("Job", "contract: DYD-3287, timeout stops the formatter and its child and drains both streams before cleanup")]
    public async Task TimeoutLeavesNoWorkerAndReportsBothStreams()
    {
        var root = FixtureRoot.CreateFolder("stalled-formatter-");
        var (host, arguments) = StandIn();
        var run = DotnetMemberOrderFixTests.Run(root, host, arguments, TimeSpan.FromSeconds(4));
        Process? worker = null;
        try
        {
            var ready = Path.Combine(root, "worker.pid");
            while (!File.Exists(ready) && !run.IsCompleted)
                await Task.Delay(20);
            Assert.True(File.Exists(ready), $"The stand-in exited before starting its child in {root}");
            var id = int.Parse(File.ReadAllText(ready), CultureInfo.InvariantCulture);
            worker = Process.GetProcessById(id);
            Assert.True(IsRunning(worker), $"Worker {id} must be alive before the deadline.");

            var timeout = await Assert.ThrowsAsync<TimeoutException>(() => run.WaitAsync(TimeSpan.FromSeconds(15)));
            Assert.Contains($"restoring with {id}", timeout.Message, StringComparison.Ordinal);
            Assert.Contains("waiting for packages", timeout.Message, StringComparison.Ordinal);
            for (var i = 0; i < 50 && IsRunning(worker); i++)
                await Task.Delay(20);
            Assert.False(IsRunning(worker), $"Worker {id} survived formatter timeout.");
            Directory.Delete(root, recursive: true);
            Assert.False(Directory.Exists(root), $"Fixture {root} was not removed.");
        }
        finally
        {
            try
            {
                if (worker != null && IsRunning(worker))
                {
                    worker.Kill();
                    await worker.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
                }
                if (!run.IsCompleted)
                    await Task.WhenAny(run);
            }
            finally
            {
                worker?.Dispose();
                TestDirectory.Delete(root);
            }
        }
    }

    private static bool IsRunning(Process worker)
    {
        if (worker.HasExited)
            return false;
        if (!OperatingSystem.IsLinux())
            return true;
        try
        {
            var stat = File.ReadAllText($"/proc/{worker.Id}/stat");
            return stat[stat.LastIndexOf(')') + 2] != 'Z';
        }
        catch (FileNotFoundException)
        {
            return false;
        }
        catch (DirectoryNotFoundException)
        {
            return false;
        }
    }

    private static (string Host, string[] Arguments) StandIn()
    {
        if (OperatingSystem.IsWindows())
        {
            return ("powershell.exe", ["-NoProfile", "-NonInteractive", "-Command", """
                $worker = Start-Process powershell.exe -ArgumentList '-NoProfile -NonInteractive -Command Start-Sleep 25' -PassThru -NoNewWindow
                Write-Output "restoring with $($worker.Id)"
                [Console]::Error.WriteLine('waiting for packages')
                [IO.File]::WriteAllText((Join-Path $PWD 'starting'), [string]$worker.Id)
                Rename-Item starting worker.pid
                $worker.WaitForExit()
                """]);
        }
        return ("/bin/sh", ["-c", """
            sleep 25 >/dev/null 2>&1 &
            worker=$!
            echo "restoring with $worker"
            echo "waiting for packages" >&2
            echo "$worker" > starting
            mv starting worker.pid
            wait "$worker"
            """]);
    }
}

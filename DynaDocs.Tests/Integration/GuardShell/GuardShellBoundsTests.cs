namespace DynaDocs.Tests.Integration.GuardShell;

using System.Diagnostics;
using System.Text.Json;
using DynaDocs.Tests.EndToEnd;

/// <summary>
/// The guard's reading bounds, ported as DYD-723 traps: a command past 1 MiB, and nesting past the
/// reader's bound, are refused as too complex to verify, promptly; at each bound the command is read.
/// Unbounded, one such command took a guard to 39 GB in 60 s and ended the user's desktop session, so
/// each case runs the built <c>dydo.dll</c> as Claude Code's hook does (<c>guard --host claude</c>,
/// the payload on stdin) in a child process whose managed heap is capped and which is killed at a
/// deadline. A regression fails the case; it cannot take the test run or the host down with it.
/// </summary>
[Collection("EndToEnd")]
public sealed class GuardShellBoundsTests(EndToEndFixture fixture) : ShellReadingCaseBase
{
    private const int MiB = 1_048_576;

    // The input bound's own refusal, apart from a rule that runs out of its budget.
    private const string LengthRefusal = "command length exceeds";

    // The child's managed heap: 512 MiB. Reading a command at the 1 MiB bound takes a small part of it.
    private const string HeapLimit = "0x20000000";

    // Reading at a bound takes about a second; past one the guard stops early. Twenty seconds is the
    // case's whole budget, and a child still running then is killed.
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(20);

    // Variables that would reach the child and change it: shell start-up files and the user's shell,
    // proxies, a startup hook, and GC settings that would replace the heap cap.
    private static readonly string[] Cleared =
    [
        "BASH_ENV", "ENV", "SHELL", "http_proxy", "https_proxy", "all_proxy", "HTTP_PROXY", "HTTPS_PROXY", "ALL_PROXY",
        "DOTNET_STARTUP_HOOKS", "DOTNET_gcServer", "DOTNET_GCHeapHardLimitPercent", "DOTNET_GCHeapAffinitizeMask",
    ];

    [Theory]
    [Trait("Job", "trap: DYD-723 command input is bounded at 1 MiB, so a longer command is refused on every attempt")]
    [InlineData("Bash")]
    [InlineData("PowerShell")]
    public async Task CommandPastOneMebibyte_IsRefusedOnEveryAttempt(string tool)
    {
        await InitProjectAsync();
        var command = "echo ready".PadRight(MiB + 1, ' ');

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var run = Guard(tool, command);
            AssertTooComplex(run);
            Assert.Contains(LengthRefusal, run.Stdout, StringComparison.OrdinalIgnoreCase);
        }
    }

    // Within the bound every dangerous rule still reads the text, each inside its 250 ms budget, and on
    // a loaded host one may pass it and refuse the call as too complex, failing closed as specified.
    // So the case asks only what the bound decides: it never refuses this command for its length.
    [Theory]
    [Trait("Job", "trap: DYD-723 a command of exactly 1 MiB is within the input bound, so the bound never refuses it")]
    [InlineData("Bash")]
    [InlineData("PowerShell")]
    public async Task CommandOfExactlyOneMebibyte_IsWithinTheBound(string tool)
    {
        await InitProjectAsync();

        var run = Guard(tool, "echo ready".PadRight(MiB, ' '));

        Assert.True(run.ExitCode == 0, $"exit {run.ExitCode}, {run.Elapsed}\n{run.Stderr}");
        Assert.DoesNotContain(LengthRefusal, run.Stdout + run.Stderr, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("internal error", run.Stderr, StringComparison.OrdinalIgnoreCase);
    }

    // Past 32 groups a reading stops; a command string a shell runs is read eight levels below the
    // command. The first row is DYD-723's own input: printf and 64 unclosed $( did not finish in 120 s.
    [Theory]
    [Trait("Job", "trap: DYD-723 nesting past the reading bound, closed or unclosed, deep or long, in a group or behind shells, is refused promptly as too complex")]
    [InlineData("Bash", "unclosed", 64, 0)]
    [InlineData("PowerShell", "unclosed", 64, 0)]
    [InlineData("PowerShell", "unclosed", 300_000, 0)]
    [InlineData("Bash", "substitution", 33, 0)]
    [InlineData("PowerShell", "substitution", 33, 0)]
    [InlineData("Bash", "subshell", 33, 0)]
    [InlineData("PowerShell", "argument group", 33, 0)]
    [InlineData("PowerShell", "array", 33, 0)]
    [InlineData("Bash", "quoted substitution", 33_333, 0)]
    [InlineData("Bash", "quoted substitution", 40, 9)]
    public async Task NestingPastTheBound_IsRefusedPromptly(string tool, string shape, int levels, int shells)
    {
        await InitProjectAsync();

        AssertTooComplex(Guard(tool, Nested(shape, levels, shells)));
    }

    [Theory]
    [Trait("Job", "trap: DYD-723 nesting at the reading bound is read as before, not refused")]
    [InlineData("Bash", "substitution", 32, 0)]
    [InlineData("PowerShell", "substitution", 32, 0)]
    [InlineData("Bash", "subshell", 32, 0)]
    [InlineData("PowerShell", "argument group", 32, 0)]
    [InlineData("PowerShell", "array", 32, 0)]
    [InlineData("Bash", "quoted substitution", 16, 8)]
    public async Task NestingAtTheBound_IsAllowed(string tool, string shape, int levels, int shells)
    {
        await InitProjectAsync();

        AssertAllowed(Guard(tool, Nested(shape, levels, shells)));
    }

    // A native sub-agent's call (agent_id) takes its own dispatch to the shell guard. The 1 MiB check
    // runs before any dispatch, so only the nesting bound is asked again here.
    [Theory]
    [Trait("Job", "trap: DYD-723 nesting past the reading bound is refused promptly as too complex in a sub-agent's shell call too")]
    [InlineData("Bash", "substitution")]
    [InlineData("PowerShell", "array")]
    [InlineData("Bash", "unclosed")]
    public async Task NestingPastTheBound_InTheWorkerLane_IsRefusedPromptly(string tool, string shape)
    {
        await InitProjectAsync();

        AssertTooComplex(Guard(tool, Nested(shape, shape == "unclosed" ? 64 : 33, 0), agentId: "wkr-1"));
    }

    // pwsh reads '' in a single-quoted string as one quote. The reading once recursed per pair, and
    // 10,000 pairs overflowed a 1 MB stack. 200,000 pairs would need well past any main thread's stack,
    // and an overflow ends the process with no answer. As at the 1 MiB bound, a rule may run out of its
    // budget on a loaded host and refuse the call as too complex; that is an answer too.
    [Fact]
    [Trait("Job", "trap: DYD-723 doubled single quotes were read recursively and overflowed the stack, so the guard gave no answer")]
    public async Task DoubledSingleQuotes_AreReadWithoutOverflowingTheStack()
    {
        await InitProjectAsync();

        var run = Guard("PowerShell", "echo '" + string.Concat(Enumerable.Repeat("''", 200_000)) + "'");

        Assert.True(run.ExitCode == 0, $"no answer: exit {run.ExitCode}, {run.Elapsed}\n{run.Stderr}");
        Assert.DoesNotContain("internal error", run.Stderr, StringComparison.OrdinalIgnoreCase);
        if (run.Stdout.Length > 0)
            AssertTooComplex(run);
    }

    private static string Nested(string shape, int levels, int shells)
    {
        string Repeat(string unit) => string.Concat(Enumerable.Repeat(unit, levels));
        var command = shape switch
        {
            "unclosed" => "printf x " + Repeat("$("),
            "substitution" => "echo " + Repeat("$(") + "x" + Repeat(")"),
            "subshell" => Repeat("(") + "x" + Repeat(")"),
            "argument group" => "Write-Output " + Repeat("a (") + "y" + Repeat(")"),
            "array" => "Write-Output " + Repeat("@(") + "y" + Repeat(")"),
            "quoted substitution" => "echo " + Repeat("\"$(") + "x" + Repeat(")\""),
            _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, null),
        };
        for (var shell = 0; shell < shells; shell++)
            command = "bash -c '" + command.Replace("'", "'\"'\"'") + "'";
        return command;
    }

    private static void AssertTooComplex(GuardRun run)
    {
        Assert.True(run.ExitCode == 0 && run.Stdout.Length > 0, $"not refused: exit {run.ExitCode}, {run.Elapsed}\n{run.Stderr}");
        using var json = JsonDocument.Parse(run.Stdout);
        var output = json.RootElement.GetProperty("hookSpecificOutput");
        Assert.Equal("deny", output.GetProperty("permissionDecision").GetString());
        var reason = output.GetProperty("permissionDecisionReason").GetString()!;
        Assert.True(reason.Contains("too complex to verify", StringComparison.OrdinalIgnoreCase), $"refused, but not as too complex:\n{reason}");
    }

    // An out-of-memory fault inside the guard's decision fails open as an internal error, so an
    // allowed answer counts only without one.
    private static void AssertAllowed(GuardRun run)
    {
        Assert.True(run.ExitCode == 0 && run.Stdout.Length == 0, $"not allowed: exit {run.ExitCode}, {run.Elapsed}\n{run.Stdout}\n{run.Stderr}");
        Assert.DoesNotContain("internal error", run.Stderr, StringComparison.OrdinalIgnoreCase);
    }

    private sealed record GuardRun(int ExitCode, string Stdout, string Stderr, TimeSpan Elapsed);

    private GuardRun Guard(string tool, string command, string? agentId = null)
    {
        // The host the test run itself uses, so no PATH entry chooses another dotnet.
        var host = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } path && File.Exists(path) ? path : "dotnet";
        var start = new ProcessStartInfo(host)
        {
            WorkingDirectory = TestDir,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in new[] { fixture.DllPath, "guard", "--host", "claude" })
            start.ArgumentList.Add(argument);
        foreach (var name in start.Environment.Keys.ToList())
            if (Cleared.Contains(name) || name.StartsWith("XDG_", StringComparison.Ordinal) || name.StartsWith("DYDO_", StringComparison.Ordinal)
                || name.StartsWith("GIT_", StringComparison.OrdinalIgnoreCase))
                start.Environment.Remove(name);
        start.Environment["DOTNET_GCHeapHardLimit"] = HeapLimit;

        var clock = Stopwatch.StartNew();
        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        // Written beside the wait, so a child that stops reading its input still meets the deadline.
        var payload = Hook(tool, new { command }, agentId);
        var input = Task.Run(() =>
        {
            try
            {
                process.StandardInput.Write(payload);
                process.StandardInput.Close();
            }
            catch (IOException)
            {
                // The child closed its input early; its answer, or the deadline, decides the case.
            }
        });
        if (!process.WaitForExit(Deadline))
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
            Assert.Fail($"the guard was still reading after {Deadline.TotalSeconds:0} s and was killed");
        }
        process.WaitForExit();
        input.Wait();
        return new GuardRun(process.ExitCode, stdout.Result, stderr.Result, clock.Elapsed);
    }
}

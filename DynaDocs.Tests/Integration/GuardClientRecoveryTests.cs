namespace DynaDocs.Tests.Integration;

using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using DynaDocs.Services.GuardClient;
using DynaDocs.Utils;

/// <summary>
/// Warm service survives a daemon that stops answering (DYD-2428, DYD-2436). A daemon stuck on a call retires itself at
/// its stuck budget, stopping the call's hooks; clients never stop a daemon. A client sends a call only to a daemon
/// whose liveness probe, answered off its call queue, says it is ready, and otherwise runs the guard itself, unsent. A
/// real daemon is made stuck, or slow, by a project hook on Glob calls only, so a later Bash call meets no hook.
/// </summary>
[Collection("Integration")]
public sealed class GuardClientRecoveryTests : GuardClientTestBase
{
    [SkippableFact]
    [Trait("Job", "contract: DYD-2436, a daemon stuck on a call: that call is refused once, clients meanwhile pass it by unsent and stop nothing, and at its stuck budget it stops the call's hooks and retires itself, so a new daemon serves the next call")]
    public async Task ADaemonStuckOnACall_RetiresItself_AndANewOneServesTheNextCall()
    {
        var hook = Path.Combine(TestDir, "hook.pid");
        await ProjectWithGlobHook($"echo $$ > '{hook}'\nexec sleep 600\n");
        var directory = NewEndpointDirectory();
        var stuck = Serve(directory, "--stuck-seconds", "5");
        var budgets = new GuardClientBudgets(TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(1)) { Queue = TimeSpan.FromMilliseconds(500) };
        var since = Stopwatch.StartNew();

        var first = await Client(directory, budgets).AnswerAsync(GlobCall());
        var during = await Task.WhenAll(Client(directory, budgets).AnswerAsync(HookCall("PreToolUse")), Client(directory, budgets).AnswerAsync(HookCall("PreToolUse")));
        var stillServing = !stuck.Process.HasExited;
        var retired = stuck.WaitForExit(ExitBound);
        var retiredAfter = since.Elapsed;
        var hookStopped = await GoneAsync(int.Parse(File.ReadAllText(hook).Trim(), CultureInfo.InvariantCulture));
        var after = await Client(directory, budgets).AnswerAsync(HookCall("PreToolUse"));

        Assert.Equal(GuardFallbackCause.Uncertain, first.Unanswered?.Cause);
        Assert.All(during, result => Assert.Equal(GuardFallbackCause.Busy, result.Unanswered?.Cause));
        Assert.True(stillServing, "a client stopped the stuck daemon");
        Assert.True(retired, $"the stuck daemon never retired:\n{stuck.Log}");
        Assert.True(retiredAfter >= TimeSpan.FromSeconds(5), $"the daemon retired {retiredAfter.TotalSeconds:0.0} s in, before its 5 s stuck budget");
        Assert.Contains("ran past its 5 s stuck budget", stuck.Log);
        Assert.True(hookStopped, "the stuck call's hook still runs after its daemon retired");
        AssertAnswered(after);
        Assert.Equal(2, FellBackOn.Count);
        Assert.Single(Launched);
        Assert.Equal(["uncertain", "busy", "busy"], new GuardFallbackLog(new GuardDaemonEndpoint(directory)).Read().Select(entry => entry.Cause));
    }

    [SkippableFact]
    [Trait("Job", "contract: DYD-2436, the twin of the stuck case: a daemon on a legitimately slow call under its stuck budget never retires, and a later call queues behind it within the queue budget and is passed by past it")]
    public async Task ADaemonOnASlowCall_NeverRetires_AndLaterCallsQueueOrPassItBy()
    {
        await ProjectWithGlobHook("sleep 3\nprintf '%s' '{\"severity\":\"notice\",\"message\":\"slept\"}'\n");
        var directory = NewEndpointDirectory();
        var daemon = Serve(directory, "--stuck-seconds", "6");
        var patient = new GuardClientBudgets(TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));

        var slow = Client(directory, patient).AnswerAsync(GlobCall());
        await Task.Delay(TimeSpan.FromSeconds(1));
        var hurried = await Client(directory, patient with { Queue = TimeSpan.FromMilliseconds(500) }).AnswerAsync(HookCall("PreToolUse"));
        var queued = await Client(directory, patient with { Queue = TimeSpan.FromSeconds(10) }).AnswerAsync(HookCall("PreToolUse"));

        AssertAnswered(await slow);
        Assert.Equal(GuardFallbackCause.Busy, hurried.Unanswered?.Cause);
        AssertAnswered(queued);
        Assert.False(daemon.Process.HasExited, $"the daemon on a slow call retired:\n{daemon.Log}");
        Assert.Empty(Launched);
        Assert.Equal(["busy"], new GuardFallbackLog(new GuardDaemonEndpoint(directory)).Read().Select(entry => entry.Cause));
    }

    [SkippableFact]
    [Trait("Job", "contract: DYD-2436, a frozen daemon, holding the endpoint with its probe unanswered: each call runs the guard itself, unsent, so none is refused and, once the daemon thaws, none is run again; the daemon is never stopped")]
    public async Task AFrozenDaemon_IsPassedByUnsent_OnEveryCall()
    {
        Skip.If(OperatingSystem.IsWindows(), "a process is frozen here by SIGSTOP");
        var project = await NewProjectAsync("frozen", SecretsOffLimits);
        var runs = Path.Combine(project, "runs.log");
        WriteFile("frozen/hooks/common/count.sh", $"#!/bin/sh\necho ran >> '{runs}'\n");
        WriteFile("frozen/hooks/common/count.hook.json", "{\"run\": [\"sh\", \"count.sh\"], \"events\": [\"PreToolUse\"], \"matcher\": \"Bash\", \"timeout\": 10}");
        var directory = NewEndpointDirectory();
        var frozen = Serve(directory);
        Signal(frozen.Process, "-STOP");

        var whileFrozen = new List<GuardClientResult>();
        for (var call = 0; call < 2; call++)
            whileFrozen.Add(await Client(directory).AnswerAsync(HookCall("PreToolUse")));
        Signal(frozen.Process, "-CONT");
        var thawed = await Client(directory).AnswerAsync(HookCall("PreToolUse"));

        Assert.All(whileFrozen, result => Assert.Equal(GuardFallbackCause.Unresponsive, result.Unanswered?.Cause));
        Assert.Equal(2, FellBackOn.Count);
        AssertAnswered(thawed);
        Assert.False(frozen.Process.HasExited, "the frozen daemon was stopped");
        Assert.Empty(Launched);
        Assert.Equal(["ran"], File.ReadAllLines(runs));
        Assert.Equal(["unresponsive", "unresponsive"], new GuardFallbackLog(new GuardDaemonEndpoint(directory)).Read().Select(entry => entry.Cause));
    }

    private static GuardCall GlobCall() => GuardCall.FromThisProcess(DydoVersion.Current, ["--host", "claude"], JsonSerializer.Serialize(new Dictionary<string, object>
    {
        ["session_id"] = TestSessionId,
        ["hook_event_name"] = "PreToolUse",
        ["tool_name"] = "Glob",
        ["tool_input"] = new Dictionary<string, string> { ["pattern"] = "*.md" },
    }));

    // A project whose Glob calls meet a hook running the sh script after its #! line.
    private async Task ProjectWithGlobHook(string script)
    {
        Skip.If(OperatingSystem.IsWindows(), "the test hook is a POSIX sh script");
        await NewProjectAsync("hooked", SecretsOffLimits);
        WriteFile("hooked/hooks/common/glob.sh", "#!/bin/sh\n" + script);
        WriteFile("hooked/hooks/common/glob.hook.json", "{\"run\": [\"sh\", \"glob.sh\"], \"events\": [\"PreToolUse\"], \"matcher\": \"Glob\", \"timeout\": 1000}");
    }

    private static void Signal(Process process, string signal) => Signal(process.Id, signal);

    private static void Signal(int pid, string signal)
    {
        using var kill = Process.Start("kill", [signal, pid.ToString(CultureInfo.InvariantCulture)]);
        kill.WaitForExit();
    }

    // Whether the process is gone within the exit bound; one still running is stopped here, so no test leaves it behind.
    private static async Task<bool> GoneAsync(int pid)
    {
        var since = Stopwatch.StartNew();
        while (since.Elapsed < ExitBound)
        {
            try
            {
                using var process = Process.GetProcessById(pid);
                if (process.HasExited)
                    return true;
            }
            catch (ArgumentException)
            {
                return true;
            }

            await Task.Delay(100);
        }

        Signal(pid, "-KILL");
        return false;
    }
}

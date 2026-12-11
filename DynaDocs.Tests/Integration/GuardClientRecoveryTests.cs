namespace DynaDocs.Tests.Integration;

using System.Diagnostics;
using System.Text.Json;
using DynaDocs.Services.GuardClient;
using DynaDocs.Utils;

/// <summary>
/// The guard client recovers warm service from a daemon stuck on a call (DYD-2428). A real daemon is made stuck, or
/// slow, by a project hook that sleeps on Glob calls only, so a later Bash call meets no hook. The client reads the
/// daemon's liveness answer, given off its call queue, before it sends a call.
/// </summary>
[Collection("Integration")]
public sealed class GuardClientRecoveryTests : GuardClientTestBase
{
    [SkippableFact]
    [Trait("Job", "contract: DYD-2428, a daemon stuck on a call: that call is refused once, the next is served by a fallback never sent to it, and once the stuck budget passes the daemon is stopped and a new one serves")]
    public async Task ADaemonStuckOnACall_IsRefusedOnce_ThenPassedBy_ThenReplaced()
    {
        var directory = await ProjectWithGlobHook(seconds: 600);
        var stuck = Serve(directory);
        var budgets = new GuardClientBudgets(TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(1)) { Queue = TimeSpan.FromMilliseconds(500), Stuck = TimeSpan.FromSeconds(4) };
        var client = Client(directory, budgets);
        var watch = Stopwatch.StartNew();

        var first = await client.AnswerAsync(GlobCall());
        var next = await client.AnswerAsync(HookCall("PreToolUse"));
        var stillServing = !stuck.Process.HasExited;
        await Task.Delay(Max(TimeSpan.Zero, budgets.Stuck + TimeSpan.FromMilliseconds(500) - watch.Elapsed));
        var after = await client.AnswerAsync(HookCall("PreToolUse"));

        Assert.Equal(GuardFallbackCause.Uncertain, first.Unanswered?.Cause);
        Assert.Equal(GuardFallbackCause.Busy, next.Unanswered?.Cause);
        Assert.True(stillServing, "the stuck daemon was stopped before its call passed the stuck budget");
        Assert.Contains("NOTICE: dydo guard fell back: its daemon could not answer (busy: ", next.Answer.Stdout);
        Assert.Single(FellBackOn);
        AssertAnswered(after);
        Assert.True(stuck.WaitForExit(ExitBound), "the stuck daemon was never stopped");
        Assert.Single(Launched);
        Assert.Equal(["uncertain", "busy", "replaced"], new GuardFallbackLog(new GuardDaemonEndpoint(directory)).Read().Select(entry => entry.Cause));
    }

    [SkippableFact]
    [Trait("Job", "contract: DYD-2428, a daemon on a legitimately slow call is never stopped: a later call queues behind it within the queue budget and falls back past it")]
    public async Task ADaemonOnASlowCall_IsNotStopped_AndLaterCallsQueueOrPassItBy()
    {
        var directory = await ProjectWithGlobHook(seconds: 3);
        var daemon = Serve(directory);
        var patient = new GuardClientBudgets(TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30)) { Stuck = TimeSpan.FromSeconds(10) };

        var slow = Client(directory, patient).AnswerAsync(GlobCall());
        await Task.Delay(TimeSpan.FromSeconds(1));
        var hurried = await Client(directory, patient with { Queue = TimeSpan.FromMilliseconds(500) }).AnswerAsync(HookCall("PreToolUse"));
        var queued = await Client(directory, patient with { Queue = TimeSpan.FromSeconds(10) }).AnswerAsync(HookCall("PreToolUse"));

        AssertAnswered(await slow);
        Assert.Equal(GuardFallbackCause.Busy, hurried.Unanswered?.Cause);
        AssertAnswered(queued);
        Assert.False(daemon.Process.HasExited, "the daemon on a slow call was stopped");
        Assert.Empty(Launched);
        Assert.Equal(["busy"], new GuardFallbackLog(new GuardDaemonEndpoint(directory)).Read().Select(entry => entry.Cause));
    }

    [SkippableFact]
    [Trait("Job", "contract: DYD-2428, a daemon that holds the endpoint and leaves its liveness probe unanswered is stopped, and a new one serves the call")]
    public async Task AFrozenDaemon_IsStopped_AndANewOneServes()
    {
        Skip.If(OperatingSystem.IsWindows(), "a process is frozen here by SIGSTOP");
        await NewProjectAsync("frozen", SecretsOffLimits);
        var directory = NewEndpointDirectory();
        var frozen = Serve(directory);
        using (var stop = Process.Start("kill", ["-STOP", frozen.Process.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)]))
            await stop.WaitForExitAsync();

        var result = await Client(directory).AnswerAsync(HookCall("PreToolUse"));

        AssertAnswered(result);
        Assert.True(frozen.WaitForExit(ExitBound), "the frozen daemon was never stopped");
        Assert.Single(Launched);
        var entry = Assert.Single(new GuardFallbackLog(new GuardDaemonEndpoint(directory)).Read());
        Assert.Equal("replaced", entry.Cause);
        Assert.Contains("liveness probe unanswered", entry.Detail);
    }

    private static TimeSpan Max(TimeSpan left, TimeSpan right) => left > right ? left : right;

    private static GuardCall GlobCall() => GuardCall.FromThisProcess(DydoVersion.Current, ["--host", "claude"], JsonSerializer.Serialize(new Dictionary<string, object>
    {
        ["session_id"] = TestSessionId,
        ["hook_event_name"] = "PreToolUse",
        ["tool_name"] = "Glob",
        ["tool_input"] = new Dictionary<string, string> { ["pattern"] = "*.md" },
    }));

    // A project whose Glob calls meet a hook sleeping for seconds, and its endpoint.
    private async Task<string> ProjectWithGlobHook(int seconds)
    {
        Skip.If(OperatingSystem.IsWindows(), "the test hook is a POSIX sh script");
        await NewProjectAsync("hooked", SecretsOffLimits);
        WriteFile("hooked/hooks/common/sleepy.sh", $"#!/bin/sh\nsleep {seconds}\nprintf '%s' '{{\"severity\":\"notice\",\"message\":\"slept\"}}'\n");
        WriteFile("hooked/hooks/common/sleepy.hook.json", "{\"run\": [\"sh\", \"sleepy.sh\"], \"events\": [\"PreToolUse\"], \"matcher\": \"Glob\", \"timeout\": 1000}");
        return NewEndpointDirectory();
    }
}

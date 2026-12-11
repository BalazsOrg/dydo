namespace DynaDocs.Tests.Integration;

using System.Diagnostics;
using System.Text.Json;
using DynaDocs.Commands;
using DynaDocs.Services.GuardClient;
using DynaDocs.Services.GuardDaemon;

/// <summary>
/// The guard client evaluates one call once (DYD-2429, from DYD-2425's first blocker). A call counts as sent once its
/// whole frame is written. Before that, the client may try another daemon or the fallback. After it, with no reply
/// saying the daemon did not run it, the outcome is uncertain: the client runs the call no more and refuses it, loudly.
/// </summary>
[Collection("Integration")]
public sealed class GuardClientOnceTests : GuardClientTestBase
{
    // Bigger than any socket or pipe buffer, so a daemon that never reads it leaves its write unfinished.
    private static readonly string UnsendableStdin = new('x', 8 << 20);

    private int _guardRuns;

    [SkippableFact]
    [Trait("Job", "contract: DYD-2429 item 1, a warn hook whose daemon reply comes too late: the uncertain call is refused once and never run again, so its identical retry passes")]
    public async Task AWarnHooksFirstAttempt_IsRefusedExactlyOnce_WhenTheDaemonsReplyComesTooLate()
    {
        Skip.If(OperatingSystem.IsWindows(), "the test hook is a POSIX sh script");
        await NewProjectAsync("once", SecretsOffLimits);
        WriteFile("once/hooks/common/slow-warn.sh", "#!/bin/sh\nsleep 2\nprintf '%s' '{\"severity\":\"warn\",\"message\":\"think twice\"}'\n");
        WriteFile("once/hooks/common/slow-warn.hook.json", "{\"run\": [\"sh\", \"slow-warn.sh\"], \"events\": [\"PreToolUse\"], \"timeout\": 10}");
        var directory = NewEndpointDirectory();
        Serve(directory);
        var endpoint = new GuardDaemonEndpoint(directory);
        var call = HookCall("PreToolUse");

        var first = await new GuardClient(endpoint, NoStart, GuardAsync, new(TimeSpan.FromSeconds(30), TimeSpan.FromMilliseconds(500))).AnswerAsync(call);
        var retry = await new GuardClient(endpoint, NoStart, GuardAsync, Patient).AnswerAsync(call);

        Assert.Equal(GuardFallbackCause.Uncertain, first.Unanswered?.Cause);
        Assert.Equal("deny", Decision(first.Answer));
        Assert.Contains("Retry the call.", first.Answer.Stdout);
        AssertAnswered(retry);
        Assert.True((retry.Answer.ExitCode, Decision(retry.Answer)) == (0, null), $"the retry was refused:\n{retry.Answer.Stdout}{retry.Answer.Stderr}");
        Assert.Equal(0, _guardRuns);
        Assert.Equal("uncertain", Assert.Single(new GuardFallbackLog(endpoint).Read()).Cause);
    }

    [Theory]
    [Trait("Job", "contract: DYD-2429 item 1, a daemon that was sent the call and never replies leaves it uncertain: refused on each lane, reported after a landed write, logged, and never run again")]
    [InlineData("PreToolUse", 0, "BLOCKED: dydo guard cannot tell whether its daemon checked this call")]
    [InlineData("PostToolUse", 0, "NOTICE: dydo guard cannot tell whether its daemon finished the post-write checks of this call")]
    [InlineData(null, 2, "BLOCKED: dydo guard cannot tell whether its daemon checked this call")]
    public async Task ADaemonThatNeverReplies_LeavesTheCallUncertain_AndItIsRefusedNotRunAgain(string? hookEvent, int exitCode, string told)
    {
        var endpoint = new GuardDaemonEndpoint(NewEndpointDirectory());
        await using var stuck = FakeGuardDaemon.Serve(endpoint, 1, async (_, stop) =>
        {
            await Task.Delay(Timeout.Infinite, stop);
            return null;
        });
        var budgets = new GuardClientBudgets(TimeSpan.FromSeconds(30), TimeSpan.FromMilliseconds(500));
        var watch = Stopwatch.StartNew();

        var result = await Client(endpoint.Directory, budgets).AnswerAsync(HookCall(hookEvent));

        Assert.Equal(GuardFallbackCause.Uncertain, result.Unanswered?.Cause);
        Assert.InRange(watch.Elapsed, budgets.Reply, budgets.Reply + TimeSpan.FromSeconds(20));
        Assert.True(result.Answer.ExitCode == exitCode, $"exit {result.Answer.ExitCode}, expected {exitCode}:\n{result.Answer.Stderr}");
        Assert.StartsWith(told, result.Answer.Stderr);
        Assert.Equal((1, 0, 0), (stuck.Calls, FellBackOn.Count, Launched.Count));
        Assert.Equal("uncertain", Assert.Single(new GuardFallbackLog(endpoint).Read()).Cause);
        if (hookEvent == null)
            return;
        using var json = JsonDocument.Parse(result.Answer.Stdout);
        var output = json.RootElement.GetProperty("hookSpecificOutput");
        Assert.Equal(hookEvent == "PreToolUse" ? "deny" : null, Decision(result.Answer));
        Assert.StartsWith(told, output.GetProperty(hookEvent == "PreToolUse" ? "permissionDecisionReason" : "additionalContext").GetString());
        Assert.Contains("cannot tell", json.RootElement.GetProperty("systemMessage").GetString());
    }

    [SkippableFact]
    [Trait("Job", "contract: DYD-2429 item 1, a call queued behind a daemon's last call reached its backlog, so its loss is uncertain: it is refused rather than sent again, and the next call meets a new daemon")]
    public async Task ACallQueuedBehindADaemonsLastCall_IsRefusedNotSentAgain()
    {
        Skip.If(OperatingSystem.IsWindows(), "a named pipe keeps no backlog for a daemon on its way out");
        var endpoint = new GuardDaemonEndpoint(NewEndpointDirectory());
        var retiring = new GuardReply(GuardReplyStatus.Answered, 0, "", "the retiring daemon's answer\n", Retiring: true);
        var lastCallTaken = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finishLastCall = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var old = FakeGuardDaemon.Serve(endpoint, 1, async (_, _) =>
        {
            lastCallTaken.SetResult();
            await finishLastCall.Task;
            return retiring;
        });
        var client = Client(endpoint.Directory);

        var last = client.AnswerAsync(Call(ReadNotes));
        await lastCallTaken.Task;
        var queued = client.AnswerAsync(Call(ReadNotes));
        await Task.Delay(TimeSpan.FromSeconds(1));
        finishLastCall.SetResult();
        AssertAnswered(await last);
        var reached = await queued;
        await old.Stopped;
        var next = await client.AnswerAsync(Call(ReadNotes));

        Assert.Equal(GuardFallbackCause.Uncertain, reached.Unanswered?.Cause);
        Assert.Equal(2, reached.Answer.ExitCode);
        Assert.Empty(FellBackOn);
        AssertAnswered(next);
        Assert.Single(Launched);
    }

    [SkippableFact]
    [Trait("Job", "trap: DYD-2430 blocker 1, a fault after the guard ran, here the daemon's failed restore of its own deleted directory, was answered unserved, so the client ran the guard again; it is refused once, and the daemon retires")]
    public async Task AFaultAfterTheGuardRan_IsRefusedOnce_AndTheDaemonRetires()
    {
        Skip.If(OperatingSystem.IsWindows(), "the test hook is a POSIX sh script");
        var project = await NewProjectAsync("restore", SecretsOffLimits);
        var directory = NewEndpointDirectory();
        WriteFile("restore/hooks/common/remove-daemon-dir.sh",
            $"#!/bin/sh\n[ -e '{project}/removed' ] && exit 0\ntouch '{project}/removed'\nrm -rf '{directory}'\n");
        WriteFile("restore/hooks/common/remove-daemon-dir.hook.json", "{\"run\": [\"sh\", \"remove-daemon-dir.sh\"], \"events\": [\"PreToolUse\"], \"matcher\": \"Bash\", \"timeout\": 10}");
        var daemon = Serve(directory);
        var client = new GuardClient(new GuardDaemonEndpoint(directory), () => LaunchDaemon(directory), GuardAsync, Patient);
        var call = HookCall("PreToolUse");

        var first = await client.AnswerAsync(call);
        var retired = daemon.WaitForExit(ExitBound);
        var retry = await client.AnswerAsync(call);

        Assert.True(first.Unanswered?.Cause == GuardFallbackCause.Uncertain, $"{first.Unanswered}");
        Assert.Contains("could not finish the call: DirectoryNotFoundException", first.Unanswered!.Detail);
        Assert.Equal("deny", Decision(first.Answer));
        Assert.Contains("Retry the call.", first.Answer.Stdout);
        Assert.True(retired, $"the daemon kept serving after a call it could not restore from:\n{daemon.Log}");
        AssertAnswered(retry);
        Assert.Null(Decision(retry.Answer));
        Assert.Equal((0, 1), (_guardRuns, Launched.Count));
        Assert.Equal("uncertain", Assert.Single(new GuardFallbackLog(new GuardDaemonEndpoint(directory)).Read()).Cause);
    }

    [Fact]
    [Trait("Job", "trap: DYD-2432, a reply status this client cannot read was taken for unserved, so the client ran the guard again; it is uncertain, and the call is refused once")]
    public async Task AReplyStatusTheClientCannotRead_IsUncertain()
    {
        var endpoint = new GuardDaemonEndpoint(NewEndpointDirectory());
        await using var newer = FakeGuardDaemon.Serve(endpoint, 1, (_, _) => Task.FromResult<GuardReply?>(new((GuardReplyStatus)7, 0, "", "a status from a later protocol\n")));

        var result = await Client(endpoint.Directory).AnswerAsync(HookCall("PreToolUse"));

        Assert.Equal(GuardFallbackCause.Uncertain, result.Unanswered?.Cause);
        Assert.Contains("status 7", result.Unanswered!.Detail);
        Assert.Equal("deny", Decision(result.Answer));
        Assert.Equal((1, 0), (newer.Calls, FellBackOn.Count));
    }

    [Fact]
    [Trait("Job", "contract: DYD-2429 item 1, a call that could not be sent whole reached no daemon: it is tried once more, then falls back")]
    public async Task ACallThatCannotBeSentWhole_IsTriedOnceMore_ThenFallsBack()
    {
        var endpoint = new GuardDaemonEndpoint(NewEndpointDirectory());
        await using var dropping = FakeGuardDaemon.Unread(endpoint, 2, holding: false);

        var result = await Client(endpoint.Directory).AnswerAsync(Call(ReadNotes) with { Stdin = UnsendableStdin });

        Assert.Equal(GuardFallbackCause.Lost, result.Unanswered?.Cause);
        Assert.Equal((2, 1, 0), (dropping.Calls, FellBackOn.Count, Launched.Count));
    }

    [Fact]
    [Trait("Job", "contract: DR 075 §8 and DYD-2429 item 1, a daemon that never reads the call falls back once the reply budget is spent: the call never reached it")]
    public async Task ADaemonThatNeverReadsTheCall_FallsBackAtTheReplyBudget()
    {
        var endpoint = new GuardDaemonEndpoint(NewEndpointDirectory());
        await using var holding = FakeGuardDaemon.Unread(endpoint, 1, holding: true);
        var budgets = new GuardClientBudgets(TimeSpan.FromSeconds(30), TimeSpan.FromMilliseconds(500));
        var watch = Stopwatch.StartNew();

        var result = await Client(endpoint.Directory, budgets).AnswerAsync(Call(ReadNotes) with { Stdin = UnsendableStdin });

        Assert.Equal(GuardFallbackCause.ReplyTimeout, result.Unanswered?.Cause);
        Assert.InRange(watch.Elapsed, budgets.Reply, budgets.Reply + TimeSpan.FromSeconds(20));
        Assert.Equal((1, 1, 0), (holding.Calls, FellBackOn.Count, Launched.Count));
    }

    private static GuardDaemonLaunch NoStart() => throw new InvalidOperationException("the case's daemon already serves");

    private static string? Decision(GuardAnswer answer)
    {
        if (answer.Stdout.Trim().Length == 0)
            return null;
        using var json = JsonDocument.Parse(answer.Stdout);
        return json.RootElement.GetProperty("hookSpecificOutput").TryGetProperty("permissionDecision", out var decision) ? decision.GetString() : null;
    }

    // The real guard in this process, as dydo guard client falls back: a second run of the call would meet the warn
    // register the daemon's run left.
    private async Task<GuardAnswer> GuardAsync(GuardCall call)
    {
        Interlocked.Increment(ref _guardRuns);
        var reply = await GuardInvocation.RunAsync(call, GuardCommand.RunAsMainAsync);
        return new GuardAnswer(reply.ExitCode, reply.Stdout, reply.Stderr);
    }
}

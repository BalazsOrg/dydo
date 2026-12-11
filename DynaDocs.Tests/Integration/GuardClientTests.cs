namespace DynaDocs.Tests.Integration;

using System.Diagnostics;
using System.Text.Json;
using DynaDocs.Commands;
using DynaDocs.Services.GuardClient;

/// <summary>
/// The guard client's core (DR 075 §8, DYD-2424): how it reaches or starts a daemon and when it falls back. Where a
/// daemon must misbehave on cue, a <see cref="FakeGuardDaemon"/> stands on the real endpoint. That a warm client answers
/// every guard call as <c>dydo guard</c> does is proven by the guard suite run through it (<see cref="GuardClientSeam"/>);
/// that it evaluates one call once is <see cref="GuardClientOnceTests"/>.
/// </summary>
[Collection("Integration")]
public sealed class GuardClientTests : GuardClientTestBase
{
    [Fact]
    [Trait("Job", "contract: DR 075 §8 and DYD-2424 items 2 and 3, a warm call is the running daemon's answer, as dydo guard gives it, and starts no daemon")]
    public async Task AWarmCall_IsTheRunningDaemonsAnswer_AndStartsNothing()
    {
        await NewProjectAsync("warm", SecretsOffLimits);
        var directory = NewEndpointDirectory();
        Serve(directory);
        string[] argv = ["--action", "read", "--path", "secrets/key.txt"];

        var result = await Client(directory, start: () => throw new InvalidOperationException("a warm call started a daemon")).AnswerAsync(Call(argv));
        var direct = await RunAsync(GuardCommand.Create(), argv);

        AssertAnswered(result);
        Assert.Equal((2, direct.Stdout, direct.Stderr), (result.Answer.ExitCode, result.Answer.Stdout, result.Answer.Stderr));
        Assert.Equal(2, direct.ExitCode);
    }

    [Fact]
    [Trait("Job", "contract: DR 075 §8 and DYD-2424 item 3, with no daemon the client starts one, and that one serves the next call")]
    public async Task NoDaemon_TheClientStartsOne_ThatServesTheNextCall()
    {
        var client = Client(NewEndpointDirectory());

        var first = await client.AnswerAsync(Call(ReadNotes));
        var next = await client.AnswerAsync(Call(ReadNotes));

        AssertAnswered(first);
        AssertAnswered(next);
        var daemon = Assert.Single(Launched);
        Assert.False(daemon.Process.HasExited, "the daemon the client started has exited");
    }

    [Fact]
    [Trait("Job", "contract: DYD-2424 item 3, two clients racing to start a daemon are both answered, and leave one daemon serving")]
    public async Task TwoClientsRacing_AreBothAnswered_AndLeaveOneDaemonServing()
    {
        var directory = NewEndpointDirectory();

        var raced = await Task.WhenAll(Client(directory).AnswerAsync(Call(ReadNotes)), Client(directory).AnswerAsync(Call(ReadNotes)));

        foreach (var result in raced)
            AssertAnswered(result);
        var giveUp = Stopwatch.StartNew();
        while (Launched.Count(daemon => !daemon.Process.HasExited) > 1 && giveUp.Elapsed < ExitBound)
            await Task.Delay(50);
        var serving = Assert.Single(Launched, daemon => !daemon.Process.HasExited);
        Assert.All(Launched.Where(daemon => daemon != serving), daemon => Assert.Equal(0, daemon.Process.ExitCode));
        var launched = Launched.Count;
        AssertAnswered(await Client(directory).AnswerAsync(Call(ReadNotes)));
        Assert.Equal(launched, Launched.Count);
    }

    [Fact]
    [Trait("Job", "trap: DYD-2424 item 3, a client whose own daemon lost the start race, and exited beside the winner still starting, fell back instead of waiting for the winner")]
    public async Task ADaemonThatLostTheStartRace_IsNoFailure_AndTheClientWaitsForTheWinner()
    {
        var directory = NewEndpointDirectory();
        var won = new GuardReply(GuardReplyStatus.Answered, 0, "", "the winner's answer\n");
        FakeGuardDaemon? winner = null;
        var client = Client(directory, start: () =>
        {
            winner = FakeGuardDaemon.Serve(new GuardDaemonEndpoint(directory), 1, (_, _) => Task.FromResult<GuardReply?>(won), start: TimeSpan.FromSeconds(3));
            return LaunchDaemon(directory);
        });

        GuardClientResult result;
        try
        {
            result = await client.AnswerAsync(Call(ReadNotes));
        }
        finally
        {
            if (winner != null)
                await winner.DisposeAsync();
        }

        AssertAnswered(result);
        Assert.Equal("the winner's answer\n", result.Answer.Stderr);
        var lost = Assert.Single(Launched);
        Assert.True(lost.Process.WaitForExit(ExitBound) && lost.Process.ExitCode == 0, $"the daemon that lost the race did not exit 0: {lost.ExitNote()}");
    }

    [SkippableFact]
    [Trait("Job", "contract: DYD-2424 item 3, a socket file left by a daemon that died refuses the call, and the client starts a daemon in its place")]
    public async Task AStaleSocket_IsReplacedByADaemonTheClientStarts()
    {
        Skip.If(OperatingSystem.IsWindows(), "a named pipe leaves no file behind");
        var directory = NewEndpointDirectory();
        var killed = Serve(directory);
        killed.Process.Kill(entireProcessTree: true);
        Assert.True(killed.WaitForExit(ExitBound), killed.Log);
        Assert.True(File.Exists(killed.Endpoint.SocketPath), "the kill left no stale socket behind");

        var result = await Client(directory).AnswerAsync(Call(ReadNotes));

        AssertAnswered(result);
        Assert.Single(Launched);
    }

    [Fact]
    [Trait("Job", "contract: DYD-2424 item 3 and DYD-2436, a daemon that says it retires is replaced on the next call, which waits it out, never sent to it while it still listens")]
    public async Task ARetiringDaemon_IsReplacedOnTheNextCall()
    {
        var directory = NewEndpointDirectory();
        var retiring = new GuardReply(GuardReplyStatus.Answered, 0, "", "the retiring daemon's answer\n", Retiring: true);
        await using var old = FakeGuardDaemon.Serve(new GuardDaemonEndpoint(directory), 1, (_, _) => Task.FromResult<GuardReply?>(retiring), TimeSpan.FromMilliseconds(500));
        var client = Client(directory);

        var last = await client.AnswerAsync(Call(ReadNotes));
        var next = await client.AnswerAsync(Call(ReadNotes));

        AssertAnswered(last);
        Assert.Equal("the retiring daemon's answer\n", last.Answer.Stderr);
        AssertAnswered(next);
        Assert.Single(Launched);
        Assert.Equal(1, old.Calls);
    }

    [Fact]
    [Trait("Job", "contract: DR 075 §8 and DYD-2424 item 3, a daemon of another version refuses the call and exits, and the client starts its own and sends the call again at once")]
    public async Task AVersionRefusal_IsRetriedAtOnce_OnADaemonTheClientStarts()
    {
        var directory = NewEndpointDirectory();
        var refusal = new GuardReply(GuardReplyStatus.VersionMismatch, 0, "", "dydo guard daemon 0.0.1 serves only dydo 0.0.1\n", Retiring: true);
        await using var old = FakeGuardDaemon.Serve(new GuardDaemonEndpoint(directory), 1, (_, _) => Task.FromResult<GuardReply?>(refusal));

        var result = await Client(directory).AnswerAsync(Call(ReadNotes));

        AssertAnswered(result);
        Assert.Single(Launched);
        Assert.Equal(1, old.Calls);
    }

    [Fact]
    [Trait("Job", "contract: DYD-2424 item 3, a version refusal is retried once only: a second refusal falls back")]
    public async Task ASecondVersionRefusal_FallsBack()
    {
        var call = Call(ReadNotes) with { DydoVersion = "0.0.1" };

        var result = await Client(NewEndpointDirectory()).AnswerAsync(call);

        Assert.Equal(GuardFallbackCause.VersionRefused, result.Unanswered?.Cause);
        Assert.Equal(2, Launched.Count);
        Assert.Equal([call], FellBackOn);
    }

    [Fact]
    [Trait("Job", "contract: DR 075 §8 and DYD-2424 item 4, a daemon that cannot be started falls back at once, not at the end of the startup budget")]
    public async Task ADaemonThatCannotStart_FallsBackAtOnce()
    {
        var directory = NewEndpointDirectory();
        var budgets = new GuardClientBudgets(TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));
        var watch = Stopwatch.StartNew();

        var exits = await Client(directory, budgets, () => LaunchDaemon(directory, "--idle-seconds", "0")).AnswerAsync(Call(ReadNotes));
        var missing = await Client(directory, budgets, () => GuardDaemonLaunch.Start(Path.Combine(directory, "no-such-dydo"), [])).AnswerAsync(Call(ReadNotes));

        Assert.True(watch.Elapsed < budgets.Startup, $"falling back took {watch.Elapsed}");
        Assert.Equal(GuardFallbackCause.Unreachable, exits.Unanswered?.Cause);
        Assert.Contains("code 2: dydo guard daemon: --idle-seconds must be a positive whole number.", exits.Unanswered!.Detail);
        Assert.Equal(GuardFallbackCause.Unreachable, missing.Unanswered?.Cause);
        Assert.StartsWith("it could not start the daemon: ", missing.Unanswered!.Detail);
        Assert.Equal(2, FellBackOn.Count);
    }

    [Fact]
    [Trait("Job", "contract: DR 075 §8 and DYD-2424 item 4, a daemon that starts but never takes the call falls back once the startup budget is spent")]
    public async Task ADaemonThatNeverTakesTheCall_FallsBackAtTheStartupBudget()
    {
        var elsewhere = NewEndpointDirectory();
        var budgets = new GuardClientBudgets(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(30));
        var watch = Stopwatch.StartNew();

        var result = await Client(NewEndpointDirectory(), budgets, () => LaunchDaemon(elsewhere)).AnswerAsync(Call(ReadNotes));

        Assert.Equal(GuardFallbackCause.StartTimeout, result.Unanswered?.Cause);
        Assert.InRange(watch.Elapsed, budgets.Startup, budgets.Startup + TimeSpan.FromSeconds(20));
        Assert.Single(Launched);
    }

    [Fact]
    [Trait("Job", "contract: DR 075 §8 and DYD-2424 item 4, a call the daemon answers unserved falls back")]
    public async Task AnUnservedCall_FallsBack()
    {
        var directory = NewEndpointDirectory();
        Serve(directory);

        var result = await Client(directory).AnswerAsync(Call("daemon"));

        Assert.Equal(GuardFallbackCause.Unserved, result.Unanswered?.Cause);
        Assert.Contains("does not start a daemon inside itself", result.Unanswered!.Detail);
        Assert.Single(FellBackOn);
    }

    [Fact]
    [Trait("Job", "contract: DR 075 §8 and DYD-2424 item 5, each fallback is appended to the user's log with its time, project root, cause and argv")]
    public async Task AFallback_IsLogged_WithItsTimeProjectRootCauseAndArgv()
    {
        var project = await NewProjectAsync("logged", SecretsOffLimits);
        Environment.CurrentDirectory = Directory.CreateDirectory(Path.Combine(project, "src")).FullName;
        var directory = NewEndpointDirectory();
        var before = DateTimeOffset.UtcNow;

        await Client(directory, start: () => throw new IOException("no dydo here")).AnswerAsync(Call("--host", "claude"));

        var entry = Assert.Single(new GuardFallbackLog(new GuardDaemonEndpoint(directory)).Read());
        Assert.InRange(entry.Time, before, DateTimeOffset.UtcNow);
        Assert.Equal(project, entry.ProjectRoot);
        Assert.Equal(("unreachable", "it could not start the daemon: no dydo here"), (entry.Cause, entry.Detail));
        Assert.Equal(["--host", "claude"], entry.Argv);
    }

    [Theory]
    [Trait("Job", "contract: DYD-2424's central risk, a fallback never weakens a refusal: when the guard cannot run at all the call is refused, on each lane, and a PostToolUse call hears its checks did not run")]
    [InlineData("PreToolUse", 0, "BLOCKED: dydo guard could not check this call", "dydo guard could not run, so it refused the call: dydo is gone.")]
    [InlineData("PostToolUse", 0, "NOTICE: dydo guard could not run the post-write checks of this call", "dydo guard could not run the post-write checks of a call: dydo is gone.")]
    [InlineData(null, 2, "BLOCKED: dydo guard could not check this call", null)]
    public async Task AGuardThatCannotRun_RefusesTheCall(string? hookEvent, int exitCode, string told, string? user)
    {
        var client = new GuardClient(new GuardDaemonEndpoint(NewEndpointDirectory()), () => throw new IOException("no dydo here"),
            _ => throw new IOException("dydo is gone"), Patient);

        var answer = (await client.AnswerAsync(HookCall(hookEvent))).Answer;

        Assert.True(answer.ExitCode == exitCode, $"exit {answer.ExitCode}, expected {exitCode}:\n{answer.Stderr}");
        Assert.StartsWith(told, answer.Stderr);
        Assert.EndsWith("dydo is gone" + Environment.NewLine, answer.Stderr);
        if (hookEvent == null)
            return;
        using var json = JsonDocument.Parse(answer.Stdout);
        var output = json.RootElement.GetProperty("hookSpecificOutput");
        Assert.Equal(hookEvent, output.GetProperty("hookEventName").GetString());
        var refusal = hookEvent == "PreToolUse" ? output.GetProperty("permissionDecisionReason") : output.GetProperty("additionalContext");
        Assert.Equal(hookEvent == "PreToolUse" ? "deny" : null, output.TryGetProperty("permissionDecision", out var decision) ? decision.GetString() : null);
        Assert.StartsWith(told, refusal.GetString());
        Assert.Contains(user!, json.RootElement.GetProperty("systemMessage").GetString());
    }
}

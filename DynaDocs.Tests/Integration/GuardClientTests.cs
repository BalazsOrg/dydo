namespace DynaDocs.Tests.Integration;

using System.Diagnostics;
using System.Text.Json;
using DynaDocs.Commands;
using DynaDocs.Services.GuardClient;
using DynaDocs.Utils;

/// <summary>
/// The guard client's core (DR 075 §8, DYD-2424), driven in this process: a real <c>dydo guard daemon</c> on an endpoint
/// of the case's own, started by the client itself where none serves, and a fake fallback that records each call it
/// runs. Where a daemon must misbehave on cue, a <see cref="FakeGuardDaemon"/> stands on the real endpoint. That a warm
/// client answers every guard call as <c>dydo guard</c> does is proven by the guard suite run through it
/// (<see cref="GuardClientSeam"/>).
/// </summary>
[Collection("Integration")]
public sealed class GuardClientTests : GuardDaemonTestBase
{
    private static readonly GuardClientBudgets Patient = new(TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(60));
    private static readonly GuardAnswer FallbackAnswer = new(0, "", "the fallback ran\n");
    private static readonly string[] ReadNotes = ["--action", "read", "--path", "notes.txt"];

    private readonly List<GuardCall> _fellBackOn = [];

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
    [Trait("Job", "contract: DYD-2424 item 3, a daemon that says it retires is replaced on the next call, even when that call reaches it on its way out")]
    public async Task ARetiringDaemon_IsReplaced_EvenWhenTheNextCallReachesItOnItsWayOut()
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

        Assert.Equal(GuardFallbackCause.VersionRefused, result.FellBack?.Cause);
        Assert.Equal(2, Launched.Count);
        Assert.Equal([call], _fellBackOn);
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
        Assert.Equal(GuardFallbackCause.Unreachable, exits.FellBack?.Cause);
        Assert.Contains("code 2: dydo guard daemon: --idle-seconds must be a positive whole number.", exits.FellBack!.Detail);
        Assert.Equal(GuardFallbackCause.Unreachable, missing.FellBack?.Cause);
        Assert.StartsWith("it could not start the daemon: ", missing.FellBack!.Detail);
        Assert.Equal(2, _fellBackOn.Count);
    }

    [Fact]
    [Trait("Job", "contract: DR 075 §8 and DYD-2424 item 4, a daemon that starts but never takes the call falls back once the startup budget is spent")]
    public async Task ADaemonThatNeverTakesTheCall_FallsBackAtTheStartupBudget()
    {
        var elsewhere = NewEndpointDirectory();
        var budgets = new GuardClientBudgets(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(30));
        var watch = Stopwatch.StartNew();

        var result = await Client(NewEndpointDirectory(), budgets, () => LaunchDaemon(elsewhere)).AnswerAsync(Call(ReadNotes));

        Assert.Equal(GuardFallbackCause.StartTimeout, result.FellBack?.Cause);
        Assert.InRange(watch.Elapsed, budgets.Startup, budgets.Startup + TimeSpan.FromSeconds(20));
        Assert.Single(Launched);
    }

    [Fact]
    [Trait("Job", "contract: DR 075 §8 and DYD-2424 item 4, a daemon that takes the call and never replies falls back once the reply budget is spent")]
    public async Task ADaemonThatNeverReplies_FallsBackAtTheReplyBudget()
    {
        var directory = NewEndpointDirectory();
        await using var stuck = FakeGuardDaemon.Serve(new GuardDaemonEndpoint(directory), 1, async (_, stop) =>
        {
            await Task.Delay(Timeout.Infinite, stop);
            return null;
        });
        var budgets = new GuardClientBudgets(TimeSpan.FromSeconds(30), TimeSpan.FromMilliseconds(500));
        var watch = Stopwatch.StartNew();

        var result = await Client(directory, budgets).AnswerAsync(Call(ReadNotes));

        Assert.Equal(GuardFallbackCause.ReplyTimeout, result.FellBack?.Cause);
        Assert.InRange(watch.Elapsed, budgets.Reply, budgets.Reply + TimeSpan.FromSeconds(20));
        Assert.Equal(1, stuck.Calls);
        Assert.Empty(Launched);
    }

    [Fact]
    [Trait("Job", "contract: DR 075 §8 and DYD-2424 item 4, a call the daemon answers unserved falls back")]
    public async Task AnUnservedCall_FallsBack()
    {
        var directory = NewEndpointDirectory();
        Serve(directory);

        var result = await Client(directory).AnswerAsync(Call("daemon"));

        Assert.Equal(GuardFallbackCause.Unserved, result.FellBack?.Cause);
        Assert.Contains("does not start a daemon inside itself", result.FellBack!.Detail);
        Assert.Single(_fellBackOn);
    }

    [Fact]
    [Trait("Job", "contract: DYD-2424 item 4, a connection lost before the reply is tried once more, then falls back")]
    public async Task ALostConnection_IsTriedOnceMore_ThenFallsBack()
    {
        var directory = NewEndpointDirectory();
        await using var dropping = FakeGuardDaemon.Serve(new GuardDaemonEndpoint(directory), 2, (_, _) => Task.FromResult<GuardReply?>(null), TimeSpan.FromSeconds(60));

        var result = await Client(directory).AnswerAsync(Call(ReadNotes));

        Assert.Equal(GuardFallbackCause.Lost, result.FellBack?.Cause);
        Assert.Equal(2, dropping.Calls);
        Assert.Empty(Launched);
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
    [Trait("Job", "contract: DYD-2424's central risk, a fallback never weakens a refusal: when the guard cannot run at all the call is refused, on each lane")]
    [InlineData("PreToolUse", 0)]
    [InlineData("PostToolUse", 0)]
    [InlineData(null, 2)]
    public async Task AGuardThatCannotRun_RefusesTheCall(string? hookEvent, int exitCode)
    {
        var payload = hookEvent == null ? "" : JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["session_id"] = TestSessionId,
            ["hook_event_name"] = hookEvent,
            ["tool_name"] = "Bash",
            ["tool_input"] = new Dictionary<string, string> { ["command"] = "echo hi" },
        });
        var client = new GuardClient(new GuardDaemonEndpoint(NewEndpointDirectory()), () => throw new IOException("no dydo here"),
            _ => throw new IOException("dydo is gone"), Patient);

        var answer = (await client.AnswerAsync(GuardCall.FromThisProcess(DydoVersion.Current, ["--host", "claude"], payload))).Answer;

        Assert.True(answer.ExitCode == exitCode, $"exit {answer.ExitCode}, expected {exitCode}:\n{answer.Stderr}");
        Assert.StartsWith("BLOCKED: dydo guard could not check this call", answer.Stderr);
        Assert.EndsWith("dydo is gone" + Environment.NewLine, answer.Stderr);
        if (hookEvent == null)
            return;
        using var json = JsonDocument.Parse(answer.Stdout);
        var output = json.RootElement.GetProperty("hookSpecificOutput");
        Assert.Equal(hookEvent, output.GetProperty("hookEventName").GetString());
        var refusal = hookEvent == "PreToolUse" ? output.GetProperty("permissionDecisionReason") : output.GetProperty("additionalContext");
        Assert.Equal(hookEvent == "PreToolUse" ? "deny" : null, output.TryGetProperty("permissionDecision", out var decision) ? decision.GetString() : null);
        Assert.StartsWith("BLOCKED: dydo guard could not check this call", refusal.GetString());
        Assert.Contains("dydo guard could not run, so it refused the call: dydo is gone.", json.RootElement.GetProperty("systemMessage").GetString());
    }

    private static GuardCall Call(params string[] argv) => GuardCall.FromThisProcess(DydoVersion.Current, argv, "");

    private static void AssertAnswered(GuardClientResult result) =>
        Assert.True(result.FellBack == null, $"the client fell back: {result.FellBack}");

    private GuardClient Client(string directory, GuardClientBudgets? budgets = null, Func<GuardDaemonLaunch>? start = null) =>
        new(new GuardDaemonEndpoint(directory), start ?? (() => LaunchDaemon(directory)), FallBackAsync, budgets ?? Patient);

    private Task<GuardAnswer> FallBackAsync(GuardCall call)
    {
        lock (_fellBackOn)
            _fellBackOn.Add(call);
        return Task.FromResult(FallbackAnswer);
    }
}

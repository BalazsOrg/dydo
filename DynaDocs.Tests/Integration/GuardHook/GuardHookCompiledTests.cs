namespace DynaDocs.Tests.Integration.GuardHook;

using DynaDocs.Commands;
using DynaDocs.Services.Hooks;

/// <summary>
/// Hooks compiled into dydo (DR 075 §8, DYD-2396 item 5): one interface and one registry, dispatched
/// as a project's process hooks are. The guard here is given a test hook in place of dydo's registry,
/// in this process: a daemon runs only the hooks compiled into it (<see cref="GuardDaemonSeam"/>).
/// </summary>
[Collection("Integration")]
public sealed class GuardHookCompiledTests : GuardHookDispatchCaseBase
{
    public static TheoryData<string, string?> CompiledAnswers() => new()
    {
        { "silent", null },
        { "notice", "NOTICE: compiled in" },
        { "block", "BLOCKED: compiled in" },
        { "throws", "NOTICE: hook test/compiled is broken, so the guard skipped it: compiled hooks fail too" },
    };

    [Theory]
    [Trait("Job", "contract: DYD-2396 item 5, a compiled hook in the registry is dispatched as a process hook is: silent when it does not bite, its notice as context, its block as the deny decision, and its fault failing open with the notice")]
    [MemberData(nameof(CompiledAnswers))]
    public async Task ACompiledHook_IsDispatchedAsAProcessHookIs(string answer, string? shown)
    {
        await InitProjectAsync("none");
        var hook = new TestHook(answer);

        var result = await GuardWithAsync(hook, Hook("Bash", new { command = "echo hi" }), "--host", Claude);

        Assert.Single(hook.Payloads);
        if (answer == "block")
            Assert.Equal(shown, result.AssertPreToolUseDenied());
        else
            Assert.Equal(shown, Context(result, Pre));
    }

    [SkippableFact]
    [Trait("Job", "contract: DYD-2396 item 5, compiled hooks run before a project's own, and their answers merge with them")]
    public async Task CompiledHooks_RunBeforeTheProjectsOwn_AndTheirAnswersMerge()
    {
        await InitProjectAsync("none");
        DeclareHook("note", Answering("notice", "from the project"));

        var result = await GuardWithAsync(new TestHook("notice"), Hook("Bash", new { command = "echo hi" }, codex: true));

        Assert.Equal("NOTICE: compiled in\nNOTICE: from the project", Context(result, Pre));
    }

    [Fact]
    [Trait("Job", "trap: DYD-2396 item 1, a compiled hook never meets a call the safety layers refused")]
    public async Task ACompiledHook_NeverMeetsARefusedCall()
    {
        await InitProjectAsync("none");
        var hook = new TestHook("block");

        var reason = (await GuardWithAsync(hook, Hook("Read", new { file_path = ".env" }), "--host", Claude)).AssertPreToolUseDenied();

        Assert.StartsWith(OffLimitsRefusal, reason);
        Assert.Empty(hook.Payloads);
    }

    [Fact]
    [Trait("Job", "contract: DR 075 §7 and DYD-2410 blocker 4, a compiled hook past its budget fails open with the notice, and its work, which nothing can stop, counts as left running, so the daemon retires")]
    public async Task ACompiledHookPastItsBudget_FailsOpen_AndItsWorkCountsAsLeftRunning()
    {
        await InitProjectAsync("none");
        using var release = new ManualResetEventSlim();
        using var lastResort = new Timer(_ => release.Set(), null, TimeSpan.FromSeconds(5), Timeout.InfiniteTimeSpan);
        var hook = new TestHook("stalls", release, budgetSeconds: 0.2);

        var result = await GuardWithAsync(hook, Hook("Bash", new { command = "echo hi" }), "--host", Claude);
        var leftRunning = GuardCommand.LeftWorkRunning;
        release.Set();

        Assert.Equal("NOTICE: hook test/compiled is broken, so the guard skipped it: it ran past its 0.2 s budget, so the guard stopped waiting for it",
            Context(result, Pre));
        Assert.True(leftRunning, "the stalled hook's work did not count as left running");
        Assert.True(SpinWait.SpinUntil(() => !GuardCommand.LeftWorkRunning, TimeSpan.FromSeconds(10)), "the released hook's work still counts as running");
    }

    [SkippableFact]
    [Trait("Job", "trap: DYD-2410 blocker 1, compiled hooks still run when hooks/ cannot be listed, which is a broken hook of its own")]
    public async Task CompiledHooks_RunWhenHooksCannotBeListed()
    {
        await InitProjectAsync("none");
        var hooks = Directory.CreateDirectory(Path.Combine(TestDir, "hooks")).FullName;

        await WithFolderUnlistable(hooks, async () =>
        {
            var context = Context(await GuardWithAsync(new TestHook("notice"), Hook("Bash", new { command = "echo hi" }), "--host", Claude), Pre);

            Assert.StartsWith($"NOTICE: compiled in\nNOTICE: hook */* is broken, so the guard skipped it: {hooks} cannot be listed: ", context);
        });
    }

    private static async Task<CommandResult> GuardWithAsync(IHook hook, string payload, params string[] args)
    {
        var (exitCode, stdout, stderr) = await ConsoleCapture.AllAsyncWithStdin(
            new StringReader(payload), () => CliParsing.Parse(GuardCommand.Create([hook]), args).InvokeAsync());
        return new CommandResult(exitCode, stdout, stderr);
    }

    [Fact]
    [Trait("Job", "contract: DYD-2419, a compiled hook whose budget no wait can hold is broken before its work starts")]
    public async Task ACompiledHookWithAnUnusableBudget_IsBroken_AndNeverStarts()
    {
        await InitProjectAsync("none");
        var hook = new TestHook("block", budgetSeconds: 0);

        var result = await GuardWithAsync(hook, Hook("Bash", new { command = "echo hi" }), "--host", Claude);

        Assert.Equal("NOTICE: hook test/compiled is broken, so the guard skipped it: its budget, 0 s, is not a positive time a wait can hold",
            Context(result, Pre));
        Assert.Empty(hook.Payloads);
    }

    // A hook that answers, or stalls until released, under the budget it declares.
    private sealed class TestHook(string answer, ManualResetEventSlim? stall = null, double budgetSeconds = 2) : IHook
    {
        public string Name => "test/compiled";

        public HookDeclaration Declaration { get; } = HookDeclaration.Everything with { Budget = TimeSpan.FromSeconds(budgetSeconds) };

        public List<HookPayload> Payloads { get; } = [];

        public HookAnswer? Answer(HookPayload payload)
        {
            Payloads.Add(payload);
            stall?.Wait();
            return answer switch
            {
                "notice" => new HookAnswer(HookSeverity.Notice, "compiled in"),
                "block" => new HookAnswer(HookSeverity.Block, "compiled in"),
                "throws" => throw new InvalidOperationException("compiled hooks fail too"),
                _ => null,
            };
        }
    }
}

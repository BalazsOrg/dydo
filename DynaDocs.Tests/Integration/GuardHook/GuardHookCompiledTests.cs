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

    private static async Task<CommandResult> GuardWithAsync(IHook hook, string payload, params string[] args)
    {
        var (exitCode, stdout, stderr) = await ConsoleCapture.AllAsyncWithStdin(
            new StringReader(payload), () => CliParsing.Parse(GuardCommand.Create([hook]), args).InvokeAsync());
        return new CommandResult(exitCode, stdout, stderr);
    }

    private sealed class TestHook(string answer) : IHook
    {
        public string Name => "test/compiled";

        public HookDeclaration Declaration { get; } = HookDeclaration.Everything;

        public List<HookPayload> Payloads { get; } = [];

        public HookAnswer? Answer(HookPayload payload)
        {
            Payloads.Add(payload);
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

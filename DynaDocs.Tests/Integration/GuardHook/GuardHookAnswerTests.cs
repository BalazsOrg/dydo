namespace DynaDocs.Tests.Integration.GuardHook;

using DynaDocs.Commands;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class GuardHookAnswerTests : GuardHookCaseBase
{
    [Fact]
    [Feature("dydo.guard"), IntegrationTest(typeof(GuardCommand)), Contract("guard-system-hook.md a block is exit 0 with exactly one ASCII deny object carrying the stderr text; trap: a refusal at exit 2 reached Codex as exit 1 under PowerShell and the tool ran")]
    [Trait("Job", "contract: guard-system-hook.md a block is exit 0 with exactly one ASCII deny object carrying the stderr text; trap: LC-1021 a refusal at exit 2 reached Codex as exit 1 under PowerShell and the tool ran")]
    public async Task Refusal_IsExitZeroWithOneAsciiDenyObject_CarryingTheStderrText()
    {
        await InitProjectAsync("none");

        var result = await GuardWithStdinAsync(FileTool("Read", "config/café/secrets.json"));

        var reason = result.AssertPreToolUseDenied();
        Assert.All(result.Stdout, c => Assert.True(c < 128, $"non-ASCII U+{(int)c:X4} on stdout: {result.Stdout}"));
        Assert.Equal(result.Stderr.Trim(), reason);
        Assert.StartsWith(OffLimitsRefusal, reason);
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(GuardCommand)), Contract("guard-system-hook.md a hook_event_name other than PreToolUse and PostToolUse, and the CLI-argument mode, refuse with exit 2 and stderr only")]
    [Trait("Job", "contract: guard-system-hook.md a hook_event_name other than PreToolUse and PostToolUse, and the CLI-argument mode, refuse with exit 2 and stderr only")]
    [InlineData("UserPromptSubmit")]
    [InlineData("cli")]
    public async Task OutsidePreToolUse_ARefusalIsExitTwoOnStderrOnly(string mode)
    {
        await InitProjectAsync("none");

        var result = mode == "cli"
            ? await RunAsync(GuardCommand.Create(), "--action", "edit", "--path", ".env")
            : await GuardWithStdinAsync(Hook("Edit", new { file_path = ".env" }, hookEvent: mode));

        Assert.True(result.ExitCode == 2 && result.Stdout == "", $"exit {result.ExitCode}, stdout: {result.Stdout}");
        Assert.StartsWith(OffLimitsRefusal, result.Stderr);
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(GuardCommand)), Contract("guard-system-enforcement.md EnterPlanMode/ExitPlanMode are blocked")]
    [Trait("Job", "contract: guard-system-enforcement.md EnterPlanMode/ExitPlanMode are blocked")]
    [InlineData("EnterPlanMode")]
    [InlineData("ExitPlanMode")]
    public async Task PlanModeTools_AreRefused(string tool)
    {
        await InitProjectAsync("none");

        var reason = (await GuardWithStdinAsync(Hook(tool, new { }))).AssertPreToolUseDenied();

        Assert.Contains("plan mode", reason);
        Assert.Contains("wayfinder", reason);
        Assert.Contains("implement", reason);
    }

    [Fact]
    [Feature("dydo.guard"), IntegrationTest(typeof(GuardCommand)), Trap("the memory refusal sent agents to the old repository")]
    [Trait("Job", "trap: DYD-5228 the memory refusal sent agents to the old repository")]
    public async Task HostMemoryRefusal_LinksToThePublishedDecision()
    {
        await InitProjectAsync("none");
        var result = await GuardWithStdinAsync(FileTool("Edit", ".claude/agent-memory/reviewer/MEMORY.md"));
        Assert.Contains("https://github.com/BalazsOrg/dydo/blob/v", result.AssertPreToolUseDenied());
    }

    [Fact]
    [Feature("dydo.guard"), IntegrationTest(typeof(GuardCommand)), Trap("a possible comparison was reported as a definite write")]
    [Trait("Job", "trap: DYD-4851 a possible comparison was reported as a definite write")]
    public async Task AmbiguousGreaterThan_ExplainsThePossibleRedirect()
    {
        await InitProjectAsync("none");
        var reason = (await ShellAsync("Bash", "if [[ \"$a\" > \"$b\" ]]; then echo later; fi")).AssertPreToolUseDenied();
        Assert.Contains("possible redirection", reason);
    }

    [Fact]
    [Feature("dydo.guard"), IntegrationTest(typeof(GuardCommand)), Trap("a continued command must stay together")]
    [Trait("Job", "trap: DYD-4438 a continued command must stay together")]
    public async Task ContinuedWrite_ExplainsHowToKeepOneCommandTogether()
    {
        await InitProjectAsync("none");
        var reason = (await ShellAsync("Bash", "cp a.txt \\\n  b.txt")).AssertPreToolUseDenied();
        Assert.Contains("one command", reason);
        Assert.Contains("continuation", reason);
    }

    [Fact]
    [Feature("dydo.guard"), IntegrationTest(typeof(GuardCommand)), Trap("literal lines were blamed on variable expansion")]
    [Trait("Job", "trap: DYD-4438 literal lines were blamed on variable expansion")]
    public async Task MultilineWrite_ExplainsHowToSeparateCommands()
    {
        await InitProjectAsync("none");
        var reason = (await ShellAsync("Bash", "cp a.txt b.txt\ncp a.txt c.txt")).AssertPreToolUseDenied();
        Assert.Contains("&&", reason);
        Assert.DoesNotContain("variable expansion", reason);
    }

    [Fact]
    [Feature("dydo.guard"), IntegrationTest(typeof(GuardCommand)), Contract("guard-system-enforcement.md the Agent tool passes with a stderr reminder")]
    [Trait("Job", "contract: guard-system-enforcement.md the Agent tool passes with a stderr reminder")]
    public async Task AgentTool_PassesWithANotice()
    {
        await InitProjectAsync("none");

        var result = await GuardWithStdinAsync(Hook("Agent", new { prompt = "review the change", subagent_type = "reviewer" }));

        result.AssertPreToolUseAllowed();
        Assert.StartsWith("NOTICE: You invoked Claude Code's built-in Agent tool", result.Stderr);
    }
}

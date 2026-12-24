namespace DynaDocs.Tests.Integration.GuardRoutes;

using System.Text.RegularExpressions;
using DynaDocs.Commands;

/// <summary>
/// The worker lane (dydo/understand/guard-system-hook.md): a call carrying <c>agent_id</c> may run only
/// the dydo commands on the allowed list (with <c>test</c>'s gate and dashboard verbs, DYD-3245, and
/// <c>token-limit</c>, the size check pr-ready shares, DYD-342), every registered command sits on exactly one of the two
/// lists, and the lane holds under every shell tool. DYD-1734's <c>GuardHookCallerTests</c> keeps
/// <c>check</c>, <c>pr-ready</c>, <c>merge 42</c> and <c>--help</c> allowed, <c>init</c>, <c>index</c>
/// and <c>guard</c> refused, and the every-token rows; these rows do not repeat them.
/// </summary>
[Collection("Integration")]
public sealed class GuardRoutesWorkerLaneTests : GuardRoutesL6CaseBase
{
    private const string Refusal = "BLOCKED: Sub-agents may run only these dydo commands:";

    // The two lists, copied from the spec's text.
    private static readonly string[] SpecAllowed =
        ["check", "fix", "code-check", "gap-check", "test", "graph", "validate", "mode", "archive", "clean", "pr-ready", "token-limit", "merge", "survey", "statechart", "usage", "help", "version"];

    private static readonly string[] SpecTopLevel = ["init", "adopt", "index", "guard", "map", "completions", "_complete"];

    private const string Merge =
        "merge 12 --match-head-commit 0123456789abcdef0123456789abcdef01234567 --match-base-commit fedcba9876543210fedcba9876543210fedcba98";

    // ---- R41: who counts as a sub-agent ----

    [Theory]
    [Trait("Job", "contract: guard-system-hook.md a call carrying agent_id is a sub-agent (Claude's Agent tool, Codex's spawn_agent); a T3 delegate_task child sends none and is read as top-level (DYD-1072)")]
    [InlineData("claude-bash", "Claude Agent-tool sub-agent", "deny")]
    [InlineData("codex-shell", "Codex spawn_agent sub-agent", "deny")]
    [InlineData("claude-bash", "T3 delegate_task child", "allow")]
    [InlineData("codex-shell", "T3 delegate_task child", "allow")]
    [InlineData("claude-bash", "agent_type without agent_id", "allow")]
    public async Task CallerKind_OnlyAnAgentIdPutsTheCallInTheWorkerLane(string lane, string caller, string decision)
    {
        await InitProjectAsync();
        var result = caller switch
        {
            "T3 delegate_task child" => await Shell(lane, "dydo map"),
            "agent_type without agent_id" => await Shell(lane, "dydo map", agentType: "general-purpose"),
            _ => await Shell(lane, "dydo map", SubAgent),
        };

        Assert.Equal(decision, Decision(result));
        if (decision == "deny") Assert.StartsWith(Refusal, result.AssertPreToolUseDenied());
    }

    // ---- R42, R43: the two lists, and the registry ----

    public static TheoryData<string> AllowedCommands => new()
    {
        "dydo fix dydo/guides", "dydo code-check", "dydo gap-check", "dydo test gate", "dydo test dashboard", "dydo graph stats", "dydo validate", "dydo mode show",
        "dydo archive list", "dydo clean --all", "dydo token-limit --base origin/main", "dydo survey P-DYD-46", "dydo usage --json", "dydo statechart",
        "dydo statechart install-skill --root work", "dydo statechart resume --request request.json",
        "dydo help", "dydo version", "dydo -h", "dydo --version",
    };

    [Theory]
    [Trait("Job", "contract: guard-system-hook.md a sub-agent may run each command on the allowed list; statechart's install-skill and resume, and test's gate and dashboard, pass with it, the guard reading only the first word")]
    [MemberData(nameof(AllowedCommands))]
    public async Task AllowedCommand_PassesInTheWorkerLane(string command)
    {
        await InitProjectAsync();

        (await Shell("claude-bash", command, SubAgent)).AssertPreToolUseAllowed();
    }

    [Theory]
    [Trait("Job", "contract: guard-system-hook.md setup, generation and hook commands stay with the top-level session; the refusal prints both lists")]
    [InlineData("dydo adopt 3.7.0", "adopt")]
    [InlineData("dydo map --no-browser", "map")]
    [InlineData("dydo completions bash", "completions")]
    [InlineData("dydo _complete", "_complete")]
    public async Task TopLevelCommand_IsRefusedInTheWorkerLane_AndPassesAtTheTopLevel(string command, string word)
    {
        await InitProjectAsync();

        var reason = (await Shell("claude-bash", command, SubAgent)).AssertPreToolUseDenied();
        var topLevel = await Shell("claude-bash", command);

        var (allowed, topOnly) = ListsIn(reason);
        Assert.Contains($"Not allowed here: dydo {word}", reason);
        Assert.Equal(SpecAllowed.Order(), allowed.Order());
        Assert.Equal(SpecTopLevel.Order(), topOnly.Order());
        topLevel.AssertPreToolUseAllowed();
    }

    // The registry test the spec promises: a new command fails here until it is put on one list.
    // The lists are read from the refusal the guard prints, so a command on both, or on neither,
    // fails too.
    [Fact]
    [Trait("Job", "contract: guard-system-hook.md every command the CLI registers sits on exactly one of the two lists; a registry test fails on a command on neither")]
    public async Task EveryRegisteredCommand_SitsOnExactlyOneList()
    {
        await InitProjectAsync();
        var registered = DydoRootCommand.Create().Subcommands.Select(command => command.Name).ToList();

        var (allowed, topOnly) = ListsIn((await Shell("claude-bash", "dydo map", SubAgent)).AssertPreToolUseDenied());

        Assert.Equal(SpecAllowed.Concat(SpecTopLevel).Order(StringComparer.Ordinal), registered.Order(StringComparer.Ordinal));
        Assert.All(registered, name => Assert.True(allowed.Contains(name) ^ topOnly.Contains(name),
            $"dydo {name} is on {(allowed.Contains(name) ? "both lists" : "neither list")}"));
    }

    // ---- R44: the 3.3.0 pattern and every shell tool ----

    [Theory]
    [Trait("Job", "contract: guard-system-hook.md a command the 3.3.0 pattern does not match (dydo at the start or after ;, & or |) is allowed exactly as in 3.3.0")]
    [InlineData("claude-bash", "git diff --stat \\\n  dydo src")]
    [InlineData("claude-bash", "rg -n \"dydo init\" Commands")]
    [InlineData("claude-bash", "git commit -m \"fix (dydo init blocked)\"")]
    [InlineData("claude-powershell", "Get-ChildItem `\n  dydo -Recurse")]
    public async Task UnmatchedLine_PassesInTheWorkerLane(string lane, string command)
    {
        await InitProjectAsync();

        (await Shell(lane, command, SubAgent)).AssertPreToolUseAllowed();
    }

    public static TheoryData<string, string> LaneCommands => Cross(ShellLanes, "dydo map", "dydo validate", "dydo " + Merge);

    [Theory]
    [Trait("Job", "contract: guard-system-hook.md the worker lane holds under Claude's Bash and PowerShell tools and every Codex shell tool; guard-system-enforcement.md dydo merge in the worker lane passes the merge-route check (DYD-424)")]
    [MemberData(nameof(LaneCommands))]
    public async Task WorkerLane_HoldsUnderEveryShellTool(string lane, string command)
    {
        await InitProjectAsync();

        var result = await Shell(lane, command, SubAgent);

        if (command == "dydo map") Assert.StartsWith(Refusal, result.AssertPreToolUseDenied());
        else result.AssertPreToolUseAllowed();
    }

    // PowerShell joins a backtick-newline continuation and runs ./dydo.exe; the lane reads each as
    // that shell does, and a merge behind a check still passes (DYD-424's PowerShell row).
    [Theory]
    [Trait("Job", "contract: guard-system-hook.md every dydo token is checked after line continuations are joined, in PowerShell too, so ./dydo.exe merge after a check passes")]
    [InlineData("dydo `\ninit claude", "deny")]
    [InlineData("dydo `\r\ninit claude", "deny")]
    [InlineData("dydo check; ./dydo.exe init", "deny")]
    [InlineData("dydo check; ./dydo.exe " + Merge + " --dry-run", "allow")]
    public async Task PowerShellLine_IsReadAsPowerShellJoinsIt(string command, string decision)
    {
        await InitProjectAsync();

        Assert.Equal(decision, Decision(await Shell("claude-powershell", command, SubAgent)));
    }

    // "BLOCKED: Sub-agents may run only these dydo commands: a, b (plus -h/--help/--version)." and
    // "  These belong to the top-level session that spawned you: c, d."
    private static (string[] Allowed, string[] TopLevel) ListsIn(string reason)
    {
        var allowed = Regex.Match(reason, @"only these dydo commands: (?<list>[^(]+) \(plus");
        var topLevel = Regex.Match(reason, @"top-level session that spawned you: (?<list>[^.\r\n]+)\.");
        Assert.True(allowed.Success && topLevel.Success, reason);
        return (Split(allowed), Split(topLevel));

        static string[] Split(Match m) => m.Groups["list"].Value.Split(", ");
    }
}

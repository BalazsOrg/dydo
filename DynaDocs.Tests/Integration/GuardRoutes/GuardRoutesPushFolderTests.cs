namespace DynaDocs.Tests.Integration.GuardRoutes;

using System.Text.Json;
using DynaDocs.Services;
using DynaDocs.Tests.Integration.GuardHook;
using Dytest.TestTags;
using static DynaDocs.Tests.Integration.PushedRepository;

[Collection("Integration")]
public sealed partial class GuardRoutesPushFolderTests : GuardHookCaseBase
{
    private const string DefaultIsTheUsers = "the default branch is the user's";

    private const string ClaudeBash = "claude-bash";
    private const string Pwsh = "claude-powershell";
    private const string Codex = "codex-bash";

    private static readonly string[] HomeShells = OperatingSystem.IsWindows() ? [ClaudeBash, Codex] : [ClaudeBash, Codex, Pwsh];

    private string Clone => Path.Combine(HostScratch, "home", "clone");

    private async Task Repositories(string cloneBranch)
    {
        await InitProjectAsync("none");
        Create(TestDir, Path.Combine(HostScratch, "origin.git"));
        Create(Clone, Path.Combine(HostScratch, "clone-origin.git"));
        if (cloneBranch != "feature")
            Git(Clone, "checkout", "-q", "-b", cloneBranch);
    }

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("the guard looked for a folder literally called ~/clone or $HOME/clone, found no git state there and let a push to the default branch pass")]
    [Trait("Job", "trap: DYD-4265 the guard looked for a folder literally called ~/clone or $HOME/clone, found no git state there and let a push to the default branch pass")]
    [InlineData("git -C ~/clone push")]
    [InlineData("git -C ~/clone push origin HEAD")]
    [InlineData("git -C ~ -C clone push")]
    [InlineData("git -C $HOME/clone push")]
    [InlineData("git -C \"$HOME/clone\" push")]
    [InlineData("git -C ${HOME}/clone push")]
    [InlineData("git status; git -C \"${HOME}/clone\" push origin @")]
    public async Task APushFromAFolderUnderHome_IsJudgedThere(string line)
    {
        await Repositories("main");
        await AssertAnswers(line, refused: true, HomeShells);

        Git(Clone, "checkout", "-q", "feature");
        await AssertAnswers(line, refused: false, HomeShells);
    }

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("the guard did not expand the home in a folder bash builds from quoted pieces, or in a command string handed to another bash")]
    [Trait("Job", "trap: DYD-4265 the guard did not expand the home in a folder bash builds from quoted pieces, or in a command string handed to another bash")]
    [InlineData("git -C ~/\"clone\" push")]
    [InlineData("git -C \"$HOME\"/clone push")]
    [InlineData("git -C \"\\\\$HOME/../${HOME}/clone\" -C ~/clone push")]
    [InlineData("bash -c 'git -C ~/clone push'")]
    [InlineData("bash -c \"git -C '$HOME/clone' push\"")]
    [InlineData("git -C ~\\\n/clone push")]
    public async Task APushFromAFolderUnderHome_IsJudgedThere_HoweverBashQuotesIt(string line)
    {
        await Repositories("main");
        await AssertAnswers(line, refused: true, [ClaudeBash, Codex]);

        Git(Clone, "checkout", "-q", "feature");
        await AssertAnswers(line, refused: false, [ClaudeBash, Codex]);
    }

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a substitution anywhere in a command string switched the filling-in off, so the push in it was judged nowhere")]
    [Trait("Job", "trap: DYD-4313 a substitution anywhere in a command string switched the filling-in off, so the push in it was judged nowhere")]
    [InlineData("bash -c \"git -C '$HOME/clone' push `true`\"")]
    [InlineData("bash -c \"echo `true`; git -C '$HOME/clone' push\"")]
    [InlineData("bash -c \"git -C '$HOME/clone' push && echo pushed at $(date +%H)\"")]
    [InlineData("bash -c \"git -C '$HOME/clone' `true` push\"")]
    [InlineData("eval \"git -C '$HOME/clone' push; echo $((1+1))\"")]
    [InlineData("env -S \"git -C '$HOME/clone' push `true`\"")]
    public async Task APushInACommandStringWithASubstitution_IsJudgedInItsFolder(string line)
    {
        await Repositories("main");
        await AssertAnswers(line, refused: true, [ClaudeBash, Codex]);

        Git(Clone, "checkout", "-q", "feature");
        await AssertAnswers(line, refused: false, [ClaudeBash, Codex]);
    }

    [Fact]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("the same push was let through for a default branch only origin/HEAD names")]
    [Trait("Job", "trap: DYD-4265 the same push was let through for a default branch only origin/HEAD names")]
    public async Task ADefaultBranchOnlyOriginHeadNames_IsReadInTheFolderUnderHome()
    {
        await Repositories("feature");
        Git(Clone, "push", "-q", "origin", "feature:trunk");
        Git(Clone, "symbolic-ref", "refs/remotes/origin/HEAD", "refs/remotes/origin/trunk");

        await AssertAnswers("git -C ~/clone push origin trunk", refused: true, HomeShells);
        await AssertAnswers("git push origin trunk", refused: false, HomeShells);
    }

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("the guard looked for a folder literally called $PWD")]
    [Trait("Job", "trap: DYD-4265 the guard looked for a folder literally called $PWD")]
    [InlineData("git -C \"$PWD\" push")]
    [InlineData("git -C $PWD push origin HEAD")]
    [InlineData("git -C ${PWD} push")]
    [InlineData("git -C $PWD/../clone push")]
    [InlineData("git -C missing -C $PWD push")]
    public async Task APushFromTheCurrentFolder_IsJudgedInTheCallsDirectory(string line)
    {
        await Repositories("main");
        await AssertAnswers(line, refused: true, [ClaudeBash, Codex, Pwsh], cwd: Clone);

        Git(Clone, "checkout", "-q", "feature");
        await AssertAnswers(line, refused: false, [ClaudeBash, Codex, Pwsh], cwd: Clone);
    }

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a push behind env -C was judged in the call's folder, so it could update another checkout's default branch unrefused")]
    [Trait("Job", "trap: DYD-4338 a push behind env -C was judged in the call's folder, so it could update another checkout's default branch unrefused")]
    [InlineData("env -C '{clone}' git push")]
    [InlineData("env -C '{clone}' git push origin HEAD")]
    [InlineData("env --chdir='{clone}' git push")]
    [InlineData("env --chdir '{clone}' git push")]
    [InlineData("env -C '{clone}' -- git push")]
    [InlineData("env -i -u BAR -C '{clone}' BAZ=2 git push")]
    [InlineData("env -iC '{clone}' git push")]
    [InlineData("nohup env -C '{clone}/..' env FOO=1 env -C clone git push")]
    [InlineData("env -C '{clone}/..' git -C clone push")]
    public async Task APushBehindEnvsFolder_IsJudgedThere(string line)
    {
        await Repositories("main");
        var call = line.Replace("{clone}", Clone, StringComparison.Ordinal);
        await AssertAnswers(call, refused: true, [ClaudeBash, Codex, Pwsh]);

        Git(Clone, "checkout", "-q", "feature");
        await AssertAnswers(call, refused: false, [ClaudeBash, Codex, Pwsh]);
    }

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("env's folder named through the home, or handed on to a command string, was not the one the push was judged in")]
    [Trait("Job", "trap: DYD-4338 env's folder named through the home, or handed on to a command string, was not the one the push was judged in")]
    [InlineData("env -C ~/clone git push")]
    [InlineData("env -C$HOME/clone git push")]
    [InlineData("env --chdir=\"$HOME/clone\" git push")]
    [InlineData("FOO=1 env -C ~/clone git push")]
    [InlineData("env -C ~/clone bash -c 'git push'")]
    [InlineData("env -C ~ bash -c 'git -C \"$PWD/clone\" push'")]
    [InlineData("env -C ~/clone -S 'git push'")]
    [InlineData("env -S \"-C $HOME/clone git push\"")]
    public async Task APushBehindEnvsFolderUnderHome_IsJudgedThere(string line)
    {
        await Repositories("main");
        await AssertAnswers(line, refused: true, [ClaudeBash, Codex]);

        Git(Clone, "checkout", "-q", "feature");
        await AssertAnswers(line, refused: false, [ClaudeBash, Codex]);
    }

    [Fact]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md from a folder on the default branch only git -C names another folder for a push; behind env -C the old refusal stays")]
    [Trait("Job", "contract: guard-system-enforcement.md from a folder on the default branch only git -C names another folder for a push; behind env -C the old refusal stays")]
    public async Task FromAFolderOnMain_GitsOwnOptionNamesTheOther()
    {
        await Repositories("main");

        await AssertAnswers($"git -C '{TestDir}' push", refused: false, [ClaudeBash, Codex, Pwsh], cwd: Clone);
        await AssertAnswers($"env -C '{TestDir}' git push", refused: true, [ClaudeBash, Codex, Pwsh], cwd: Clone);
        await AssertAnswers("env FOO=1 git push", refused: true, [ClaudeBash, Codex, Pwsh], cwd: Clone);
    }

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md a folder env names through another variable, a quoted ~ or a substitution resolves nothing and never blocks on its own")]
    [Trait("Job", "contract: guard-system-enforcement.md a folder env names through another variable, a quoted ~ or a substitution resolves nothing and never blocks on its own")]
    [InlineData("env -C $CLONES/clone git push")]
    [InlineData("env -C '~/clone' git push")]
    [InlineData("env --chdir=~/clone git push")]
    [InlineData("env -C '{clone}'/`echo sub` git push")]
    [InlineData("env -C \"{clone}/$(echo sub)\" git push")]
    public async Task AFolderEnvDoesNotNamePlainly_NeverBlocksOnItsOwn(string line)
    {
        await Repositories("main");

        await AssertAnswers(line.Replace("{clone}", Clone.Replace('\\', '/'), StringComparison.Ordinal), refused: false, [ClaudeBash, Codex]);
    }

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md a raw merge is refused wherever env runs it, and a named default destination blocks everywhere")]
    [Trait("Job", "contract: guard-system-enforcement.md a raw merge is refused wherever env runs it, and a named default destination blocks everywhere")]
    [InlineData("env -C ~/clone gh pr merge 5")]
    [InlineData("env -iC ~/clone gh pr merge 5")]
    [InlineData("env --chdir ~/clone gh api -X PUT repos/o/r/pulls/5/merge")]
    [InlineData("env -C $CLONES/clone gh pr merge 5")]
    [InlineData("env -C $CLONES/clone git push origin main")]
    public async Task ARouteThatNeedsNoFolder_IsRefusedBehindEnvToo(string line)
    {
        await Repositories("feature");

        foreach (var command in new object[] { line, new[] { "bash", "-lc", line } })
        {
            var result = await GuardWithStdinAsync(Payload(command is string ? ClaudeBash : Codex, command, TestDir));
            Assert.Contains("dydo merge", result.AssertPreToolUseDenied());
        }
    }

    [Fact]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a Codex argv array that starts env was judged in the call's folder")]
    [Trait("Job", "trap: DYD-4338 a Codex argv array that starts env was judged in the call's folder")]
    public async Task AnArgvArrayBehindEnvsFolder_IsJudgedThere()
    {
        await Repositories("main");

        var refused = await GuardWithStdinAsync(Payload(Codex, new[] { "env", "-C", Clone, "git", "push" }, TestDir));
        Assert.Contains(DefaultIsTheUsers, refused.AssertPreToolUseDenied());

        Git(Clone, "checkout", "-q", "feature");
        var passed = await GuardWithStdinAsync(Payload(Codex, new[] { "env", "-C", Clone, "git", "push" }, TestDir));
        Assert.True(passed.IsPreToolUseAllowed, passed.Stderr);
    }

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md only an unquoted ~ and a $HOME or $PWD the shell expands are expanded; a folder named through anything else resolves nothing and never blocks on its own (coordinator's ruling, 24 December 2026)")]
    [Trait("Job", "contract: guard-system-enforcement.md only an unquoted ~ and a $HOME or $PWD the shell expands are expanded; a folder named through anything else resolves nothing and never blocks on its own (coordinator's ruling, 24 December 2026)")]
    [InlineData("git -C \"~/clone\" push")]
    [InlineData("git -C '~/clone' push")]
    [InlineData("git -C '$HOME/clone' push")]
    [InlineData("git -C ./~/clone push")]
    [InlineData("git -C $CLONES/clone push")]
    public async Task AFolderTheShellDoesNotTakeFromHome_NeverBlocksOnItsOwn(string line)
    {
        await Repositories("main");

        await AssertAnswers(line, refused: false, HomeShells);
    }

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md an escaped ~ or $ is a plain character to bash, and a substitution is not run")]
    [Trait("Job", "contract: guard-system-enforcement.md an escaped ~ or $ is a plain character to bash, and a substitution is not run")]
    [InlineData("git -C \\~/clone push")]
    [InlineData("git -C ~\\/clone push")]
    [InlineData("git -C \\$HOME/clone push")]
    [InlineData("git -C \"\\$HOME/clone\" push")]
    [InlineData("git -C \"$(dirname ~/clone/x)\" push")]
    [InlineData("git -C ~/clone/`echo sub` push")]
    [InlineData("git -C \"$HOME/clone/`echo sub`\" push origin HEAD")]
    [InlineData("bash -c \"git -C '$HOME/clone/`echo sub`' push\"")]
    [InlineData("bash -c \"git -C '$HOME/clone/$(echo sub)' push; echo $(true)\"")]
    [InlineData("bash -c \"git -C '$HOME/clone' push origin `echo feature`\"")]
    public async Task AnEscapeOrASubstitution_NeverBlocksOnItsOwn(string line)
    {
        await Repositories("main");

        await AssertAnswers(line, refused: false, [ClaudeBash, Codex]);
    }

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md a folder named through ~user or any other variable resolves nothing and never blocks on its own (coordinator's ruling, 24 December 2026)")]
    [Trait("Job", "contract: guard-system-enforcement.md a folder named through ~user or any other variable resolves nothing and never blocks on its own (coordinator's ruling, 24 December 2026)")]
    [InlineData("git -C ~nobody/clone push", "homenobody")]
    [InlineData("git -C $HOMER/clone push", "homeR")]
    public async Task ANameThatOnlyStartsLikeHome_IsAnotherFolder(string line, string misread)
    {
        await Repositories("feature");
        var other = Path.Combine(HostScratch, misread, "clone");
        Create(other, Path.Combine(HostScratch, "other-origin.git"));
        Git(other, "checkout", "-q", "-b", "main");

        await AssertAnswers(line, refused: false, HomeShells);
    }

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md the variables are read as the shell reads them: PowerShell ignores their case, and to bash $pwd is another variable")]
    [Trait("Job", "contract: guard-system-enforcement.md the variables are read as the shell reads them: PowerShell ignores their case, and to bash $pwd is another variable")]
    [InlineData("git -C $pwd push")]
    [InlineData("git -C \"${Pwd}\" push")]
    public async Task AVariableInAnotherCase_IsTheSameOneOnlyInPowerShell(string line)
    {
        await Repositories("main");

        await AssertAnswers(line, refused: true, [Pwsh], cwd: Clone);
        await AssertAnswers(line, refused: false, [ClaudeBash, Codex], cwd: Clone);
    }

    [Fact]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md a Codex bare argv array has no shell to expand ~")]
    [Trait("Job", "contract: guard-system-enforcement.md a Codex bare argv array has no shell to expand ~")]
    public async Task AnArgvArray_IsNotExpanded()
    {
        await Repositories("main");

        var result = await GuardWithStdinAsync(Payload(Codex, new[] { "git", "-C", "~/clone", "push" }, TestDir));

        Assert.True(result.IsPreToolUseAllowed, result.Stderr);
    }

    private async Task AssertAnswers(string line, bool refused, IEnumerable<string> shells, string? cwd = null)
    {
        foreach (var shell in shells)
        {
            object command = shell == Codex ? new[] { "bash", "-lc", line } : line;
            var args = shell == Codex ? Array.Empty<string>() : ["--host", ClaudeGuardWiring.Host];
            var result = await GuardWithStdinAsync(Payload(shell, command, cwd ?? TestDir), args);
            var due = refused ? "a refusal" : "a pass";
            Assert.True(result.IsPreToolUseAllowed != refused, $"{shell}: expected {due} for: {line}\n{result.Stderr}");
            if (refused)
                Assert.Contains(DefaultIsTheUsers, result.AssertPreToolUseDenied());
        }
    }

    private static string Payload(string shell, object command, string cwd)
    {
        var payload = new Dictionary<string, object?>
        {
            ["session_id"] = TestSessionId,
            ["hook_event_name"] = "PreToolUse",
            ["tool_name"] = shell == Pwsh ? "PowerShell" : "Bash",
            ["tool_input"] = new Dictionary<string, object?> { ["command"] = command },
            ["cwd"] = cwd,
        };
        if (shell == Codex)
            payload["turn_id"] = "turn-1";
        return JsonSerializer.Serialize(payload);
    }
}

namespace DynaDocs.Tests.Integration.GuardRoutes;

using System.Text.Json;
using DynaDocs.Services;
using DynaDocs.Tests.Integration.GuardHook;
using static DynaDocs.Tests.Integration.PushedRepository;

/// <summary>
/// The folder a push names through the home or the current folder (dydo/understand/guard-system-enforcement.md,
/// Merge-route blocks; DYD-4265). The project is on its pushed branch <c>feature</c>; <c>clone</c>, a repository of
/// its own in the case's scratch home, is on <c>main</c> or on <c>feature</c>. Every origin is a bare folder in the
/// scratch, and the guard is only asked, so nothing is pushed anywhere else.
/// </summary>
[Collection("Integration")]
public sealed class GuardRoutesPushFolderTests : GuardHookCaseBase
{
    private const string DefaultIsTheUsers = "the default branch is the user's";

    // Claude's two tools as its installed hook calls the guard, and Codex's bash envelope.
    private const string ClaudeBash = "claude-bash";
    private const string Pwsh = "claude-powershell";
    private const string Codex = "codex-bash";

    // On Windows PowerShell takes its home from the user's profile, which a case cannot move.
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

    // The quoting only bash has, and a command string whose folder one of the two shells expands.
    [Theory]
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

    // Only the outer shell can fill these in, and it also runs the substitution.
    [Theory]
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

    // The shell leaves these as written, or gives them a value the guard does not know. Clone is on main
    // throughout, so a guard that expanded too much would refuse.
    [Theory]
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

    // Another user's home, and a variable whose name only starts with HOME. A repository on main stands where a
    // guard that stopped reading at ~ or $HOME would look.
    [Theory]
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
    [Trait("Job", "contract: guard-system-enforcement.md the variables are read as the shell reads them: PowerShell ignores their case, and to bash $pwd is another variable")]
    [InlineData("git -C $pwd push")]
    [InlineData("git -C \"${Pwd}\" push")]
    public async Task AVariableInAnotherCase_IsTheSameOneOnlyInPowerShell(string line)
    {
        await Repositories("main");

        await AssertAnswers(line, refused: true, [Pwsh], cwd: Clone);
        await AssertAnswers(line, refused: false, [ClaudeBash, Codex], cwd: Clone);
    }

    // No shell reads an argv array, so git is handed the characters themselves.
    [Fact]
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

namespace DynaDocs.Tests.Integration.GuardRoutes;

using DynaDocs.Tests.Integration.GuardHook;
using Dytest.TestTags;
using static DynaDocs.Tests.Integration.PushedRepository;

[Collection("Integration")]
public sealed class GuardRoutesPrOtherRepositoryTests : GuardHookCaseBase
{
    private const string Foreign = "BLOCKED: This PR names another repository";
    private const string Advice = "a checkout whose origin is other/x, as in env -C /full/path/to/checkout gh ";

    private string Other => Path.Combine(TestDir, "other");

    private async Task Repositories()
    {
        await InitProjectAsync("none");
        File.AppendAllText(Path.Combine(TestDir, ".gitignore"), "\n/origin.git/\n/wt/\n/other/\n/other-origin.git/\n");
        Create(TestDir, Path.Combine(TestDir, "origin.git"));
        Git(TestDir, "remote", "set-url", "origin", "https://github.com/acme/lc.git");
        Create(Other, Path.Combine(TestDir, "other-origin.git"));
        Git(Other, "remote", "set-url", "origin", "git@github.com:Other/X.git");
    }

    private Task<CommandResult> Call(string command, bool codex = false) =>
        GuardWithStdinAsync(Hook("Bash", new { command }, cwd: TestDir, codex: codex));

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a PR in another repository was refused whatever checkout the call ran in, so an agent that had prepared its branch could not open it")]
    [Trait("Job", "trap: DYD-1089 a PR in another repository was refused whatever checkout the call ran in, so an agent that had prepared its branch could not open it")]
    [InlineData("env -C '{other}' gh pr ready 12 --repo other/x", false)]
    [InlineData("env -C '{other}' gh pr ready 12 --repo other/x", true)]
    [InlineData("env --chdir='{other}' gh pr ready feature -R other/x", false)]
    [InlineData("env --chdir '{other}' gh pr new --repo other/x --head feature --fill", false)]
    public async Task AReadyCheckoutOfTheNamedRepository_IsJudgedInsteadOfTheSessions(string command, bool codex)
    {
        await Repositories();
        File.WriteAllText(Path.Combine(TestDir, "wip.txt"), "w\n");
        var call = command.Replace("{other}", Other, StringComparison.Ordinal);

        var ready = await Call(call, codex);
        Assert.True(ready.IsPreToolUseAllowed, $"{call}\n{ready.Stderr}");

        File.WriteAllText(Path.Combine(Other, "wip.txt"), "w\n");
        var dirty = await Call(call, codex);
        Assert.True(Decision(dirty) == "deny", $"{call}\n{dirty.Stderr}");
        Assert.Contains("untracked files: wip.txt", dirty.Stderr);
        Assert.Contains($"Checked: {Other}", dirty.Stderr);
        Assert.DoesNotContain($"  Checked: {TestDir}", dirty.Stderr.Split('\r', '\n'));
    }

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md only env -C with a full path right before gh, to a checkout whose origin is the named repository, stands in for the session's; any other call on another repository is refused")]
    [Trait("Job", "contract: guard-system-enforcement.md only env -C with a full path right before gh, to a checkout whose origin is the named repository, stands in for the session's; any other call on another repository is refused")]
    [InlineData("gh pr ready 12 --repo other/x", null)]
    [InlineData("env -C '{other}' gh pr ready 12 --repo other/y", "is a checkout of github.com/other/x.")]
    [InlineData("env -C other gh pr ready 12 --repo other/x", "is not a full path")]
    [InlineData("env -C '{other}/missing' gh pr ready 12 --repo other/x", "is not a folder the guard can find.")]
    [InlineData("env -C '{other}/.git' gh pr ready 12 --repo other/x", "is not a git work tree.")]
    [InlineData("env -C '{other}' env -C '{project}' gh pr ready 12 --repo other/x", null)]
    [InlineData("env -C '{other}' GIT_DIR='{project}/.git' gh pr ready 12 --repo other/x", null)]
    [InlineData("env -C '{other}' gh pr ready 12 --repo other/x; gh pr ready 12 --repo other/x", null)]
    public async Task ACallWhoseCheckoutIsNotCertain_IsRefused(string command, string? why)
    {
        await Repositories();
        var call = command.Replace("{other}", Other, StringComparison.Ordinal).Replace("{project}", TestDir, StringComparison.Ordinal);

        var refused = await Call(call);

        Assert.True(Decision(refused) == "deny", $"{call}\n{refused.Stderr}");
        Assert.Contains(Foreign, refused.Stderr);
        Assert.Contains(why ?? Advice, refused.Stderr);
    }

    [Fact]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("the named folder's tree was read before its origin, so a folder of another repository whose tree made that check fault was allowed")]
    [Trait("Job", "trap: DYD-4096 the named folder's tree was read before its origin, so a folder of another repository whose tree made that check fault was allowed")]
    public async Task AFolderOfAnotherRepository_IsRefused_WhateverStateItsTreeIsIn()
    {
        await Repositories();
        Git(Other, "update-ref", "-d", "refs/heads/feature");

        var refused = await Call($"env -C '{Other}' gh pr ready 12 --repo other/y");

        Assert.True(Decision(refused) == "deny", $"{Other} is a checkout of other/x, but the call on other/y was allowed\n{refused.Stderr}");
        Assert.Contains("is a checkout of github.com/other/x.", refused.Stderr);
    }

    [Fact]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a clone of the named repository that git could not open was said to have no origin")]
    [Trait("Job", "trap: DYD-4103 a clone of the named repository that git could not open was said to have no origin")]
    public async Task ACloneGitCannotOpen_IsNotSaidToHaveNoOrigin()
    {
        await Repositories();
        Git(Other, "config", "core.repositoryformatversion", "99");

        var refused = await Call($"env -C '{Other}' gh pr ready 12 --repo other/x");

        Assert.True(Decision(refused) == "deny", refused.Stderr);
        Assert.Contains($"{Other} is a folder where git reads no origin that names a repository.", refused.Stderr);
    }

    [Fact]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("when the two readings of a line spelt an env -C folder apart, a call naming no branch was dropped, so a line the guard refused passed")]
    [Trait("Job", "trap: DYD-4073 when the two readings of a line spelt an env -C folder apart, a call naming no branch was dropped, so a line the guard refused passed")]
    public async Task ACallNamingNoBranch_IsStillJudged_WhenTheReadingsSpellAFolderApart()
    {
        await Repositories();
        var wt = Path.Combine(TestDir, "wt");
        Git(TestDir, "worktree", "add", "-q", "-b", "topic", wt);
        Git(wt, "push", "-q", "-u", Path.Combine(TestDir, "origin.git"), "topic");
        Git(wt, "update-ref", "refs/remotes/origin/topic", "HEAD");
        Git(wt, "branch", "-q", "--set-upstream-to", "origin/topic");
        File.WriteAllText(Path.Combine(TestDir, "wip.txt"), "w\n");

        var refused = await Call("env -C /tmp/x\\y gh pr ready topic; gh pr ready 12; echo $env:X");

        Assert.True(Decision(refused) == "deny", $"gh pr ready 12 should be refused for the session's untracked file, but the line was allowed\n{refused.Stderr}");
        Assert.Contains("untracked files: wip.txt", refused.Stderr);
        Assert.Contains($"  Checked: {wt} (clean, HEAD matches its upstream)", refused.Stderr);
    }

    [Fact]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("the refusal's advice, to run the call from the other checkout, could not be followed from a session bound to this one")]
    [Trait("Job", "trap: DYD-1089 the refusal's advice, to run the call from the other checkout, could not be followed from a session bound to this one")]
    public async Task TheRefusalsAdvice_Passes()
    {
        await Repositories();
        const string call = "gh pr ready 12 --repo other/x";

        var refused = await Call(call);
        Assert.True(Decision(refused) == "deny", refused.Stderr);
        Assert.Contains(Advice, refused.Stderr);

        var followed = await Call($"env -C '{Other}' {call}");
        Assert.True(followed.IsPreToolUseAllowed, followed.Stderr);
    }
}

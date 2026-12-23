namespace DynaDocs.Tests.Integration.GuardRoutes;

using DynaDocs.Tests.Integration.GuardHook;
using static DynaDocs.Tests.Integration.PushedRepository;

/// <summary>
/// The PR-ready check when the PR's branch sits in a checkout other than the call's
/// (dydo/understand/guard-system-enforcement.md, Also Enforced, the PR-ready check): <c>wt</c> is a
/// linked worktree holding the pushed branch <c>topic</c>, and the call runs in the project.
/// </summary>
[Collection("Integration")]
public sealed class GuardRoutesPrOtherCheckoutTests : GuardHookCaseBase
{
    private const string Create = "gh pr create --head topic --body '## Independent review'";

    private string Wt => Path.Combine(TestDir, "wt");

    private async Task Checkouts()
    {
        await InitProjectAsync("none");
        File.AppendAllText(Path.Combine(TestDir, ".gitignore"), "\n/origin.git/\n/wt/\n");
        PushedRepository.Create(TestDir, Path.Combine(TestDir, "origin.git"));
        Directory.CreateDirectory(Path.Combine(TestDir, "src"));
        Git(TestDir, "worktree", "add", "-q", "-b", "topic", Wt);
        Git(Wt, "push", "-q", "-u", "origin", "topic");
    }

    private static void CommitFile(string tree, string name)
    {
        File.WriteAllText(Path.Combine(tree, name), "x\n");
        Commit(tree, name);
    }

    /// <summary>The branch moves on at the remote, and the checkout holding it stays one commit back.</summary>
    private static void FallBehind(string tree, string branch)
    {
        CommitFile(tree, "later.txt");
        Git(tree, "push", "-q", "origin", branch);
        Git(tree, "reset", "-q", "--hard", "HEAD~1");
    }

    private Task<CommandResult> Call(string command, string? cwd = null) =>
        GuardWithStdinAsync(Hook("Bash", new { command }, cwd: cwd ?? TestDir));

    // The call's own checkout is on a branch it never pushed, as an agent's T3 worktree is.
    [Fact]
    [Trait("Job", "trap: DYD-2274 the refusal of gh pr ready NUMBER did not say that naming the branch checks the worktree holding it, so agents in another checkout stopped there")]
    public async Task ReadyByNumberFromAnotherCheckout_IsToldTheFormThatPasses()
    {
        await Checkouts();
        Git(TestDir, "checkout", "-q", "-b", "local-only");

        var byNumber = await Call("gh pr ready 12");

        Assert.True(Decision(byNumber) == "deny", byNumber.Stderr);
        Assert.Contains("gh pr ready BRANCH", byNumber.Stderr);

        var byBranch = await Call("gh pr ready topic");
        Assert.True(byBranch.IsPreToolUseAllowed, byBranch.Stderr);
    }

    [Theory]
    [Trait("Job", "trap: DYD-2504 an earlier agent's clean worktree, only behind the pushed branch, blocked the PR")]
    [InlineData(Create)]
    [InlineData("gh pr ready topic")]
    public async Task AnotherCleanWorktreeOnlyBehind_IsNotedAndAllowed(string command)
    {
        await Checkouts();
        FallBehind(Wt, "topic");

        var result = await Call(command);

        Assert.True(result.IsPreToolUseAllowed, result.Stderr);
        Assert.Contains($"NOTICE: {Wt} holds branch topic", result.Stderr);
        Assert.Contains("1 behind", result.Stderr);
    }

    // What the check protects: work in a checkout that the PR would not show.
    [Theory]
    [Trait("Job", "contract: guard-system-enforcement.md another worktree holding the branch still refuses the call when it is dirty, ahead, diverged or without an upstream")]
    [InlineData("behind and untracked", "untracked files: wip.txt")]
    [InlineData("behind and unstaged", "unstaged changes: readme.md")]
    [InlineData("ahead", "1 ahead, 0 behind")]
    [InlineData("diverged", "1 ahead, 1 behind")]
    [InlineData("no upstream", "no upstream")]
    public async Task AnotherWorktreeHoldingUnshownWork_IsRefused(string state, string named)
    {
        await Checkouts();
        if (state is not ("ahead" or "no upstream")) FallBehind(Wt, "topic");
        switch (state)
        {
            case "behind and untracked": File.WriteAllText(Path.Combine(Wt, "wip.txt"), "w\n"); break;
            case "behind and unstaged": File.AppendAllText(Path.Combine(Wt, "readme.md"), "more\n"); break;
            case "no upstream": Git(Wt, "branch", "--unset-upstream"); break;
            default: CommitFile(Wt, "unpushed.txt"); break;
        }

        var result = await Call("gh pr ready topic");

        Assert.True(Decision(result) == "deny", $"{state}: expected a refusal\n{result.Stderr}");
        Assert.Contains(named, result.Stderr);
        Assert.Contains($"Checked: {Wt}", result.Stderr);
    }

    // Behind something, but not behind the branch the PR shows, so topic holds a commit the PR lacks.
    [Theory]
    [Trait("Job", "trap: DYD-3718 a holder behind an upstream other than origin's branch of the same name was let through with a commit the PR lacks")]
    [InlineData("local-tip")]
    [InlineData("origin/other")]
    public async Task AnotherWorktreeBehindSomeOtherUpstream_IsRefused(string upstream)
    {
        await Checkouts();
        CommitFile(Wt, "not-pushed.txt");
        CommitFile(Wt, "next.txt");
        Git(Wt, "branch", "local-tip");
        Git(Wt, "push", "-q", "origin", "local-tip:other");
        Git(Wt, "reset", "-q", "--hard", "HEAD~1");
        Git(Wt, "branch", $"--set-upstream-to={upstream}");

        var result = await Call("gh pr ready topic");

        Assert.True(Decision(result) == "deny", $"{upstream}: expected a refusal\n{result.Stderr}");
        Assert.Contains($"Checked: {Wt}", result.Stderr);
    }

    // The holder's origin/topic says nothing of what another owner's topic shows.
    [Fact]
    [Trait("Job", "contract: guard-system-enforcement.md a worktree only behind origin's branch is let through for that branch, not for another owner's branch of the same name")]
    public async Task AnotherWorktreeBehind_StillRefusesAHeadNamingAnOwner()
    {
        await Checkouts();
        FallBehind(Wt, "topic");

        var result = await Call(Create.Replace("--head topic", "--head other:topic", StringComparison.Ordinal));

        Assert.True(Decision(result) == "deny", result.Stderr);
        Assert.Contains("0 ahead, 1 behind", result.Stderr);
    }

    // Without its .git file, git run in wt walks up and answers for the project around it.
    [Theory]
    [Trait("Job", "trap: DYD-3718 a listed worktree git cannot open, inside another checkout, was judged by that checkout's state")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ABrokenWorktreeInsideACheckout_IsNotJudgedByThatCheckout(bool aroundIsBehind)
    {
        await Checkouts();
        if (aroundIsBehind) FallBehind(TestDir, "feature");
        File.Delete(Path.Combine(Wt, ".git"));

        var result = await Call("gh pr ready topic");

        Assert.True(Decision(result) == "deny", result.Stderr);
        Assert.Contains($"{Wt} holds branch topic but is not an available work tree", result.Stderr);
    }

    // The agent's own tree lacks commits the PR shows, so what it tested is not what it opens.
    [Theory]
    [Trait("Job", "contract: guard-system-enforcement.md the call's own checkout is refused when it is behind, named by branch or not, from its root or a folder in it")]
    [InlineData("gh pr ready 12", "")]
    [InlineData("gh pr ready feature", "")]
    [InlineData("gh pr ready feature", "src")]
    public async Task TheCallsOwnCheckoutBehind_IsRefused(string command, string folder)
    {
        await Checkouts();
        FallBehind(TestDir, "feature");
        Directory.CreateDirectory(Path.Combine(TestDir, "src"));

        var result = await Call(command, Path.Combine(TestDir, folder));

        Assert.True(Decision(result) == "deny", $"{command} in '{folder}': expected a refusal\n{result.Stderr}");
        Assert.Contains("0 ahead, 1 behind", result.Stderr);
    }
}

namespace DynaDocs.Tests.Integration.GuardRoutes;

using System.Text.RegularExpressions;
using DynaDocs.Tests.Integration.GuardHook;
using static DynaDocs.Tests.Integration.PushedRepository;

/// <summary>
/// What the PR-ready check's refusal tells an agent whose PR branch sits in a checkout other than the
/// call's (dydo/understand/guard-system-enforcement.md, Also Enforced, the PR-ready check): <c>wt</c>
/// is a linked worktree holding the pushed branch <c>topic</c>, and the call runs in the project. Each
/// case follows the refusal's own words to an allowed call.
/// </summary>
[Collection("Integration")]
public sealed partial class GuardRoutesPrOtherCheckoutTests : GuardHookCaseBase
{
    private string Wt => Path.Combine(TestDir, "wt");

    private async Task Checkouts()
    {
        await InitProjectAsync("none");
        File.AppendAllText(Path.Combine(TestDir, ".gitignore"), "\n/origin.git/\n/wt/\n");
        Create(TestDir, Path.Combine(TestDir, "origin.git"));
        Git(TestDir, "worktree", "add", "-q", "-b", "topic", Wt);
        Git(Wt, "push", "-q", "-u", "origin", "topic");
    }

    private static void CommitFile(string tree, string name)
    {
        File.WriteAllText(Path.Combine(tree, name), "x\n");
        Commit(tree, name);
    }

    /// <summary>The branch moves on at the remote, and the worktree holding it stays one commit back.</summary>
    private void FallBehind()
    {
        CommitFile(Wt, "later.txt");
        Git(Wt, "push", "-q", "origin", "topic");
        Git(Wt, "reset", "-q", "--hard", "HEAD~1");
    }

    private Task<CommandResult> Call(string command) => GuardWithStdinAsync(Hook("Bash", new { command }, cwd: TestDir));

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

    [Fact]
    [Trait("Job", "trap: DYD-2504 the refusal over an earlier agent's worktree left behind the pushed branch gave no command that clears it, so each one waited for the coordinator")]
    public async Task AWorktreeLeftBehind_IsRefusedWithTheCommandThatClearsIt()
    {
        await Checkouts();
        FallBehind();

        var refused = await Call("gh pr ready topic");

        Assert.True(Decision(refused) == "deny", refused.Stderr);
        var command = FastForward().Match(refused.Stderr);
        Assert.True(command.Success, $"the refusal should give the fast-forward command\n{refused.Stderr}");
        Git(TestDir, "-C", command.Groups["tree"].Value, "merge", "--ff-only", "@{upstream}");

        var retried = await Call("gh pr ready topic");
        Assert.True(retried.IsPreToolUseAllowed, retried.Stderr);
    }

    [Fact]
    [Trait("Job", "contract: guard-system-enforcement.md the fast-forward command is offered only to a checkout strictly behind; one with commits of its own gets none")]
    public async Task ADivergedWorktree_IsOfferedNoFastForward()
    {
        await Checkouts();
        FallBehind();
        CommitFile(Wt, "unpushed.txt");

        var refused = await Call("gh pr ready topic");

        Assert.True(Decision(refused) == "deny", refused.Stderr);
        Assert.Contains("1 ahead, 1 behind", refused.Stderr);
        Assert.DoesNotContain("--ff-only", refused.Stderr);
    }

    [GeneratedRegex(@"git -C ""(?<tree>[^""]+)"" merge --ff-only ""@\{upstream\}""")]
    private static partial Regex FastForward();
}

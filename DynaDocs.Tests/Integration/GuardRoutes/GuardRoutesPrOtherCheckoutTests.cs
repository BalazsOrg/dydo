namespace DynaDocs.Tests.Integration.GuardRoutes;

using System.Text.RegularExpressions;
using DynaDocs.Services;
using DynaDocs.Tests.Integration.GuardHook;
using Dytest.TestTags;
using static DynaDocs.Tests.Integration.PushedRepository;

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

    private void FallBehind()
    {
        CommitFile(Wt, "later.txt");
        Git(Wt, "push", "-q", "origin", "topic");
        Git(Wt, "reset", "-q", "--hard", "HEAD~1");
    }

    private Task<CommandResult> Call(string command) => GuardWithStdinAsync(Hook("Bash", new { command }, cwd: TestDir));

    [Fact]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("the refusal of gh pr ready NUMBER did not say that naming the branch checks the worktree holding it, so agents in another checkout stopped there")]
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
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("the refusal over an earlier agent's worktree left behind the pushed branch gave no command that clears it, so each one waited for the coordinator")]
    [Trait("Job", "trap: DYD-2504 the refusal over an earlier agent's worktree left behind the pushed branch gave no command that clears it, so each one waited for the coordinator")]
    public async Task AWorktreeLeftBehind_IsRefusedWithTheCommandThatClearsIt()
    {
        await Checkouts();
        FallBehind();

        var refused = await Call("gh pr ready topic");

        Assert.True(Decision(refused) == "deny", refused.Stderr);
        Assert.Contains($"Checked: {Wt}", refused.Stderr);
        Git(Wt, "config", "merge.defaultToUpstream", "false");
        var merged = RunOffered(refused.Stderr);
        Assert.True(merged.Ok, merged.Error);

        var retried = await Call("gh pr ready topic");
        Assert.True(retried.IsPreToolUseAllowed, retried.Stderr);
    }

    [Fact]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("the offered fast-forward silently replaced an ignored local file with the incoming one")]
    [Trait("Job", "trap: DYD-3736 the offered fast-forward silently replaced an ignored local file with the incoming one")]
    public async Task TheOfferedFastForward_KeepsAnIgnoredFileInTheWay()
    {
        await Checkouts();
        FallBehind();
        File.AppendAllText(Path.Combine(TestDir, ".git", "info", "exclude"), "\nlater.txt\n");
        var ignored = Path.Combine(Wt, "later.txt");
        File.WriteAllText(ignored, "local\n");
        Assert.Empty(Git(Wt, "status", "--porcelain").Text);
        var head = Git(Wt, "rev-parse", "HEAD").Text;

        var refused = await Call("gh pr ready topic");
        var merged = RunOffered(refused.Stderr);

        Assert.False(merged.Ok, "the fast-forward should stop at the ignored file");
        Assert.Equal("local\n", File.ReadAllText(ignored));
        Assert.Equal(head, Git(Wt, "rev-parse", "HEAD").Text);
    }

    [Fact]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md the fast-forward command is offered only to a checkout strictly behind; one with commits of its own gets none")]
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

    private GitResult RunOffered(string refusal)
    {
        var offered = FastForward().Match(refusal);
        Assert.True(offered.Success, $"the refusal should end a line with the fast-forward command\n{refusal}");
        return GitRunner.Run(Wt, offered.Groups["args"].Value.Replace("\"", "", StringComparison.Ordinal).Split(' '));
    }

    [GeneratedRegex(@"git (?<args>merge --ff-only[^\r\n]*)\r?$", RegexOptions.Multiline)]
    private static partial Regex FastForward();
}

namespace DynaDocs.Tests.Merge;

using DynaDocs.Commands;
using DynaDocs.Services.Merge;
using DynaDocs.Tests.Integration;
using Dytest.TestTags;
using static MergeScenario;

/// <summary>
/// What <c>dydo merge</c> asks git, on real commits: the head combines cleanly with the pinned target (4.0.0 spec
/// R23), and what lands is the tree <c>git merge-tree --write-tree</c> gives for the two, never one shaped by hand
/// (R19, DR 065 §11). A refusal writes nothing, in a dry run and a real one.
/// </summary>
[Collection("Integration")]
public sealed class CombinedMergeTests : IDisposable
{
    private readonly RealMerge _m = new();

    public void Dispose() => _m.Dispose();

    private string AssertRefusedBothWays(string refusal)
    {
        var dry = _m.Merge(dryRun: true);
        var real = _m.Merge();

        Assert.Equal((1, 1), (dry.Exit, real.Exit));
        Assert.StartsWith(refusal, dry.Stderr, StringComparison.Ordinal);
        Assert.Equal(dry.Stderr, real.Stderr);
        Assert.Empty(dry.Stdout + real.Stdout);
        Assert.Empty(_m.GitHub.Writes);
        return real.Stderr;
    }

    private static string Short(string sha) => sha[..12];

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a head that combines cleanly with the pinned target merges, dry run and real")]
    [Trait("Job", "contract: 4.0.0 spec R23 (a head that combines cleanly with the pinned target merges, dry run and real)")]
    public void ACleanCombination_Merges()
    {
        _m.Diverge();

        var dry = _m.Merge(dryRun: true);
        Assert.True(dry.Exit == 0, dry.Stderr);
        Assert.Empty(_m.GitHub.Writes);

        var (exit, stdout, stderr) = _m.Merge();
        Assert.True(exit == 0, stderr);
        Assert.StartsWith("merged PR #7", stdout);
        Assert.Equal(Merges, Assert.Single(_m.GitHub.Writes).Path);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a head that conflicts with the pinned target is refused before anything is written, naming the files and the fix")]
    [Trait("Job", "contract: 4.0.0 spec R23 (a head that conflicts with the pinned target is refused before anything is written, naming the files and the fix)")]
    public void AConflictWithTheTarget_IsRefusedBeforeAnyWrite()
    {
        _m.CommitOn(Target, "target edit", ("shared.txt", "one\nTARGET\nthree\n"));
        _m.CommitOn("ticket", "ticket edit", ("shared.txt", "one\nTICKET\nthree\n"));

        var stderr = AssertRefusedBothWays($"refused: {Short(_m.Head)} conflicts with {Target} in shared.txt");

        Assert.Contains($"merge {Target} into the ticket branch, resolve it there", stderr);
        Assert.Contains("new Review", stderr);
    }

    // PR #531 started its ticket branch at the feature tip and merged older ticket work into it; PR #529 started at another
    // ticket's commit that had landed since. Both resolved by hand, on the ticket branch, under a PASS on the head.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a conflict resolved on the ticket branch merges under a PASS on the head, whichever side it started from"), Trap("a conflict resolved from the other side was refused for good")]
    [Trait("Job", "contract: 4.0.0 spec R19 (a conflict resolved on the ticket branch merges under a PASS on the head, whichever side it started from); trap: PRs 529 and 531 refused")]
    [InlineData("the target merged into the ticket")]
    [InlineData("the ticket merged into a new branch from the target's tip")]
    [InlineData("the ticket merged into a new branch from landed ticket work")]
    public void AMergeResolvedByHandOnTheTicketBranch_Merges(string merge)
    {
        _m.CommitOn(Target, "target edit", ("shared.txt", "one\nTARGET\nthree\n"));
        _m.CommitOn("ticket", "ticket edit", ("shared.txt", "one\nTICKET\nthree\n"));
        if (merge == "the target merged into the ticket")
        {
            _m.ResolveInto("ticket", Target, "one\nBOTH\nthree\n");
        }
        else
        {
            var start = merge.EndsWith("landed ticket work", StringComparison.Ordinal) ? LandedTicketWork() : Target;
            _m.Run("switch", "-c", "fresh", start);
            _m.Run("branch", "-f", "ticket", _m.ResolveInto("fresh", "ticket", "one\nBOTH\nthree\n"));
            _m.CommitOn("ticket", "later work", ("later.txt", "later\n"));
        }

        var (exit, _, stderr) = _m.Merge();

        Assert.True(exit == 0, stderr);
    }

    private string LandedTicketWork()
    {
        _m.Run("switch", "-c", "landed", _m.Tip + "^");
        var landed = _m.Commit("another ticket", ("shared.txt", "one\nTARGET\nthree\n"), ("landed.txt", "landed\n"));
        _m.MergeInto(Target, "landed");
        return landed;
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a landed merge whose tree is not the automatic merge is reported as landed, exit 2, on both write paths")]
    [Trait("Job", "contract: 4.0.0 spec R19 (a landed merge whose tree is not the automatic merge is reported as landed, exit 2, on both write paths)")]
    [InlineData(false)]
    [InlineData(true)]
    public void ALandedTreeThatIsNotTheAutomaticMerge_ExitsTwo(bool synced)
    {
        _m.Diverge();
        if (synced)
            _m.MergeInto("ticket", Target);
        _m.LandedTree = Tree;

        var (exit, stdout, stderr) = _m.Merge();

        Assert.Equal(2, exit);
        Assert.StartsWith($"error: PR #7 merged into {Target} as 333333333333, but its tree is {Tree}, not {_m.AutomaticTree()}, ", stderr, StringComparison.Ordinal);
        Assert.Contains("the merge landed and its actual tree needs merge review", stderr);
        Assert.Empty(stdout);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a shallow checkout cannot show what the merge gives, and is refused")]
    [Trait("Job", "contract: 4.0.0 spec R23 (a shallow checkout cannot show what the merge gives, and is refused)")]
    public void AShallowCheckout_IsRefused()
    {
        _m.Diverge();
        File.WriteAllText(Path.Combine(_m.Scenario.Root, ".git", "shallow"), _m.Base + "\n");

        AssertRefusedBothWays($"refused: {_m.Scenario.Root} is a shallow checkout");
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("commits git cannot fetch are a tool error; nothing merges")]
    [Trait("Job", "contract: 4.0.0 spec R23 (commits git cannot fetch are a tool error; nothing merges)")]
    public void ACommitThatCannotBeFetched_IsAToolError()
    {
        // The fake SHAs name no commit, and the checkout's proxy is a closed port, so the fetch fails offline.
        using var scenario = new MergeScenario();
        PushedRepository.Git(scenario.Root, "config", "http.proxy", "http://127.0.0.1:9");

        var (exit, stdout, stderr) = scenario.Merge(realGit: true);

        Assert.Equal(2, exit);
        Assert.StartsWith("error: could not fetch 111111111111 and 0123456789ab from origin", stderr, StringComparison.Ordinal);
        Assert.Contains("this run merged nothing", stderr);
        Assert.Empty(stdout);
        Assert.Empty(scenario.GitHub.Writes);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a commit the checkout lacks is fetched by its SHA, and no branch or tag of the checkout moves")]
    [Trait("Job", "contract: 4.0.0 spec R23 (a commit the checkout lacks is fetched by its SHA, and no branch or tag of the checkout moves)")]
    public void ACommitTheCheckoutLacks_IsFetchedFromOrigin()
    {
        using var merge = new RealMerge("git@github.com:acme/widgets.git");
        merge.Diverge();
        var origin = Path.Combine(merge.Scenario.Scratch("origin"), "origin.git");
        merge.Run("clone", "--bare", "--quiet", merge.Scenario.Root, origin);
        var script = Path.Combine(merge.Scenario.Scratch("ssh"), "ssh.sh");
        File.WriteAllText(script, $"exec git upload-pack '{origin.Replace('\\', '/')}'\n");
        merge.Run("config", "core.sshCommand", $"sh '{script.Replace('\\', '/')}'");
        var head = PushedRepository.Git(origin, "-c", "user.name=Test", "-c", "user.email=test@example.com", "commit-tree", "-p", merge.Head, "-m", "only on origin", merge.Head + "^{tree}").Text.Trim();
        PushedRepository.Git(origin, "update-ref", "refs/heads/ticket", head);
        var refs = merge.Run("for-each-ref");

        var (exit, _, stderr) = merge.Merge(dryRun: true, head: head);

        Assert.True(exit == 0, stderr);
        Assert.Equal(head, merge.Run("rev-parse", "--verify", head + "^{commit}"));
        Assert.Equal(refs, merge.Run("for-each-ref"));
    }
}

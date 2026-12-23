namespace DynaDocs.Tests.Merge;

using DynaDocs.Tests.Integration;
using static MergeScenario;

/// <summary>
/// What <c>dydo merge</c> asks git before it lands a PR, on real commits: the head combines cleanly with the
/// pinned target (4.0.0 spec R23), and no merge into the target inside the PR was shaped by hand (R19, DR 065
/// §11): its tree is the one <c>git merge-tree --write-tree</c> gives for its parents. A refusal writes
/// nothing, in a dry run and a real one.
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
    [Trait("Job", "contract: 4.0.0 spec R23 (a head that conflicts with the pinned target is refused before anything is written, naming the files and the fix)")]
    public void AConflictWithTheTarget_IsRefusedBeforeAnyWrite()
    {
        _m.CommitOn(Target, "target edit", ("shared.txt", "one\nTARGET\nthree\n"));
        _m.CommitOn("ticket", "ticket edit", ("shared.txt", "one\nTICKET\nthree\n"));

        var stderr = AssertRefusedBothWays($"refused: {Short(_m.Head)} conflicts with {Target} in shared.txt");

        Assert.Contains($"merge {Target} into the ticket branch, resolve it there", stderr);
        Assert.Contains("new Review", stderr);
    }

    [Theory]
    [Trait("Job", "contract: 4.0.0 spec R19 (a merge into the target whose tree is not git's automatic merge of its parents is refused, naming the fix)")]
    [InlineData("on the tip")]
    [InlineData("on an older target commit")]
    [InlineData("under a later commit")]
    public void AHandShapedMergeIntoTheTarget_IsRefused(string where)
    {
        _m.Diverge();
        _m.Run("switch", "-c", "by-hand", Target);
        var merge = _m.MergeInto("by-hand", "ticket", hand: "one\ntwo\nby hand\n");
        _m.Run("branch", "-f", "ticket", merge);
        if (where == "under a later commit")
            _m.CommitOn("ticket", "later work", ("later.txt", "later\n"));
        if (where == "on an older target commit")
            _m.CommitOn(Target, "more target work", ("more.txt", "more\n"));

        var stderr = AssertRefusedBothWays($"refused: {Short(merge)} is a hand-shaped merge into {Target}: ");

        Assert.Contains("re-sync onto the ticket", stderr);
        Assert.Contains("new Review", stderr);
    }

    // The rejected merge stays in the branch's history, so syncing on top of it can never clear the refusal.
    [Theory]
    [Trait("Job", "contract: 4.0.0 spec R19 (following the refusal's advice lands the PR); trap: DYD-3720 B2")]
    [InlineData(false)]
    [InlineData(true)]
    public void TheAdviceForAHandShapedMerge_ClearsIt(bool withLaterWork)
    {
        _m.Diverge();
        var ticket = _m.Head;
        _m.Run("switch", "-c", "by-hand", Target);
        _m.Run("branch", "-f", "ticket", _m.MergeInto("by-hand", "ticket", hand: "one\ntwo\nby hand\n"));
        var later = withLaterWork ? _m.CommitOn("ticket", "later work", ("later.txt", "later\n")) : null;

        var refused = _m.Merge(dryRun: true);
        Assert.Equal(1, refused.Exit);
        Assert.Contains($"start the ticket branch again at {Short(ticket)}, merge {Target} into it, resolve it there", refused.Stderr);
        Assert.Contains("carry over any later work", refused.Stderr);

        _m.Run("switch", "ticket");
        _m.Run("reset", "--hard", ticket);
        _m.MergeInto("ticket", Target, hand: "one\ntwo\nresolved\n");
        if (later != null)
            _m.Run("cherry-pick", later);

        var (exit, _, stderr) = _m.Merge();
        Assert.True(exit == 0, stderr);
    }

    [Fact]
    [Trait("Job", "contract: 4.0.0 spec R19 (a merge into the target of more than two parents has no automatic merge to compare with, and is refused)")]
    public void AnOctopusMergeIntoTheTarget_IsRefused()
    {
        _m.Diverge();
        _m.Run("switch", "-c", "other", _m.Base);
        _m.Commit("other work", ("other.txt", "other\n"));
        _m.Run("switch", "-c", "octopus", Target);
        _m.Run("merge", "-m", "octopus", "ticket", "other");
        var merge = _m.Run("rev-parse", "HEAD");
        _m.Run("branch", "-f", "ticket", merge);

        AssertRefusedBothWays($"refused: {Short(merge)} is a hand-shaped merge into {Target}: ");
    }

    [Theory]
    [Trait("Job", "contract: 4.0.0 spec R19 (an automatic merge into the target, and a reviewed conflict resolution on the ticket branch, both merge)")]
    [InlineData("automatic, into the target")]
    [InlineData("resolved by hand, on the ticket branch")]
    public void AMergeThatIsNotHandShapedIntoTheTarget_Merges(string merge)
    {
        _m.Diverge();
        if (merge == "automatic, into the target")
        {
            _m.Run("switch", "-c", "automatic", Target);
            _m.Run("branch", "-f", "ticket", _m.MergeInto("automatic", "ticket"));
        }
        else
        {
            _m.MergeInto("ticket", Target, hand: "one\ntwo\nresolved\n");
        }

        var (exit, _, stderr) = _m.Merge();

        Assert.True(exit == 0, stderr);
        Assert.Contains(_m.GitHub.Writes, write => write.Path == "graphql");
    }

    // A local refs/replace entry can show git another commit under the same name; GitHub never sees it.
    [Fact]
    [Trait("Job", "contract: 4.0.0 spec R19 (the commits are read as they are, not through a local replace ref)")]
    public void AReplaceRef_DoesNotHideAHandShapedMerge()
    {
        _m.Diverge();
        _m.Run("switch", "-c", "automatic", Target);
        var automatic = _m.MergeInto("automatic", "ticket");
        _m.Run("switch", "-c", "by-hand", Target);
        var merge = _m.MergeInto("by-hand", "ticket", hand: "by hand\n");
        _m.Run("branch", "-f", "ticket", merge);
        _m.Run("replace", merge, automatic);

        AssertRefusedBothWays($"refused: {Short(merge)} is a hand-shaped merge into {Target}: ");
    }

    [Theory]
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
    [Trait("Job", "contract: 4.0.0 spec R23 (a shallow checkout cannot show what the merge gives, and is refused)")]
    public void AShallowCheckout_IsRefused()
    {
        _m.Diverge();
        File.WriteAllText(Path.Combine(_m.Scenario.Root, ".git", "shallow"), _m.Base + "\n");

        AssertRefusedBothWays($"refused: {_m.Scenario.Root} is a shallow checkout");
    }

    [Fact]
    [Trait("Job", "contract: 4.0.0 spec R23 (commits git cannot fetch are a tool error; nothing merges)")]
    public void ACommitThatCannotBeFetched_IsAToolError()
    {
        // The fake SHAs name no commit, and the checkout's proxy is a closed port, so the fetch fails offline.
        using var scenario = new MergeScenario();
        PushedRepository.Git(scenario.Root, "config", "http.proxy", "http://127.0.0.1:9");

        var (exit, stdout, stderr) = scenario.Merge(realGit: true);

        Assert.Equal(2, exit);
        Assert.StartsWith("error: could not fetch 111111111111 and 0123456789ab from origin", stderr, StringComparison.Ordinal);
        Assert.Contains("nothing merged", stderr);
        Assert.Empty(stdout);
        Assert.Empty(scenario.GitHub.Writes);
    }

    [Fact]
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

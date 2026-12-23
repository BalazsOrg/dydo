namespace DynaDocs.Tests.Merge;

using static MergeScenario;

/// <summary>
/// Landing a branch again after its merge was reverted (4.0.0 spec R22, DR 065 §14). git counts the reverted commits as
/// merged, so a clean merge of the repair alone leaves the original change out and says nothing.
/// <c>dydo merge</c> refuses it until the branch itself reverts the revert, under a fresh Review.
/// </summary>
[Collection("Integration")]
public sealed class ReLandTests : IDisposable
{
    private readonly RealMerge _m = new();
    private readonly string _landed;

    public ReLandTests()
    {
        _m.Diverge();
        _m.Run("switch", Target);
        _m.Run("merge", "--no-ff", "-m", "Merge pull request #6 from acme/tauntphoenix/dyd-1-frame", "ticket");
        _landed = _m.Run("rev-parse", "HEAD");
    }

    public void Dispose() => _m.Dispose();

    private string RevertOnTheTarget(string commit)
    {
        _m.Run("switch", Target);
        _m.Run("revert", "--no-edit", "-m", "1", commit);
        return _m.Run("rev-parse", "HEAD");
    }

    private void AssertRefused(string revert)
    {
        var dry = _m.Merge(dryRun: true);
        var real = _m.Merge();

        Assert.Equal((1, 1), (dry.Exit, real.Exit));
        Assert.StartsWith($"refused: {Target} reverted {_landed[..12]}, this branch's earlier merge, in {revert[..12]}, ", real.Stderr, StringComparison.Ordinal);
        Assert.Equal(dry.Stderr, real.Stderr);
        Assert.Contains($"git revert {revert[..12]}", real.Stderr);
        Assert.Contains("new Review", real.Stderr);
        Assert.Empty(_m.GitHub.Writes);
    }

    [Theory]
    [Trait("Job", "contract: 4.0.0 spec R22 (a repair landed again without its reverted change is refused); trap: DYD-903 clean merge that loses the original change")]
    [InlineData("the repair alone")]
    [InlineData("the branch had synced its own landing")]
    [InlineData("a clean sync of the revert under the earlier PASS")]
    [InlineData("a clean sync of the revert under a new PASS")]
    public void ARepairWithoutTheRevertedChange_IsRefused(string history)
    {
        if (history == "the branch had synced its own landing")
        {
            _m.Run("switch", "ticket");
            _m.Run("merge", "--ff-only", Target);
        }
        _m.Reviewed = _m.CommitOn("ticket", "repair", ("repair.txt", "repair\n"));
        var revert = RevertOnTheTarget(_landed);
        if (history.StartsWith("a clean sync", StringComparison.Ordinal))
            _m.MergeInto("ticket", Target);
        if (history.EndsWith("a new PASS", StringComparison.Ordinal))
            _m.Reviewed = _m.Head;

        AssertRefused(revert);
    }

    [Fact]
    [Trait("Job", "contract: 4.0.0 spec R22 (the branch that reverts the revert, reviewed, lands the change and its repair)")]
    public void ABranchThatRevertsTheRevert_Merges()
    {
        var revert = RevertOnTheTarget(_landed);
        _m.MergeInto("ticket", Target);
        _m.Run("revert", "--no-edit", revert);
        _m.CommitOn("ticket", "repair", ("repair.txt", "repair\n"));

        var (exit, _, stderr) = _m.Merge();

        Assert.True(exit == 0, stderr);
        Assert.Contains("ticket.txt", _m.Run("ls-tree", "--name-only", _m.AutomaticTree()));
    }

    [Fact]
    [Trait("Job", "contract: 4.0.0 spec R22 (a revert the target itself reverted no longer refuses)")]
    public void ARevertTheTargetReverted_DoesNotRefuse()
    {
        var revert = RevertOnTheTarget(_landed);
        _m.Run("revert", "--no-edit", revert);
        _m.CommitOn("ticket", "repair", ("repair.txt", "repair\n"));

        var (exit, _, stderr) = _m.Merge();

        Assert.True(exit == 0, stderr);
    }

    // The branch that restored the change by hand says so in a message, as git revert would.
    [Fact]
    [Trait("Job", "contract: 4.0.0 spec R22 (a change restored by hand counts when a commit of the branch says it reverts the revert)")]
    public void AChangeRestoredByHand_Merges()
    {
        var revert = RevertOnTheTarget(_landed);
        _m.MergeInto("ticket", Target);
        _m.Commit($"restore the ticket\n\nThis reverts commit {revert}.", ("ticket.txt", "restored and repaired\n"));

        var (exit, _, stderr) = _m.Merge();

        Assert.True(exit == 0, stderr);
    }

    [Fact]
    [Trait("Job", "contract: 4.0.0 spec R22 (a landing reverted, restored and reverted again is reverted)")]
    public void ALandingRevertedAgain_IsRefused()
    {
        var first = RevertOnTheTarget(_landed);
        _m.Run("revert", "--no-edit", first);
        var restored = _m.Tip;
        _m.Run("revert", "--no-edit", restored);
        _m.CommitOn("ticket", "repair", ("repair.txt", "repair\n"));

        AssertRefused(first);
    }

    // Built on the ticket's commits, but another ticket's work: restoring the reverted change is not its call.
    [Theory]
    [Trait("Job", "contract: 4.0.0 spec R22 (work stacked on a reverted ticket is not told to restore it); trap: DYD-3737 2")]
    [InlineData("tauntphoenix/dyd-2-stacked")]
    [InlineData("dyd-1-frame")]
    public void WorkStackedOnTheRevertedTicket_Merges(string branch)
    {
        RevertOnTheTarget(_landed);
        _m.CommitOn("ticket", "stacked work", ("stacked.txt", "stacked\n"));
        _m.HeadRef = branch;

        var (exit, _, stderr) = _m.Merge();

        Assert.True(exit == 0, stderr);
    }

    // Another ticket cut from a target that held the landing: merging it rightly keeps the change reverted.
    [Fact]
    [Trait("Job", "contract: 4.0.0 spec R22 (another ticket's branch is not refused for a revert that is not its own)")]
    public void AnotherTicketCutBeforeTheRevert_Merges()
    {
        _m.Run("branch", "-f", "ticket", Target);
        _m.CommitOn("ticket", "another ticket", ("another.txt", "another\n"));
        RevertOnTheTarget(_landed);
        _m.HeadRef = "tauntphoenix/dyd-2-other";

        var (exit, _, stderr) = _m.Merge();

        Assert.True(exit == 0, stderr);
    }

    [Fact]
    [Trait("Job", "contract: 4.0.0 spec R22 (a message that names an unknown commit as reverted refuses nothing)")]
    public void ARevertOfAnUnknownCommit_DoesNotRefuse()
    {
        _m.CommitOn(Target, "Revert \"elsewhere\"\n\nThis reverts commit " + MergeSha + ".", ("elsewhere.txt", "x\n"));
        _m.CommitOn("ticket", "repair", ("repair.txt", "repair\n"));

        var (exit, _, stderr) = _m.Merge();

        Assert.True(exit == 0, stderr);
    }
}

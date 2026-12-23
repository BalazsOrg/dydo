namespace DynaDocs.Tests.Merge;

using static MergeScenario;

/// <summary>
/// Landing a branch again after the target took its earlier merge out (4.0.0 spec R22, DR 065 §14), on real commits. git
/// counts the earlier commits as merged, so a clean merge of the repair alone leaves the original change out and says
/// nothing. <c>dydo merge</c> compares contents, not messages: a file whose landed change neither the target nor this
/// merge holds refuses, until the branch restores it under a Review.
/// </summary>
[Collection("Integration")]
public sealed class ReLandTests : IDisposable
{
    private readonly RealMerge _m = new();
    private readonly string _landed;

    public ReLandTests()
    {
        _m.CommitOn(Target, "target work", ("target.txt", "target\n"));
        _m.CommitOn("ticket", "ticket work", ("ticket.txt", "ticket\n"), ("shared.txt", "one\nTICKET\nthree\n"));
        _landed = Land();
    }

    public void Dispose() => _m.Dispose();

    /// <summary>Lands the ticket branch as it is, the way <c>dydo merge</c> words it.</summary>
    private string Land()
    {
        _m.Run("switch", Target);
        _m.Run("merge", "--no-ff", "-m", $"Merge pull request #6 from acme/{_m.HeadRef}", "ticket");
        return _m.Tip;
    }

    private string RevertOnTheTarget(string commit)
    {
        _m.Run("switch", Target);
        _m.Run(["revert", "--no-edit", .. commit == _landed ? ["-m", "1"] : Array.Empty<string>(), commit]);
        return _m.Tip;
    }

    private string Repair() => _m.CommitOn("ticket", "repair", ("repair.txt", "repair\n"));

    private void AssertRefused(params string[] lost)
    {
        var dry = _m.Merge(dryRun: true);
        var real = _m.Merge();

        Assert.True((dry.Exit, real.Exit) == (1, 1), $"dry {dry}, real {real}, landed files {_m.Run("ls-tree", "--name-only", _m.AutomaticTree())}");
        Assert.StartsWith($"refused: {Target} no longer holds what this branch landed in {_landed[..12]}, and this merge would not bring it back: {string.Join(", ", lost)}; ",
            real.Stderr, StringComparison.Ordinal);
        Assert.Equal(dry.Stderr, real.Stderr);
        Assert.Contains("new Review", real.Stderr);
        Assert.Empty(_m.GitHub.Writes);
    }

    private void AssertMerges()
    {
        var (exit, _, stderr) = _m.Merge();
        Assert.True(exit == 0, stderr);
    }

    [Theory]
    [Trait("Job", "contract: 4.0.0 spec R22 (a repair landed again without its reverted change is refused, however the revert came in); trap: DYD-903 clean merge that loses the original change, DYD-3737 1, DYD-3750 1 and 2")]
    [InlineData("the repair alone")]
    [InlineData("the branch had synced its own landing")]
    [InlineData("a clean sync of the revert under the earlier PASS")]
    [InlineData("a clean sync of the revert under a new PASS")]
    [InlineData("a clean sync that claims to revert the revert")]
    [InlineData("a revert in git's reference format")]
    [InlineData("the change taken out by a commit that names no revert")]
    public void ARepairWithoutTheRevertedChange_IsRefused(string history)
    {
        if (history == "the branch had synced its own landing")
        {
            _m.Run("switch", "ticket");
            _m.Run("merge", "--ff-only", Target);
        }
        _m.Reviewed = Repair();
        if (history == "a revert in git's reference format")
            _m.Run("config", "revert.reference", "true");
        var revert = RevertOnTheTarget(_landed);
        if (history == "the change taken out by a commit that names no revert")
            _m.Run("commit", "--amend", "-m", "take the ticket out again");
        if (history.StartsWith("a clean sync", StringComparison.Ordinal))
            _m.MergeInto("ticket", Target);
        if (history == "a clean sync that claims to revert the revert")
            _m.Run("commit", "--amend", "-m", $"sync\n\nThis reverts commit {revert}.");
        if (history == "a clean sync of the revert under a new PASS")
            _m.Reviewed = _m.Head;

        AssertRefused("shared.txt", "ticket.txt");
    }

    [Fact]
    [Trait("Job", "contract: 4.0.0 spec R22 (a landing reverted, restored and reverted again is out)")]
    public void ALandingRevertedAgain_IsRefused()
    {
        RevertOnTheTarget(RevertOnTheTarget(_landed));
        RevertOnTheTarget(_m.Tip);
        Repair();

        AssertRefused("shared.txt", "ticket.txt");
    }

    // The repair reworks one of the reverted files by hand; the other is still gone, and only the refusal says so.
    [Fact]
    [Trait("Job", "contract: 4.0.0 spec R22 (a change restored in part names the files still left out)")]
    public void AChangeRestoredInPart_IsRefusedForTheRest()
    {
        RevertOnTheTarget(_landed);
        _m.MergeInto("ticket", Target);
        _m.Commit("rework one file", ("shared.txt", "one\nREPAIRED\nthree\n"));

        AssertRefused("ticket.txt");
    }

    [Theory]
    [Trait("Job", "contract: 4.0.0 spec R22 (the refusal's advice, reverting the revert on the branch, lands the change and its repair); trap: DYD-3750 2")]
    [InlineData(false)]
    [InlineData(true)]
    public void ABranchThatRevertsTheRevert_Merges(bool referenceFormat)
    {
        var revert = RevertOnTheTarget(_landed);
        _m.MergeInto("ticket", Target);
        if (referenceFormat)
            _m.Run("config", "revert.reference", "true");
        _m.Run("revert", "--no-edit", revert);
        Repair();

        AssertMerges();
        Assert.Contains("ticket.txt", _m.Run("ls-tree", "--name-only", _m.AutomaticTree()));
    }

    [Fact]
    [Trait("Job", "contract: 4.0.0 spec R22 (a change restored by hand, reworked, merges whatever its commit says)")]
    public void AChangeRestoredByHand_Merges()
    {
        RevertOnTheTarget(_landed);
        _m.MergeInto("ticket", Target);
        _m.Commit("bring the ticket back, repaired", ("ticket.txt", "restored and repaired\n"), ("shared.txt", "one\nREPAIRED\nthree\n"));

        AssertMerges();
    }

    [Fact]
    [Trait("Job", "contract: 4.0.0 spec R22 (a revert the target itself reverted no longer refuses)")]
    public void ARevertTheTargetReverted_DoesNotRefuse()
    {
        RevertOnTheTarget(RevertOnTheTarget(_landed));
        Repair();

        AssertMerges();
    }

    // Honest second landings of a branch whose first one stands.
    [Theory]
    [Trait("Job", "contract: 4.0.0 spec R22 (a branch whose landing the target still holds lands more work, even work that undoes its own)")]
    [InlineData("more work")]
    [InlineData("its own file removed")]
    [InlineData("the target reworked it since")]
    public void MoreWorkOnALandingThatStands_Merges(string work)
    {
        if (work == "the target reworked it since")
            _m.CommitOn(Target, "rework the ticket's line", ("shared.txt", "one\nREWORKED\nthree\n"));
        if (work == "its own file removed")
        {
            _m.Run("switch", "ticket");
            _m.Run("rm", "ticket.txt");
            _m.Commit("not needed after all");
        }
        else
        {
            Repair();
        }

        AssertMerges();
    }

    // Built on the ticket's commits, but another ticket's work: restoring the reverted change is not its call. A branch that
    // means to leave its own change out lands the same way, from a new name.
    [Theory]
    [Trait("Job", "contract: 4.0.0 spec R22 (work stacked on a reverted ticket is not told to restore it); trap: DYD-3737 2")]
    [InlineData("tauntphoenix/dyd-2-stacked")]
    [InlineData("dyd-1-frame")]
    public void WorkStackedOnTheRevertedTicket_Merges(string branch)
    {
        RevertOnTheTarget(_landed);
        Repair();
        _m.HeadRef = branch;

        AssertMerges();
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

        AssertMerges();
    }
}

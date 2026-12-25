namespace DynaDocs.Tests.Merge;

using DynaDocs.Commands;
using Dytest.TestTags;
using static MergeScenario;

/// <summary>What <c>dydo merge</c> refuses because the target reverted it (4.0.0 spec R22), and the honest merges it must let through.</summary>
[Collection("Integration")]
public sealed class RevertedLandingTests : RevertedLandingCase
{
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a repair landed again without its reverted change is refused, however the revert came in"), Trap("clean merge that loses the original change, , and 2")]
    [Trait("Job", "contract: 4.0.0 spec R22 (a repair landed again without its reverted change is refused, however the revert came in); trap: DYD-903 clean merge that loses the original change, DYD-3737 1, DYD-3750 1 and 2")]
    [InlineData("the repair alone")]
    [InlineData("the branch went on from its own landing")]
    [InlineData("the branch had synced its own landing")]
    [InlineData("a clean sync of the revert under the earlier PASS")]
    [InlineData("a clean sync of the revert under a new PASS")]
    [InlineData("a clean sync that claims to revert the revert")]
    [InlineData("a commit that claims to revert the revert")]
    [InlineData("a revert in git's reference format")]
    [InlineData("a revert whose message names nothing")]
    [InlineData("a revert that also reworks the file")]
    [InlineData("a revert that landed as a PR")]
    [InlineData("the branch renamed the reverted file")]
    public void ARepairWithoutTheRevertedChange_IsRefused(string history)
    {
        if (history == "the branch went on from its own landing")
            _m.Run("branch", "-f", "ticket", Target);
        if (history == "the branch had synced its own landing")
        {
            _m.CommitOn("ticket", "more", ("more.txt", "more\n"));
            _m.MergeInto("ticket", Target);
        }
        _m.Reviewed = Repair();
        if (history == "the branch renamed the reverted file")
        {
            _m.Run("mv", "ticket.txt", "renamed.txt");
            _m.Reviewed = _m.Commit("rename");
        }
        if (history == "a revert in git's reference format")
            _m.Run("config", "revert.reference", "true");
        if (history == "a revert that landed as a PR")
            _m.Run("branch", "undo", Target);
        var revert = Revert(_landed, history == "a revert that landed as a PR" ? "undo" : Target);
        if (history == "a revert that landed as a PR")
            Land("undo", "undo");
        if (history == "a revert whose message names nothing")
            revert = Amend("take the ticket out again");
        if (history == "a revert that also reworks the file")
        {
            File.WriteAllText(Path.Combine(_m.Scenario.Root, "shared.txt"), "one\nBY HAND\nthree\n");
            _m.Run("add", "-A");
            revert = Amend($"undo\n\nThis reverts commit {_landed}, reversing\nchanges made to {_landed}^1.");
        }
        if (history.StartsWith("a clean sync", StringComparison.Ordinal))
            _m.MergeInto("ticket", Target);
        if (history == "a clean sync that claims to revert the revert")
            Amend($"sync\n\nThis reverts commit {revert}.");
        if (history == "a clean sync of the revert under a new PASS")
            _m.Reviewed = _m.Head;
        if (history == "a commit that claims to revert the revert")
        {
            _m.MergeInto("ticket", Target);
            _m.Reviewed = _m.CommitOn("ticket", $"restore\n\nThis reverts commit {revert}.", ("other.txt", "other\n"));
        }

        AssertAllLeftOut(revert);
    }

    // Reverted commit by commit, only what a revert names is out.
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a revert of one commit of the landing refuses and names that commit")]
    [Trait("Job", "contract: 4.0.0 spec R22 (a revert of one commit of the landing refuses and names that commit)")]
    public void ARevertOfOneCommit_NamesOnlyThatCommit()
    {
        var revert = Revert(_work);
        Repair();

        AssertRefused([$"{_work[..12]} ticket line"], revert);
        FollowTheSteps();
        AssertMerges();
        Assert.Equal(Original.Trim(), Lands("shared.txt"));
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a revert made on a branch cut from the ticket and landed after it refuses"), Trap("a revert that came in from a branch of the ticket was missed")]
    [Trait("Job", "contract: 4.0.0 spec R22 (a revert made on a branch cut from the ticket and landed after it refuses); trap: DYD-3941 3")]
    public void ARevertMadeOffTheLanding_IsRefused()
    {
        _m.Run("branch", "other", "ticket");
        var revert = Revert(_work, "other");
        Land("other", "other");
        Repair();

        AssertRefused([$"{_work[..12]} ticket line"], revert);
        FollowTheSteps();
        AssertMerges();
        Assert.Equal(Original.Trim(), Lands("shared.txt"));
    }

    // Stacked part-way up a ticket that went on: what it never held is not its to restore.
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a branch is refused only for reverted commits it holds"), Trap("a branch was refused for a revert of commits it does not hold")]
    [Trait("Job", "contract: 4.0.0 spec R22 (a branch is refused only for reverted commits it holds); trap: DYD-3942 2")]
    public void ARevertOfACommitTheBranchNeverHeld_DoesNotRefuse()
    {
        _m.Run("branch", "stacked", _work);
        var later = _m.CommitOn("ticket", "later part", ("later.txt", "later\n"));
        Land("ticket", _m.HeadRef);
        Revert(later);
        _m.Run("branch", "-f", "ticket", "stacked");
        Repair();
        _m.HeadRef = "tauntphoenix/dyd-2-stacked";

        AssertMerges();
    }

    // A branch name is whatever its author typed, and the refusal is run by agents.
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Trap("a branch name a shell would act on is not printed into a command")]
    [Trait("Job", "trap: a branch name a shell would act on is not printed into a command")]
    public void ABranchNameAShellWouldActOn_IsNotPrintedIntoACommand()
    {
        _m.HeadRef = "x;touch$IFS'pwned'";
        Revert(_landed);
        Repair();

        var (exit, _, stderr) = _m.Merge();
        Assert.Equal(1, exit);
        Assert.DoesNotContain("pwned", stderr);
        Assert.Contains("  git merge --no-edit origin/<ticket branch>", stderr);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a restore the branch undid again restores nothing")]
    [Trait("Job", "contract: 4.0.0 spec R22 (a restore the branch undid again restores nothing)")]
    public void ARestoreUndoneOnTheBranch_IsRefused()
    {
        var revert = Revert(_landed);
        _m.MergeInto("ticket", Target);
        var undone = Revert(Revert(revert, "ticket"), "ticket");
        Repair();

        AssertAllLeftOut(undone);
        FollowTheSteps();
        AssertMerges();
        Assert.Equal("ticket", Lands("ticket.txt"));
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a revert the target itself reverted no longer refuses, though another ticket had synced it")]
    [Trait("Job", "contract: 4.0.0 spec R22 (a revert the target itself reverted no longer refuses, though another ticket had synced it)")]
    public void ARevertTheTargetReverted_DoesNotRefuse()
    {
        _m.Run("branch", "other", Target);
        var revert = Revert(_landed);
        _m.CommitOn("other", "another ticket", ("another.txt", "another\n"));
        _m.MergeInto("other", Target);
        Land("other", "other");
        Revert(revert);
        Repair();

        AssertMerges();
    }

    // Honest second landings of a branch whose first one stands.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a branch whose landing the target still holds lands more work, even work that undoes its own"), Trap("a branch's own undoing was taken for a revert on the target")]
    [Trait("Job", "contract: 4.0.0 spec R22 (a branch whose landing the target still holds lands more work, even work that undoes its own); trap: DYD-3769 B2")]
    [InlineData("more work")]
    [InlineData("its own file removed")]
    [InlineData("its own change reverted")]
    [InlineData("the target reworked it since")]
    [InlineData("the target renamed its file")]
    [InlineData("the target removed its file")]
    public void MoreWorkOnALandingThatStands_Merges(string work)
    {
        if (work == "the target reworked it since")
            _m.CommitOn(Target, "rework the ticket's line", ("shared.txt", "one\nREWORKED\nthree\n"));
        if (work.StartsWith("the target re", StringComparison.Ordinal) && work.EndsWith("file", StringComparison.Ordinal))
        {
            _m.Run("switch", Target);
            _m.Run(work.Contains("renamed", StringComparison.Ordinal) ? ["mv", "ticket.txt", "moved.txt"] : ["rm", "ticket.txt"]);
            _m.Commit("tidy");
        }
        if (work == "its own file removed")
        {
            _m.Run("switch", "ticket");
            _m.Run("rm", "ticket.txt");
            _m.Commit("not needed after all");
        }
        if (work == "its own change reverted")
        {
            _m.MergeInto("ticket", Target);
            Revert(_work, "ticket");
        }
        Repair();

        AssertMerges();
    }

    // The target moved the landed file before the revert, whose own message names nothing: only what it changes shows it.
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("an unnamed revert is seen through a rename on the target")]
    [Trait("Job", "contract: 4.0.0 spec R22 (an unnamed revert is seen through a rename on the target)")]
    public void AnUnnamedRevertAfterARename_IsRefused()
    {
        _m.Run("switch", Target);
        _m.Run("mv", "shared.txt", "moved.txt");
        _m.Commit("tidy");
        _m.CommitOn(Target, "unrelated", ("other.txt", "other\n"));
        Revert(_landed);
        Assert.Equal("one\ntwo\nthree", _m.Run("show", "HEAD:moved.txt"));
        var revert = Amend("take the ticket out again");
        Repair();

        AssertAllLeftOut(revert);
        FollowTheSteps();
        AssertLands("ticket.txt", "repair.txt");
        Assert.Equal(Original.Trim(), Lands("moved.txt"));
    }

    // The rest of the landing changed nothing on the target, so undoing one commit looks like undoing all of it.
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a revert that names one commit takes out no other, though the landing held nothing else to undo")]
    [Trait("Job", "contract: 4.0.0 spec R22 (a revert that names one commit takes out no other, though the landing held nothing else to undo)")]
    public void ARevertOfTheOnlyCommitThatCounted_LeavesTheOthers()
    {
        _m.CommitOn("ticket", "same as the target", ("later.txt", "later\n"));
        var counted = _m.CommitOn("ticket", "new", ("new.txt", "new\n"));
        _m.CommitOn(Target, "the target's own", ("later.txt", "later\n"));
        Land("ticket", _m.HeadRef);
        var revert = Revert(counted);
        Repair();

        AssertRefused([$"{counted[..12]} new"], revert);
        FollowTheSteps();
        AssertLands("ticket.txt", "later.txt", "new.txt", "repair.txt");
    }

    // Built on commits the target took out: landing it alone would drop them unsaid too, so it either restores them or leaves them.
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("work stacked on reverted commits is refused, and lands once rebased off them under another name"), Trap("work stacked on reverted commits landed without them")]
    [Trait("Job", "contract: 4.0.0 spec R22 (work stacked on reverted commits is refused, and lands once rebased off them under another name); trap: DYD-3737 2")]
    public void WorkStackedOnRevertedCommits_LandsOnceRebasedOffThem()
    {
        var revert = Revert(_landed);
        Repair();
        _m.HeadRef = "tauntphoenix/dyd-2-stacked";
        AssertAllLeftOut(revert);

        _m.Run("rebase", "--onto", Target, _work, "ticket");
        AssertMerges();
        Assert.DoesNotContain("ticket.txt", _m.Run("ls-tree", "--name-only", _m.AutomaticTree()));
    }

    // Another ticket cut from a target that held the landing: merging it rightly keeps the change reverted.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("another ticket's branch is not refused for a revert that is not its own")]
    [Trait("Job", "contract: 4.0.0 spec R22 (another ticket's branch is not refused for a revert that is not its own)")]
    [InlineData(false)]
    [InlineData(true)]
    public void AnotherTicketCutBeforeTheRevert_Merges(bool synced)
    {
        _m.Run("branch", "-f", "ticket", Target);
        _m.CommitOn("ticket", "another ticket", ("another.txt", "another\n"));
        Revert(_landed);
        if (synced)
            _m.MergeInto("ticket", Target);
        _m.HeadRef = "tauntphoenix/dyd-2-other";

        AssertMerges();
    }
}

namespace DynaDocs.Tests.Merge;

using DynaDocs.Commands;
using DynaDocs.Services;
using Dytest.TestTags;
using static MergeScenario;

/// <summary>The commands the refusal prints land the reverted work and its repair (4.0.0 spec R22, DYD-3843), run as printed from start to end.</summary>
[Collection("Integration")]
public sealed class RevertedLandingStepsTests : RevertedLandingCase
{
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a landing reverted, restored and reverted again is out")]
    [Trait("Job", "contract: 4.0.0 spec R22 (a landing reverted, restored and reverted again is out)")]
    public void ALandingRevertedAgain_IsRefusedUntilTheStepsRestoreIt()
    {
        var restore = Revert(Revert(_landed));
        var again = Revert(restore);
        Repair();

        AssertAllLeftOut(again);
        FollowTheSteps();
        AssertMerges();
        Assert.Equal("ticket", Lands("ticket.txt"));
    }

    // Each starts from the refusal and ends in a merge that lands the original change, its repair and the target's later work.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("the refusal's own commands land the change and its repair, also when the repair edits what was reverted"), Trap("steps that do nothing")]
    [Trait("Job", "contract: 4.0.0 spec R22, DYD-3843 (the refusal's own commands land the change and its repair, also when the repair edits what was reverted); trap: DYD-3843 steps that do nothing")]
    [InlineData("the repair leaves the reverted files alone")]
    [InlineData("the repair edits the reverted files")]
    [InlineData("the target reworked the same line since")]
    [InlineData("the branch had synced the revert")]
    [InlineData("the branch had synced the revert and dropped its repair")]
    [InlineData("each commit was reverted on its own")]
    [InlineData("the revert landed as a PR")]
    public void TheRefusalsSteps_LandTheChangeAndItsRepair(string history)
    {
        var repaired = history == "the repair leaves the reverted files alone" ? Original : "one\nREPAIRED\nthree\n";
        var dropped = history == "the branch had synced the revert and dropped its repair";
        _m.CommitOn("ticket", "repair", ("shared.txt", repaired), ("repair.txt", "repair\n"));
        if (history == "each commit was reverted on its own")
        {
            Revert(_work);
            Revert(_m.Run("rev-parse", _work + "^"));
        }
        else if (history == "the revert landed as a PR")
        {
            _m.Run("branch", "undo", Target);
            Revert(_landed, "undo");
            Land("undo", "undo");
        }
        else
        {
            Revert(_landed);
        }
        if (history == "the target reworked the same line since")
            _m.CommitOn(Target, "rework", ("shared.txt", "one\nREWORKED\nthree\n"));
        _m.CommitOn(Target, "later target work", ("later.txt", "later\n"));
        if (history.StartsWith("the branch had synced the revert", StringComparison.Ordinal))
            _m.ResolveInto("ticket", Target, dropped ? "one\ntwo\nthree\n" : repaired);

        Assert.Equal(1, _m.Merge().Exit);
        FollowTheSteps(repaired);

        AssertMerges();
        Assert.Equal(((dropped ? Original : repaired).Trim(), "ticket", "repair", "later"), (Lands("shared.txt"), Lands("ticket.txt"), Lands("repair.txt"), Lands("later.txt")));
    }

    // Two reverts, and the target changed the first one's line between them: undone from the newest, the older would conflict.
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("each revert is undone on its own commit, so one round of the steps is enough")]
    [Trait("Job", "contract: 4.0.0 spec R22, DYD-3943 (each revert is undone on its own commit, so one round of the steps is enough)")]
    public void ARevertThatWouldConflictFromTheNewest_IsUndoneInOneRound()
    {
        var first = Revert(_work);
        _m.CommitOn(Target, "rework", ("shared.txt", "one\nREWORKED\nthree\n"));
        var second = Revert(_m.Run("rev-parse", _work + "^"));
        Repair();
        AssertAllLeftOut(second, first);

        FollowTheSteps(Original);
        AssertLands("ticket.txt", "repair.txt");
        Assert.Equal(Original.Trim(), Lands("shared.txt"));
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("two reverts that landed as parallel PRs are undone by one round of the steps")]
    [Trait("Job", "contract: 4.0.0 spec R22, DYD-3943 (two reverts that landed as parallel PRs are undone by one round of the steps)")]
    public void RevertsThatLandedAsParallelPrs_AreUndoneInOneRound()
    {
        _m.Run("branch", "undo-line", Target);
        _m.Run("branch", "undo-file", Target);
        Revert(_work, "undo-line");
        Revert(_m.Run("rev-parse", _work + "^"), "undo-file");
        Land("undo-line", "undo-line");
        Land("undo-file", "undo-file");
        Repair();

        Assert.Equal(1, _m.Merge().Exit);
        FollowTheSteps();
        AssertLands("ticket.txt", "repair.txt");
        Assert.Equal(Original.Trim(), Lands("shared.txt"));
    }

    // The branch builds on two landings: its own twice, or those of the two tickets it is stacked on.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("every landing the branch builds on counts, not only the nearest"), Trap("a reverted landing behind the nearest one was missed")]
    [Trait("Job", "contract: 4.0.0 spec R22 (every landing the branch builds on counts, not only the nearest); trap: DYD-3922 1")]
    [InlineData("the first", null)]
    [InlineData("both", null)]
    [InlineData("the first", "tauntphoenix/dyd-1-part3")]
    [InlineData("both", "tauntphoenix/dyd-1-part3")]
    public void AnEarlierLandingReverted_IsRefusedUntilTheStepsRestoreIt(string reverted, string? stacked)
    {
        _m.CommitOn("ticket", "part two", ("part2.txt", "two\n"));
        var second = Land("ticket", stacked == null ? _m.HeadRef : "tauntphoenix/dyd-1-part2");
        string[] reverts = reverted == "both" ? [Revert(second), Revert(_landed)] : [Revert(_landed)];
        Repair();
        _m.HeadRef = stacked ?? _m.HeadRef;

        string[] first = [$"{_work[..12]} ticket line", $"{_m.Run("rev-parse", _work + "^")[..12]} ticket file"];
        AssertRefused(reverted == "both" ? [$"{_m.Run("rev-parse", second + "^2")[..12]} part two", .. first] : first, [.. reverts.Reverse()]);
        FollowTheSteps();
        AssertLands("ticket.txt", "part2.txt", "repair.txt");
        Assert.Equal(Original.Trim(), Lands("shared.txt"));
    }

    // A ticket merged into an integration branch that landed; the revert takes out just that ticket's merge.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a revert of a merge inside a landing refuses; one that landed with the work it reverts took nothing from the target"), Trap("a revert inside a landing was missed, or one that took nothing away refused the merge")]
    [Trait("Job", "contract: 4.0.0 spec R22 (a revert of a merge inside a landing refuses; one that landed with the work it reverts took nothing from the target); trap: DYD-3922 2, LC pull request 228")]
    [InlineData(false)]
    [InlineData(true)]
    public void ARevertOfAMergeInsideALanding_IsRefusedUntilTheStepsRestoreIt(bool landedWithIt)
    {
        _m.Run("branch", "integration", _m.Base);
        _m.Run("branch", "-f", "ticket", _m.Base);
        var child = _m.CommitOn("ticket", "child work", ("child.txt", "child\n"));
        _m.CommitOn("integration", "integration work", ("integration.txt", "integration\n"));
        _m.Run("merge", "--no-ff", "-m", $"Merge pull request #5 from acme/{_m.HeadRef}", "ticket");
        var merged = _m.Run("rev-parse", "HEAD");
        if (landedWithIt)
            Revert(merged, "integration");
        Land("integration", "integration");
        var revert = landedWithIt ? null : Revert(merged);
        Repair();
        if (revert == null)
        {
            AssertMerges();
            return;
        }

        AssertRefused([$"{child[..12]} child work"], revert);
        FollowTheSteps();
        AssertLands("child.txt", "integration.txt", "repair.txt");
    }

    // The branch reverted its landed commits itself. git leaves them out whether or not it then brought them back, so it is
    // refused either way, and the steps land what the branch holds: the work again, or without what it dropped.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a branch that reverted its own landed work is refused, and the steps land what it holds"), Trap("a branch that reverted its own landed work merged without it")]
    [Trait("Job", "contract: 4.0.0 spec R22 (a branch that reverted its own landed work is refused, and the steps land what it holds); trap: DYD-3988")]
    [InlineData("committed again with a fix")]
    [InlineData("picked back before the target's revert")]
    [InlineData("one of them dropped for good")]
    public void WorkTheBranchItselfReverted_IsRefusedUntilTheStepsLandWhatItHolds(string since)
    {
        var file = _m.Run("rev-parse", _work + "^");
        Revert(_work, "ticket");
        if (since != "one of them dropped for good")
            Revert(file, "ticket");
        if (since == "picked back before the target's revert")
            _m.Run("cherry-pick", file, _work);
        var revert = Revert(_landed);
        if (since == "committed again with a fix")
            _m.CommitOn("ticket", "the ticket again", ("shared.txt", Original), ("ticket.txt", "ticket\n"));
        Repair();

        AssertAllLeftOut(revert);
        FollowTheSteps();
        AssertLands("ticket.txt", "repair.txt");
        Assert.Equal(since == "one of them dropped for good" ? "one\ntwo\nthree" : Original.Trim(), Lands("shared.txt"));
    }

    // The process run twice: the steps' restore lands beside the repair, and that second merge is reverted too.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a restore reverted with the merge that carried it restores nothing"), Trap("a restore that was itself reverted still counted as one")]
    [Trait("Job", "contract: 4.0.0 spec R22 (a restore reverted with the merge that carried it restores nothing); trap: DYD-3922 3")]
    [InlineData("the ticket went on")]
    [InlineData("the ticket was reset to its first head")]
    [InlineData("another ticket is stacked on its first head")]
    public void ARestoreRevertedWithItsMerge_IsRefusedUntilTheStepsRestoreIt(string head)
    {
        Revert(_landed);
        Repair();
        FollowTheSteps();
        AssertMerges();
        var second = Revert(Land("ticket", _m.HeadRef));
        if (head != "the ticket went on")
            _m.Run("branch", "-f", "ticket", _work);
        _m.CommitOn("ticket", "second repair", ("repair2.txt", "repair2\n"));
        if (head.StartsWith("another", StringComparison.Ordinal))
            _m.HeadRef = "tauntphoenix/dyd-2-stacked";

        var refusal = _m.Merge();
        Assert.True(refusal.Exit == 1 && refusal.Stderr.Contains($"reverted by: {second[..12]} ", StringComparison.Ordinal), refusal.ToString());
        FollowTheSteps();
        AssertLands("ticket.txt", "repair.txt", "repair2.txt");
        Assert.Equal(Original.Trim(), Lands("shared.txt"));
    }

    // The target's own restore conflicted and was finished by hand, so nothing shows it is whole: refused, with a way out.
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a restore made by hand is not trusted, and the steps still land the work")]
    [Trait("Job", "contract: 4.0.0 spec R22, DYD-3942 1 (a restore made by hand is not trusted, and the steps still land the work)")]
    public void ARestoreTheTargetMadeByHand_IsRefusedUntilTheStepsRestoreIt()
    {
        var revert = Revert(_landed);
        _m.CommitOn(Target, "rework", ("shared.txt", "one\nREWORKED\nthree\n"));
        Assert.False(GitRunner.Run(_m.Scenario.Root, "revert", "--no-edit", revert).Ok, "the restore was meant to conflict");
        _m.Commit($"restore\n\nThis reverts commit {revert}.", ("shared.txt", "one\nTICKET REWORKED\nthree\n"));
        Repair();

        AssertAllLeftOut(revert);
        FollowTheSteps("one\nTICKET REWORKED\nthree\n");
        AssertLands("ticket.txt", "repair.txt");
    }

    // The target reverted the PR that carried the revert. With other work in that PR, nothing shows this work came back whole.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a revert PR reverted as a whole no longer refuses; one that carried other work is refused, with a way out")]
    [Trait("Job", "contract: 4.0.0 spec R22 (a revert PR reverted as a whole no longer refuses; one that carried other work is refused, with a way out)")]
    [InlineData(false)]
    [InlineData(true)]
    public void ARevertTakenOutWithItsPr_RefusesOnlyWhenThePrCarriedMore(bool more)
    {
        _m.Run("branch", "undo", Target);
        var revert = Revert(_landed, "undo");
        if (more)
            _m.CommitOn("undo", "and more", ("more.txt", "more\n"));
        var undone = Land("undo", "undo");
        Repair();
        AssertAllLeftOut(revert);

        Revert(undone);
        if (more)
        {
            AssertAllLeftOut(revert);
            FollowTheSteps();
        }
        AssertLands("ticket.txt", "repair.txt");
    }

    // The restore is a commit of the ticket's own, so an earlier PASS does not carry it.
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("the restored change needs a new PASS")]
    [Trait("Job", "contract: 4.0.0 spec R22 and R24 (the restored change needs a new PASS)")]
    public void TheRestoredChange_NeedsANewReview()
    {
        var reviewed = Repair();
        Revert(_landed);
        FollowTheSteps();
        _m.Reviewed = reviewed;

        var (exit, _, stderr) = _m.Merge();
        Assert.True(exit == 1 && stderr.StartsWith("refused: PR #7's Independent review holds no PASS", StringComparison.Ordinal), stderr);
    }
}

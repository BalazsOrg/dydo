namespace DynaDocs.Tests.Merge;

using System.Text.RegularExpressions;
using DynaDocs.Services;
using static MergeScenario;

/// <summary>
/// Work that landed, was reverted on the target and comes again (4.0.0 spec R22, DR 065 §14), on real commits. git
/// counts it as merged, so a clean merge of the repair alone leaves it out and says nothing: <c>dydo merge</c> refuses
/// until the branch holds a commit that undoes the revert. The way out is the refusal's own commands, run as printed.
/// </summary>
[Collection("Integration")]
public sealed partial class RevertedLandingTests : IDisposable
{
    private const string Original = "one\nTICKET\nthree\n";
    private readonly RealMerge _m = new();
    private readonly string _work;
    private readonly string _landed;

    public RevertedLandingTests()
    {
        _m.CommitOn(Target, "target work", ("target.txt", "target\n"));
        _m.CommitOn("ticket", "ticket file", ("ticket.txt", "ticket\n"));
        _work = _m.CommitOn("ticket", "ticket line", ("shared.txt", Original));
        _landed = Land("ticket", _m.HeadRef);
    }

    public void Dispose() => _m.Dispose();

    /// <summary>Lands a branch as it is, with the subject <c>dydo merge</c> gives.</summary>
    private string Land(string branch, string name)
    {
        _m.Run("switch", Target);
        _m.Run("merge", "--no-ff", "-m", $"Merge pull request #6 from acme/{name}", branch);
        return _m.Tip;
    }

    private string Revert(string commit, string branch = Target)
    {
        _m.Run("switch", branch);
        _m.Run(["revert", "--no-edit", .. _m.Run("rev-parse", commit + "^@").Contains('\n') ? ["-m", "1"] : Array.Empty<string>(), commit]);
        return _m.Run("rev-parse", "HEAD");
    }

    private string Repair() => _m.CommitOn("ticket", "repair", ("repair.txt", "repair\n"));

    private string Amend(string message)
    {
        _m.Run("commit", "--amend", "-m", message);
        return _m.Run("rev-parse", "HEAD");
    }

    /// <summary>The refusal, the same with and without <c>--dry-run</c>, that names these commits as left out and these as the reverts.</summary>
    private string AssertRefused(string[] leftOut, params string[] reverts)
    {
        var dry = _m.Merge(dryRun: true);
        var real = _m.Merge();

        Assert.True((dry.Exit, real.Exit) == (1, 1), $"dry {dry}, real {real}");
        Assert.StartsWith($"refused: {Target} reverted work of merge ", real.Stderr, StringComparison.Ordinal);
        Assert.Equal(dry.Stderr, real.Stderr);
        Assert.Equal(leftOut, NamedRegex().Matches(real.Stderr).Where(match => match.Groups[1].Value == "left out").Select(match => match.Groups[2].Value));
        Assert.Equal(reverts.Select(sha => sha[..12]), NamedRegex().Matches(real.Stderr).Where(match => match.Groups[1].Value == "reverted by").Select(match => match.Groups[2].Value.Split(' ')[0]));
        Assert.Empty(_m.GitHub.Writes);
        return real.Stderr;
    }

    private void AssertAllLeftOut(params string[] reverts) =>
        AssertRefused([$"{_work[..12]} ticket line", $"{_m.Run("rev-parse", _work + "^")[..12]} ticket file"], reverts);

    private void AssertMerges()
    {
        var (exit, _, stderr) = _m.Merge();
        Assert.True(exit == 0, stderr);
    }

    /// <summary>Runs the refusal's own commands as printed; a conflict is resolved in <c>shared.txt</c> to the text.</summary>
    private void FollowTheSteps(string? resolution = null)
    {
        var refusal = _m.Merge(dryRun: true).Stderr;
        var steps = StepsRegex().Match(refusal);
        Assert.True(steps.Success, refusal);
        _m.Run("switch", "-c", "again", steps.Groups["start"].Value);
        _m.Run(["revert", "--no-edit", .. steps.Groups["reverts"].Value.Split(' ')]);
        foreach (var other in new[] { "ticket", Target })
        {
            if (GitRunner.Run(_m.Scenario.Root, "merge", "--no-edit", other).Ok)
                continue;
            Assert.True(resolution != null, $"merging {other} conflicts: {_m.Run("status", "--short")}");
            _m.Commit($"merge {other}", ("shared.txt", resolution));
        }
        _m.Run("switch", "ticket");
        _m.Run("merge", "--ff-only", "again");
        _m.Reviewed = null;
    }

    private string Lands(string path) => _m.Run("show", $"{_m.AutomaticTree()}:{path}");

    [Theory]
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

    // Two reverts, and the target changed the first one's line between them: undone from the newest, the older conflicts.
    [Fact]
    [Trait("Job", "contract: 4.0.0 spec R22, DYD-3843 (a revert that conflicts from the newest is undone from its own commit, as the reference says)")]
    public void ARevertThatConflictsFromTheNewest_IsUndoneFromItsOwnCommit()
    {
        var first = Revert(_work);
        _m.CommitOn(Target, "rework", ("shared.txt", "one\nREWORKED\nthree\n"));
        var second = Revert(_m.Run("rev-parse", _work + "^"));
        Repair();
        AssertAllLeftOut(second, first);

        _m.Run("branch", "again", second);
        _m.Run("branch", "older", first);
        Revert(second, "again");
        Assert.False(GitRunner.Run(_m.Scenario.Root, "revert", "--no-edit", first).Ok, "the older revert was meant to conflict");
        _m.Run("revert", "--abort");
        Revert(first, "older");
        _m.ResolveInto("again", "older", Original);
        _m.MergeInto("again", "ticket");
        _m.Run("branch", "-f", "ticket", "again");

        AssertMerges();
        Assert.Equal((Original.Trim(), "ticket", "repair"), (Lands("shared.txt"), Lands("ticket.txt"), Lands("repair.txt")));
    }

    // The restore is a commit of the ticket's own, so an earlier PASS does not carry it.
    [Fact]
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

    [Fact]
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

    // Built on commits the target took out: landing it alone would drop them unsaid too, so it either restores them or leaves them.
    [Fact]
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

    [GeneratedRegex("^(left out|reverted by): (.+?)\r?$", RegexOptions.Multiline)]
    private static partial Regex NamedRegex();

    [GeneratedRegex("^to land it: git switch -c <new branch> (?<start>[0-9a-f]+); git revert (?<reverts>[0-9a-f ]+); git merge the ticket branch, then ", RegexOptions.Multiline)]
    private static partial Regex StepsRegex();
}

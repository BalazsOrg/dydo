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
        Assert.StartsWith($"refused: {Target} reverted commits this branch builds on, ", real.Stderr, StringComparison.Ordinal);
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

    /// <summary>
    /// Runs every command the refusal prints, as printed, against an origin of its own that holds both branches; a merge
    /// that conflicts is resolved in <c>shared.txt</c> to the text. The ticket is then what the last command pushed.
    /// </summary>
    private void FollowTheSteps(string? resolution = null)
    {
        var refusal = _m.Merge(dryRun: true).Stderr;
        var steps = StepsRegex().Matches(refusal).Select(match => match.Groups[1].Value.Split(' ')).ToList();
        Assert.True(steps.Count > 0, refusal);
        var url = _m.Run("remote", "get-url", "origin");
        var origin = Path.Combine(_m.Scenario.Root, ".git", "test-origin.git");
        _m.Run("init", "--bare", "--quiet", origin);
        _m.Run("remote", "set-url", "origin", origin);
        _m.Run("push", "--quiet", "--force", "origin", $"ticket:refs/heads/{_m.HeadRef}", Target);
        foreach (var step in steps)
        {
            if (GitRunner.Run(_m.Scenario.Root, step) is not { Ok: false } stopped)
                continue;
            Assert.True(step[0] == "merge" && resolution != null, $"git {string.Join(' ', step)}: {stopped.Text}{stopped.Error}\nof\n{refusal}");
            _m.Commit("resolve", ("shared.txt", resolution!));
        }
        _m.Run("fetch", "--quiet", "origin");
        _m.Run("branch", "-f", "ticket", $"origin/{_m.HeadRef}");
        _m.Run("remote", "set-url", "origin", url);
        _m.Reviewed = null;
    }

    private void AssertLands(params string[] files)
    {
        AssertMerges();
        Assert.Empty(files.Except(_m.Run("ls-tree", "--name-only", _m.AutomaticTree()).Split('\n')));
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

    // Two reverts, and the target changed the first one's line between them: undone from the newest, the older would conflict.
    [Fact]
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

    // The process run twice: the steps' restore lands beside the repair, and that second merge is reverted too.
    [Theory]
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

    [Fact]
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

    // The target's own restore conflicted and was finished by hand, so nothing shows it is whole: refused, with a way out.
    [Fact]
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

    // Stacked part-way up a ticket that went on: what it never held is not its to restore.
    [Fact]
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
    [Trait("Job", "security: a branch name a shell would act on is not printed into a command")]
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

    // The target moved the landed file before the revert, whose own message names nothing: only what it changes shows it.
    [Fact]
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

    // The branch dropped its first commit itself, then the target reverted the landing: only the rest is missed.
    [Theory]
    [Trait("Job", "contract: 4.0.0 spec R22 (work the branch itself reverted is not missed, unless the branch took that back)")]
    [InlineData(false)]
    [InlineData(true)]
    public void WorkTheBranchItselfReverted_IsNotMissed(bool takenBack)
    {
        var dropped = Revert(_work, "ticket");
        if (takenBack)
            Revert(dropped, "ticket");
        var revert = Revert(_landed);
        Repair();

        if (takenBack)
            AssertAllLeftOut(revert);
        else
            AssertRefused([$"{_m.Run("rev-parse", _work + "^")[..12]} ticket file"], revert);
    }

    // The rest of the landing changed nothing on the target, so undoing one commit looks like undoing all of it.
    [Fact]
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

    [GeneratedRegex("^  git (.+?)\r?$", RegexOptions.Multiline)]
    private static partial Regex StepsRegex();
}

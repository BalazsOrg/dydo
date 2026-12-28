namespace DynaDocs.Tests.Merge;

using DynaDocs.Commands;
using Dytest.TestTags;
using static MergeScenario;

/// <summary>
/// A PASS on an ancestor of the head (4.0.0 spec R24, DR 065 §17), on real commits: it stands when every later commit is
/// a clean sync, a two-parent merge holding git's automatic tree whose second parent is already in the target.
/// Anything else after the reviewed commit needs a fresh Review.
/// </summary>
[Collection("Integration")]
public sealed class AncestorPassTests : IDisposable
{
    private readonly RealMerge _m = new();

    public AncestorPassTests()
    {
        _m.Diverge();
        _m.Reviewed = _m.Head;
    }

    public void Dispose() => _m.Dispose();

    private static string Short(string sha) => sha[..12];

    private void Sync(string? hand = null)
    {
        _m.CommitOn(Target, "more target work", ($"target-{Guid.NewGuid():N}.txt", "more\n"));
        _m.MergeInto("ticket", Target, hand);
    }

    /// <summary>Refused with this reason, or null when the refusal and the PASS it found are all there is to say.</summary>
    private void AssertRefused(string? why)
    {
        var dry = _m.Merge(dryRun: true);
        var real = _m.Merge();

        Assert.Equal((1, 1), (dry.Exit, real.Exit));
        Assert.Equal(dry.Stderr, real.Stderr);
        Assert.StartsWith($"refused: PR #7's Independent review holds no PASS for candidate {Short(_m.Head)}", real.Stderr, StringComparison.Ordinal);
        Assert.Contains($"found PASS for {Short(_m.Reviewed!)}", real.Stderr);
        if (why != null)
            Assert.Contains(why, real.Stderr);
        else
            Assert.Equal(2, Lines(real.Stderr).Length);
        Assert.Empty(_m.GitHub.Writes);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a PASS stands across clean syncs; the trailers name the reviewed commit and the merge takes the head")]
    [Trait("Job", "contract: 4.0.0 spec R24 (a PASS stands across clean syncs; the trailers name the reviewed commit and the merge takes the head)")]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    public void APassFollowedOnlyByCleanSyncs_Merges(int syncs, bool targetMovedOn)
    {
        for (var sync = 0; sync < syncs; sync++)
            Sync();
        if (targetMovedOn)
            _m.CommitOn(Target, "later target work", ("later.txt", "later\n"));

        var (exit, stdout, stderr) = _m.Merge();

        Assert.True(exit == 0, stderr);
        Assert.Contains($"note: the PASS names {Short(_m.Reviewed!)}; every later commit is a clean sync from {Target}", stdout);
        var body = _m.GitHub.Writes.First().Body!;
        var message = (body["commit_message"] ?? body["message"])!.GetValue<string>();
        Assert.Contains($"\nReviewed-Candidate: {_m.Reviewed}\n", message);
        Assert.Equal(_m.Head, targetMovedOn ? body["head"]!.GetValue<string>() : body["parents"]!.AsArray()[1]!.GetValue<string>());
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a commit of its own after the PASS needs a fresh Review, wherever it sits among the syncs")]
    [Trait("Job", "contract: 4.0.0 spec R24 (a commit of its own after the PASS needs a fresh Review, wherever it sits among the syncs)")]
    [InlineData("alone")]
    [InlineData("before a sync")]
    [InlineData("after a sync")]
    public void AnUnreviewedCommitAfterThePass_IsRefused(string where)
    {
        if (where == "after a sync")
            Sync();
        var commit = _m.CommitOn("ticket", "unreviewed", ("unreviewed.txt", "new\n"));
        if (where == "before a sync")
            Sync();

        AssertRefused(where == "before a sync" ? $"{Short(commit)} is not a sync" : null);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a hand-shaped sync needs a fresh Review, also under a later clean one"), Trap("a later clean sync hid a hand-shaped one, and the old PASS stood")]
    [Trait("Job", "contract: 4.0.0 spec R24 and R19 (a hand-shaped sync needs a fresh Review, also under a later clean one); trap: DYD-2855")]
    [InlineData(false)]
    [InlineData(true)]
    public void AHandShapedSync_IsRefused(bool underACleanOne)
    {
        Sync(hand: "one\ntwo\nslipped in\n");
        var sync = _m.Head;
        if (underACleanOne)
            Sync();

        AssertRefused($"{Short(sync)} is a hand-shaped sync");
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a clean merge of a commit the target does not hold is not a sync")]
    [Trait("Job", "contract: 4.0.0 spec R24 (a clean merge of a commit the target does not hold is not a sync)")]
    public void AMergeOfWorkTheTargetLacks_IsRefused()
    {
        _m.Run("switch", "-c", "other", _m.Base);
        var other = _m.Commit("unreviewed work", ("other.txt", "other\n"));
        var merge = _m.MergeInto("ticket", "other");

        AssertRefused($"{Short(merge)} merges {Short(other)}, which {Target} does not contain");
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a sync's reviewed side is its first parent: the target merged with the ticket on the other side is no sync")]
    [Trait("Job", "contract: 4.0.0 spec R24 (a sync's reviewed side is its first parent: the target merged with the ticket on the other side is no sync)")]
    public void AMergeWithItsParentsSwapped_IsRefused()
    {
        _m.Run("switch", "-c", "swapped", Target);
        var merge = _m.MergeInto("swapped", "ticket");
        _m.Run("branch", "-f", "ticket", merge);

        AssertRefused($"{Short(merge)} merges {Short(_m.Reviewed!)}, which {Target} does not contain");
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a merge of two branches at once is not a sync, though the target holds both")]
    [Trait("Job", "contract: 4.0.0 spec R24 (a merge of two branches at once is not a sync, though the target holds both)")]
    public void AnOctopusMerge_IsRefused()
    {
        _m.Run("switch", "-c", "side", _m.Base);
        _m.Commit("side work", ("side.txt", "side\n"));
        _m.MergeInto(Target, "side");
        _m.Run("switch", "ticket");
        _m.Run("merge", "--no-ff", "-m", "two at once", Target + "^1", "side");

        AssertRefused($"{Short(_m.Head)} is not a sync");
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a FAIL for the head or a sync below it refuses, in the PR and on the Review, though an ancestor has a PASS"), Trap("a FAIL on the Review for a later sync was not read")]
    [Trait("Job", "contract: 4.0.0 spec R24 (a FAIL for the head or a sync below it refuses, in the PR and on the Review, though an ancestor has a PASS); trap: DYD-3840")]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void AFailForALaterSync_RefusesThePassOnItsAncestor(bool onTheReview, bool belowTheHead)
    {
        Sync();
        var failed = _m.Head;
        if (belowTheHead)
            Sync();
        var line = $"FAIL - rubric/type: code; candidate {failed}; base {_m.Base}; review DYD-9";
        if (onTheReview)
            _m.Scenario.Reviews.Pages = [[PassLine(_m.Reviewed!, reviewBase: _m.Base), line]];
        else
            _m.Verdicts = line;

        var (exit, _, stderr) = _m.Merge();

        Assert.True(exit == 1, $"exit {exit}, expected 1: {stderr}");
        Assert.StartsWith($"refused: {(onTheReview ? "Review DYD-9" : "the review section")} also holds a FAIL for {Short(failed)}", stderr, StringComparison.Ordinal);
        Assert.Empty(_m.GitHub.Writes);
    }
}

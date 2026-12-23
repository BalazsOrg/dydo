namespace DynaDocs.Tests.Merge;

using System.Text.Json.Nodes;
using static FakeGitHub;
using static MergeScenario;

/// <summary>
/// <c>dydo merge</c> on a PR that has landed already, on real commits: a rerun after a lost answer, or after an answer that
/// something landed wrong. The PR's own landing, known by its subject whatever its parents are, is held to the pins and
/// the automatic tree again, so in every state GitHub can show it a bad landing exits 2 and a good one 0, dry
/// run or real. What no read can show is unverified, exit 2. Nothing is written but the merge GitHub answers 204.
/// </summary>
[Collection("Integration")]
public sealed class ReconcileTests : IDisposable
{
    private const string Closed = "closed as merged";
    private const string ClosedLagging = "closed as merged, the branch read lags";
    private const string ClosedUnmarked = "closed, not marked merged";
    private const string Open = "still open";
    private const string OpenLagging = "still open, the branch read lags, 204";

    private readonly RealMerge _m = new();
    private readonly string _pin;

    public ReconcileTests()
    {
        _m.Diverge();
        _pin = _m.Tip;
    }

    /// <summary>Every landing, in every state GitHub can show it in, dry run and real, pinned as before and at the new tip.</summary>
    public static TheoryData<string, string, bool, bool> EveryState()
    {
        var data = new TheoryData<string, string, bool, bool>();
        foreach (var landing in new[] { "good", "another tree", "another tip", "a later head", "an unrelated head", "one parent" })
        {
            foreach (var state in new[] { Closed, ClosedLagging, ClosedUnmarked, Open, OpenLagging })
            {
                foreach (var dryRun in new[] { false, true })
                {
                    foreach (var newPin in new[] { false, true })
                    {
                        // A lagging open PR looks untouched to a dry run, takes no new pin, and gets no 204 for a head that is not in.
                        if (state != OpenLagging || !dryRun && !newPin && landing != "an unrelated head")
                            data.Add(landing, state, dryRun, newPin);
                    }
                }
            }
        }
        return data;
    }

    public void Dispose() => _m.Dispose();

    [Theory]
    [Trait("Job", "contract: DYD-903 (a landed PR is checked again before anything else: a bad landing is never success, refused or nothing merged); trap: DYD-3720 B1, DYD-3731, DYD-3749")]
    [MemberData(nameof(EveryState))]
    public void ALandedPr_IsHeldToWhatWasApproved(string landing, string state, bool dryRun, bool newPin)
    {
        var (landed, wrong) = LandAs(landing);
        Show(state);

        var (exit, stdout, stderr) = _m.Dydo(newPin ? _m.Tip : _pin, _m.Head, dryRun);

        if (wrong == null)
        {
            Assert.True(exit == 0, stderr);
            Assert.Equal([$"already integrated (no new merge commit): PR #7 ({_m.Head[..12]}) is in {Target}"], Lines(stdout));
        }
        else
        {
            Assert.True(exit == 2, $"a bad landing was not reported: exit {exit}: {stdout}{stderr}");
            Assert.StartsWith($"error: PR #7 merged into {Target} as {landed[..12]}, but its {wrong}", stderr, StringComparison.Ordinal);
            Assert.Contains("the merge landed", stderr);
            Assert.Empty(stdout);
        }
        Assert.Equal(state == OpenLagging ? 1 : 0, _m.GitHub.Writes.Count());
    }

    /// <summary>Lands the ticket, then the next PR on top; the landing, and what is wrong with it as the error says it.</summary>
    private (string Landed, string? Wrong) LandAs(string landing)
    {
        switch (landing)
        {
            case "another tree":
                return (Land(hand: "one\ntwo\nslipped in\n"), "tree is ");
            case "another tip":
                var moved = _m.CommitOn(Target, "raced in", ("raced.txt", "raced\n"));
                return (Land(), $"first parent is {moved[..12]}, not the pinned {_pin[..12]}; ");
            case "a later head" or "an unrelated head":
                _m.Run("switch", "-c", "other", landing == "a later head" ? "ticket" : _m.Base);
                var head = _m.Commit("not reviewed", ("other.txt", "other\n"));
                return (Land(head: "other"), $"second parent is {head}, not the reviewed head {_m.Head}; ");
            case "one parent":
                var single = _m.Run("commit-tree", "-p", _m.Head, "-m", Message, _m.Head + "^{tree}");
                _m.Run("switch", "--detach", single);
                _m.Run("branch", "-f", Target, single);
                _m.CommitOn(Target, "the next landing", ("next.txt", "next\n"));
                return (single, $"first parent is {_m.Head[..12]}, not the pinned {_pin[..12]}; ");
            default:
                return (Land(), null);
        }
    }

    private string Message => $"Merge pull request #7 from acme/tauntphoenix/dyd-1-frame\n\nTarget-Tip: {_pin}\nReview: DYD-9";

    private string Land(string? hand = null, bool byDydo = true, string head = "ticket")
    {
        _m.MergeInto(Target, head, hand);
        if (byDydo)
            _m.Run("commit", "--amend", "-m", Message);
        var landed = _m.Tip;
        _m.Commit("the next landing", ("next.txt", "next\n"));
        return landed;
    }

    /// <param name="lag">How many branch reads after the first still show the pin in a lagging state.</param>
    private void Show(string state, int lag = 2)
    {
        var tip = _m.Tip;
        _m.Serve(tip, _m.Head);
        var stale = Reply(200, BranchAt(_pin));
        _m.GitHub.On("GET", Compare(_m.Head, _pin), Reply(200, """{ "status": "diverged" }"""));
        _m.GitHub.On("GET", Compare(_pin, _m.Head), Reply(200, """{ "status": "diverged" }"""));
        _m.GitHub.On("GET", Compare(_m.Base, _pin), Reply(200, """{ "status": "ahead" }"""));
        if (state is ClosedLagging or OpenLagging)
            _m.GitHub.On("GET", Branch, [.. Enumerable.Repeat(stale, 1 + lag), Reply(200, BranchAt(tip))]);
        if (state == OpenLagging)
            _m.GitHub.On("POST", Merges, Reply(204));
        if (state is Open or OpenLagging)
            return;
        var pull = _m.Scenario.PullJson.DeepClone();
        pull["state"] = "closed";
        pull["merged"] = state != ClosedUnmarked;
        pull["head"]!["sha"] = _m.Head;
        _m.GitHub.On("GET", Pulls, Reply(200, pull));
    }

    [Theory]
    [Trait("Job", "contract: DYD-903 (a landing no branch read shows is unverified, exit 2, after about four seconds of rereads); trap: DYD-3731 2, DYD-3749 B3")]
    [InlineData(ClosedLagging)]
    [InlineData(OpenLagging)]
    public void ALandingNoReadShows_IsUnverified(string state)
    {
        Land(hand: "one\ntwo\nslipped in\n");
        Show(state, lag: 50);

        var (exit, stdout, stderr) = _m.Dydo(_pin, _m.Head);

        Assert.True(exit == 2, $"exit {exit}: {stdout}{stderr}");
        Assert.StartsWith($"error: GitHub says PR #7 ({_m.Head[..12]}) is already merged into {Target}, but {Target} at {_pin[..12]} does not hold it; ", stderr, StringComparison.Ordinal);
        Assert.Contains("what landed is unverified", stderr);
        Assert.Empty(stdout);
        MergeLandingTests.AssertRereads(_m.Scenario.Waits, 3, "pending");
    }

    [Fact]
    [Trait("Job", "contract: DYD-903 (a merged PR whose branch is gone is unverified, exit 2, never nothing merged)")]
    public void AMergedPrWhoseBranchIsGone_IsUnverified()
    {
        Land();
        Show(Closed);
        _m.GitHub.On("GET", Branch, Reply(404, """{ "message": "Branch not found" }"""));

        var (exit, stdout, stderr) = _m.Dydo(_pin, _m.Head);

        Assert.True(exit == 2, $"exit {exit}: {stdout}{stderr}");
        Assert.StartsWith($"error: GitHub says PR #7 ({_m.Head[..12]}) is already merged into {Target}, but {Target} is gone; ", stderr, StringComparison.Ordinal);
    }

    // A local refs/replace entry can show git another commit under the same name; GitHub never sees it.
    [Fact]
    [Trait("Job", "contract: 4.0.0 spec R19 (the landed merge is read as it is, not through a local replace ref)")]
    public void AReplaceRef_DoesNotHideABadLanding()
    {
        _m.Run("branch", "good", Target);
        var good = _m.MergeInto("good", "ticket");
        _m.Run("replace", Land(hand: "one\ntwo\nslipped in\n"), good);
        Show(Closed);

        var (exit, stdout, stderr) = _m.Dydo(_pin, _m.Head);

        Assert.True(exit == 2, $"exit {exit}: {stdout}{stderr}");
        Assert.Contains("but its tree is ", stderr);
    }

    [Theory]
    [Trait("Job", "contract: 4.0.0 spec R19 (a merge that names no PR and records no pin is still held to its automatic tree)")]
    [InlineData(null, 0)]
    [InlineData("one\ntwo\nslipped in\n", 2)]
    public void ALandingDydoDidNotWrite_IsHeldToItsTree(string? hand, int expected)
    {
        Land(hand, byDydo: false);
        Show(Closed);

        var (exit, _, stderr) = _m.Dydo(_pin, _m.Head);

        Assert.True(exit == expected, stderr);
    }

    // The head came in with another PR that was built on it; that PR's own merge was held to its own review.
    [Theory]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (a head another PR's merge brought in is already integrated)")]
    [InlineData(Closed)]
    [InlineData(ClosedUnmarked)]
    [InlineData(Open)]
    public void AHeadAnotherPrBroughtIn_IsAlreadyIntegrated(string state)
    {
        _m.Run("switch", "-c", "stacked", "ticket");
        _m.Commit("stacked work", ("stacked.txt", "stacked\n"));
        _m.MergeInto(Target, "stacked");
        _m.Run("commit", "--amend", "-m", "Merge pull request #8 from acme/stacked");
        Show(state);

        var (exit, _, stderr) = _m.Dydo(_pin, _m.Head);

        Assert.True(exit == 0, stderr);
        Assert.Empty(_m.GitHub.Writes);
    }
}

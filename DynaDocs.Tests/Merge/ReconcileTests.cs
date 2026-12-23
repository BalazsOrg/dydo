namespace DynaDocs.Tests.Merge;

using System.Text.Json.Nodes;
using static FakeGitHub;
using static MergeScenario;

/// <summary>
/// A rerun of <c>dydo merge</c> after its merge landed, on real commits: the merge that brought the head into the target
/// is held to the same pins and automatic tree as when it landed, so a bad landing whose first answer was lost is
/// never reported as success. Nothing is written again.
/// </summary>
[Collection("Integration")]
public sealed class ReconcileTests : IDisposable
{
    private readonly RealMerge _m = new();
    private readonly string _pin;

    public ReconcileTests()
    {
        _m.Diverge();
        _pin = _m.Tip;
    }

    public void Dispose() => _m.Dispose();

    /// <summary>The ticket's merge, recording the pin it was made for, and then the next landing.</summary>
    private string Land(string? hand = null, bool byDydo = true)
    {
        _m.MergeInto(Target, "ticket", hand);
        if (byDydo)
            _m.Run("commit", "--amend", "-m", $"Merge pull request #7\n\nTarget-Tip: {_pin}\nReview: DYD-9");
        var landed = _m.Tip;
        _m.Commit("the next landing", ("next.txt", "next\n"));
        return landed;
    }

    private (int Exit, string Stdout, string Stderr) Rerun(bool closed, string? pin = null)
    {
        var landed = _m.Tip;
        _m.Serve(_pin, _m.Head);
        if (closed)
        {
            var pull = _m.Scenario.PullJson.DeepClone();
            pull["state"] = "closed";
            pull["head"]!["sha"] = _m.Head;
            _m.GitHub.On("GET", Pulls, Reply(200, pull));
            _m.GitHub.On("GET", Branch, Reply(200, BranchAt(landed)));
            _m.GitHub.On("GET", Compare(_m.Head, landed), Reply(200, """{ "status": "ahead" }"""));
        }
        else
        {
            // GitHub's reads lag: the PR still shows open and the branch at the pin until the merge answers 204.
            _m.GitHub.On("GET", Branch, Reply(200, BranchAt(_pin)), Reply(200, BranchAt(_pin)), Reply(200, BranchAt(landed)));
            _m.GitHub.On("POST", Merges, Reply(204));
        }
        return _m.Dydo(pin ?? _pin, _m.Head);
    }

    [Theory]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (a rerun after a good landing is already integrated, exit 0)")]
    [InlineData(true)]
    [InlineData(false)]
    public void AGoodLanding_IsAlreadyIntegrated(bool closed)
    {
        Land();

        var (exit, stdout, stderr) = Rerun(closed);

        Assert.True(exit == 0, stderr);
        Assert.Equal([$"already integrated (no new merge commit): PR #7 ({_m.Head[..12]}) is in {Target}"], Lines(stdout));
    }

    [Theory]
    [Trait("Job", "contract: 4.0.0 spec R19 (a rerun after a landing with another tree exits 2 again, never 0); trap: DYD-3720 B1")]
    [InlineData(true)]
    [InlineData(false)]
    public void ALandingWithAnotherTree_IsStillAnError(bool closed)
    {
        var landed = Land(hand: "one\ntwo\nslipped in\n");

        AssertLandedWrong(Rerun(closed), $"error: PR #7 merged into {Target} as {landed[..12]}, but its tree is ");
    }

    [Theory]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (a rerun after a landing on another tip exits 2 again, naming its first parent); trap: DYD-3720 B1")]
    [InlineData(true)]
    [InlineData(false)]
    public void ALandingOnAnotherTip_IsStillAnError(bool closed)
    {
        var moved = _m.CommitOn(Target, "raced in", ("raced.txt", "raced\n"));
        var landed = Land();

        AssertLandedWrong(Rerun(closed), $"error: PR #7 merged into {Target} as {landed[..12]}, but its first parent is {moved[..12]}, not the pinned {_pin[..12]}; ");
    }

    // A local refs/replace entry can show git another commit under the same name; GitHub never sees it.
    [Fact]
    [Trait("Job", "contract: 4.0.0 spec R19 (the landed merge is read as it is, not through a local replace ref)")]
    public void AReplaceRef_DoesNotHideABadLanding()
    {
        _m.Run("branch", "good", Target);
        var good = _m.MergeInto("good", "ticket");
        var landed = Land(hand: "one\ntwo\nslipped in\n");
        _m.Run("replace", landed, good);

        AssertLandedWrong(Rerun(closed: true), $"error: PR #7 merged into {Target} as {landed[..12]}, but its tree is ");
    }

    // The merge itself moved the tip, so a captain who pins again before the rerun names the new one.
    [Theory]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (a rerun is held to the pin the merge recorded, not to the tip it moved to)")]
    [InlineData(false)]
    [InlineData(true)]
    public void ARerunPinnedAtTheNewTip_IsJudgedByTheRecordedPin(bool raced)
    {
        if (raced)
            _m.CommitOn(Target, "raced in", ("raced.txt", "raced\n"));
        Land();

        var (exit, _, stderr) = Rerun(closed: true, pin: _m.Tip);

        Assert.True(exit == (raced ? 2 : 0), stderr);
    }

    [Theory]
    [Trait("Job", "contract: 4.0.0 spec R19 (a merge that records no pin is still held to its automatic tree)")]
    [InlineData(null, 0)]
    [InlineData("one\ntwo\nslipped in\n", 2)]
    public void ALandingDydoDidNotWrite_IsHeldToItsTree(string? hand, int expected)
    {
        Land(hand, byDydo: false);

        var (exit, _, stderr) = Rerun(closed: true);

        Assert.True(exit == expected, stderr);
    }

    // The head came in with another PR that was built on it; that PR's own merge was held to its own review.
    [Fact]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (a head another PR's merge brought in is already integrated)")]
    public void AHeadAnotherPrBroughtIn_IsAlreadyIntegrated()
    {
        _m.Run("switch", "-c", "stacked", "ticket");
        _m.Commit("stacked work", ("stacked.txt", "stacked\n"));
        _m.MergeInto(Target, "stacked");

        var (exit, _, stderr) = Rerun(closed: true);

        Assert.True(exit == 0, stderr);
    }

    private void AssertLandedWrong((int Exit, string Stdout, string Stderr) run, string error)
    {
        Assert.True(run.Exit == 2, $"a bad landing was not reported: {run}");
        Assert.StartsWith(error, run.Stderr, StringComparison.Ordinal);
        Assert.Contains("the merge landed", run.Stderr);
        Assert.Empty(run.Stdout);
        Assert.All(_m.GitHub.Writes, write => Assert.Equal(Merges, write.Path));
    }
}

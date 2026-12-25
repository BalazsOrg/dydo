namespace DynaDocs.Tests.Merge;

using System.Text.Json.Nodes;
using DynaDocs.Commands;
using Dytest.TestTags;
using static FakeGitHub;
using static MergeScenario;

/// <summary>
/// <c>dydo merge</c> on a head the target holds already, on real commits: a rerun after a lost answer, or after someone
/// else merged. It is success only when the head came in through a merge <c>dydo merge</c> made: the tip its trailer names and
/// the reviewed head as its only parents, and git's automatic tree. However else it came in, and whatever
/// GitHub shows of the PR, the run exits 2, names what it found and what to do, and writes nothing.
/// </summary>
[Collection("Integration")]
public sealed class ReconcileTests : IDisposable
{
    private const string Closed = "closed as merged";
    private const string ClosedLagging = "closed as merged, the branch read lags";
    private const string ClosedUnmarked = "closed, not marked merged";
    private const string Open = "still open";
    private const string OpenNewHead = "still open, at a later head";
    private const string ShownAtTheWrite = "still open, shown by the read before the write";
    private const string ShownOnce = "still open, shown by one read alone";
    private const string ShownAfterThe204 = "still open, shown after a 204";

    private static readonly string[] States = [Closed, ClosedLagging, ClosedUnmarked, Open, OpenNewHead, ShownAtTheWrite, ShownAfterThe204];

    private readonly RealMerge _m = new();
    private readonly string _pin;
    private string? _later;

    public ReconcileTests()
    {
        _m.Diverge();
        _pin = _m.Tip;
    }

    /// <summary>Every way the head can have come in, in every state GitHub can show it, dry run and real, at the old pin and the new tip.</summary>
    public static TheoryData<string, string, bool, bool> EveryState()
    {
        var data = new TheoryData<string, string, bool, bool>();
        foreach (var landing in new[] { "good", "good, its title like a trailer", "good, reverted and picked back", "by GitHub's button", "by GitHub's button, on another tip", "another tree", "another tip", "a later head", "a later head, a GitHub title", "another PR", "a pull into a stale branch", "one parent", "three parents", "a fast-forward" })
        {
            foreach (var state in States)
            {
                data.Add(landing, state, false, false);
                // A dry run writes nothing, so it never reaches the reads around the write; nor does a pin the first read is not at.
                if (state is ShownAtTheWrite or ShownAfterThe204)
                    continue;
                data.Add(landing, state, true, false);
                data.Add(landing, state, false, true);
                data.Add(landing, state, true, true);
            }
        }
        return data;
    }

    public void Dispose() => _m.Dispose();

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a head the target holds is success only by the exact merge, exit 2 by anything else"), Trap("a head that reached the target another way was reported as merged by this command")]
    [Trait("Job", "contract: DYD-903 (a head the target holds is success only by the exact merge, exit 2 by anything else); trap: DYD-3720 B1, DYD-3731, DYD-3749, DYD-3763, DYD-3782, DYD-3791 B1")]
    [MemberData(nameof(EveryState))]
    public void AHeadTheTargetHolds_IsSuccessOnlyByTheExactMerge(string landing, string state, bool dryRun, bool newPin)
    {
        var through = LandAs(landing);
        Show(state, laterHead: landing == "a later head, a GitHub title" ? _later : MergeSha);
        if (IsLater(landing, state))
            through = through.Replace($"of another head, {_later![..12]}, as when a PR stacked on this one lands first", $"of a later head of this PR, {_later[..12]}");

        var (exit, stdout, stderr) = _m.Dydo(newPin ? _m.Tip : _pin, _m.Head, dryRun);

        if (landing.StartsWith("good", StringComparison.Ordinal))
        {
            Assert.True(exit == 0, stderr);
            Assert.Equal([$"already integrated (no new merge commit): PR #7 ({_m.Head[..12]}) is in {Target}"], Lines(stdout));
        }
        else
        {
            Assert.True(exit == 2, $"exit {exit}: {stdout}{stderr}");
            Assert.StartsWith($"error: {Target} already holds {_m.Head[..12]}, the reviewed head of PR #7, {through}; this run merged nothing; ", stderr, StringComparison.Ordinal);
            var left = state is Closed or ClosedLagging or ClosedUnmarked ? "there is nothing left to merge" : "close PR #7 by hand";
            Assert.EndsWith(IsLater(landing, state)
                ? $"rerun with --match-head-commit {_later}, which says how that head landed"
                : $"if that was intended, {left}; otherwise {Compared}", stderr.TrimEnd(), StringComparison.Ordinal);
            Assert.Empty(stdout);
        }
        Assert.Equal(state == ShownAfterThe204 ? 1 : 0, _m.GitHub.Writes.Count());
    }

    private const string Compared = "compare what landed with the reviewed head and get a Review of any difference";

    // The PR's own later head shows by the merge's subject, or by the head GitHub serves for the PR.
    private static bool IsLater(string landing, string state) => landing == "a later head" || landing == "a later head, a GitHub title" && state == OpenNewHead;

    private string Message => $"Merge pull request #7 from acme/tauntphoenix/dyd-1-frame\n\nWidgets\n\nDydo-Merge: dydo 4.0.0\nTarget-Tip: {_pin}\nReview: DYD-9";

    /// <summary>Lands the head this way, then the next PR; how a refusal says the head came in.</summary>
    private string LandAs(string landing)
    {
        if (landing.EndsWith("another tip", StringComparison.Ordinal))
            _m.CommitOn(Target, "raced in", ("raced.txt", "raced\n"));
        string landed;
        var head = _m.Head;
        switch (landing)
        {
            case "a later head" or "a later head, a GitHub title" or "another PR":
                _m.Run("switch", "-c", "other", "ticket");
                head = _m.Commit("not reviewed", ("other.txt", "other\n"));
                _later = head;
                _m.MergeInto(Target, "other");
                landed = Reword(landing switch { "a later head" => Message, "another PR" => "Merge pull request #8 from acme/other", _ => "New feature (#7)" });
                break;
            case "a pull into a stale branch" or "a pull over another PR's merge" or "a pull over a merge by GitHub's button":
                _m.MergeInto(Target, "ticket");
                head = Reword(landing switch
                {
                    "a pull over another PR's merge" => Message.Replace("#7", "#9"),
                    "a pull over a merge by GitHub's button" => "Merge pull request #7 from acme/tauntphoenix/dyd-1-frame\n\nWidgets",
                    _ => Message
                });
                _m.Run("switch", "-c", "stale", _pin);
                _m.Commit("a local commit", ("local.txt", "local\n"));
                landed = Replace(_m.MergeInto("stale", Target));
                break;
            case "one parent":
                landed = Replace(_m.Run("commit-tree", "-p", _m.Head, "-m", Message, _m.Head + "^{tree}"));
                break;
            case "three parents":
                var other = _m.Run("commit-tree", "-p", _m.Base, "-m", "other", _m.Base + "^{tree}");
                landed = Replace(_m.Run("commit-tree", "-p", _pin, "-p", _m.Head, "-p", other, "-m", Message, _m.AutomaticTree()));
                break;
            case "a fast-forward":
                landed = Replace(_m.Head);
                break;
            default:
                landed = _m.MergeInto(Target, "ticket", landing == "another tree" ? "one\ntwo\nslipped in\n" : null);
                landed = Reword(landing switch
                {
                    "by GitHub's button" or "by GitHub's button, on another tip" => "Merge pull request #7 from acme/tauntphoenix/dyd-1-frame\n\nWidgets",
                    "good, its title like a trailer" => Message.Replace("Widgets", $"Target-Tip: {MergeSha}"),
                    _ => Message
                });
                if (landing == "good, reverted and picked back")
                {
                    _m.Run("revert", "--no-edit", "-m", "1", landed);
                    _m.Run("cherry-pick", "-m", "1", landed);
                }
                break;
        }
        _m.CommitOn(Target, "the next landing", ("next.txt", "next\n"));
        return landing switch
        {
            "one parent" or "a fast-forward" => "without a merge",
            "another tree" => $"through merge {landed[..12]}, whose files are not git's automatic merge",
            "another tip" => $"through merge {landed[..12]}, which was made for another tip",
            "three parents" => $"through merge {landed[..12]}, which has 3 parents",
            "by GitHub's button" or "by GitHub's button, on another tip" => $"through merge {landed[..12]}, which dydo merge did not make",
            "a pull into a stale branch" => $"through merge {landed[..12]} of {Target}'s own history, which holds dydo merge's merge {head[..12]} of this PR, as after a git pull into a local branch that was behind",
            _ => $"through merge {landed[..12]} of another head, {head[..12]}, as when a PR stacked on this one lands first"
        };
    }

    private string Reword(string message)
    {
        _m.Run("commit", "--amend", "-m", message);
        return _m.Tip;
    }

    private string Replace(string tip)
    {
        _m.Run("switch", "--detach", tip);
        _m.Run("branch", "-f", Target, tip);
        return tip;
    }

    /// <param name="lag">How many branch reads show the pin before the landing shows.</param>
    /// <param name="laterHead">The PR's head when it is served at a later one.</param>
    private void Show(string state, int lag = 2, string? laterHead = MergeSha)
    {
        var tip = _m.Tip;
        _m.Serve(tip, _m.Head);
        _m.GitHub.On("GET", Compare(_m.Head, _pin), Reply(200, """{ "status": "diverged" }"""));
        _m.GitHub.On("GET", Compare(_pin, _m.Head), Reply(200, """{ "status": "diverged" }"""));
        _m.GitHub.On("GET", Compare(_m.Base, _pin), Reply(200, """{ "status": "ahead" }"""));
        if (state is ClosedLagging or ShownAtTheWrite or ShownAfterThe204)
            _m.GitHub.On("GET", Branch, [.. Enumerable.Repeat(Reply(200, BranchAt(_pin)), state == ShownAtTheWrite ? 1 : lag), Reply(200, BranchAt(tip))]);
        if (state == ShownAfterThe204)
            _m.GitHub.On("POST", Merges, Reply(204));
        if (state is Open or ShownAtTheWrite or ShownAfterThe204)
            return;
        var pull = _m.Scenario.PullJson.DeepClone();
        pull["state"] = state == OpenNewHead ? "open" : "closed";
        pull["merged"] = state is Closed or ClosedLagging;
        pull["head"]!["sha"] = state == OpenNewHead ? laterHead : _m.Head;
        _m.GitHub.On("GET", Pulls, Reply(200, pull));
    }

    // The merge below the pull is this PR's own landing only when it names this PR and dydo merge made it.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Trap("a pull over another PR's merge was said to hold dydo merge's merge of this PR")]
    [Trait("Job", "trap: DYD-4620 (a pull over another PR's merge was said to hold dydo merge's merge of this PR)")]
    [InlineData("a pull over another PR's merge")]
    [InlineData("a pull over a merge by GitHub's button")]
    public void APullOverAMergeThatIsNotThisLanding_IsNotCalledSo(string landing)
    {
        var through = LandAs(landing);
        Show(Open);

        var (exit, _, stderr) = _m.Dydo(_pin, _m.Head);

        Assert.True(exit == 2, $"exit {exit}: {stderr}");
        Assert.StartsWith($"error: {Target} already holds {_m.Head[..12]}, the reviewed head of PR #7, {through}; ", stderr, StringComparison.Ordinal);
    }

    // Where GitHub would fast-forward, a refused ref move is the first sign that something landed.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a landing that shows only after a refused ref move is judged there, never nothing merged"), Trap("a landing that showed late was reported as nothing merged")]
    [Trait("Job", "contract: DYD-903 (a landing that shows only after a refused ref move is judged there, never nothing merged); trap: DYD-3763 B2")]
    [InlineData(null, 0)]
    [InlineData("one\ntwo\nslipped in\n", 2)]
    public void ALandingShownByARefusedRefMove_IsJudged(string? hand, int expected)
    {
        using var merge = new RealMerge();
        merge.CommitOn("ticket", "ticket work", ("ticket.txt", "ticket\n"));
        var pin = merge.Tip;
        merge.MergeInto(Target, "ticket", hand);
        merge.Run("commit", "--amend", "-m", $"Merge pull request #7 from acme/ticket\n\nTarget-Tip: {pin}");
        merge.Serve(pin, merge.Head);
        merge.GitHub.On("GET", Branch, Reply(200, BranchAt(pin)), Reply(200, BranchAt(merge.Tip)));
        merge.GitHub.On("GET", Compare(merge.Head, merge.Tip), Reply(200, """{ "status": "ahead" }"""));
        merge.GitHub.On("GET", Compare(MergeSha, merge.Tip), Reply(404, """{ "message": "Not Found" }"""));
        merge.GitHub.On("POST", "graphql", Reply(200, """{ "data": { "updateRefs": null }, "errors": [ { "message": "A ref update was rejected" } ] }"""));

        var (exit, stdout, stderr) = merge.Dydo(pin, merge.Head);

        Assert.True(exit == expected, $"exit {exit}: {stdout}{stderr}");
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a merge no branch read shows is unverified, exit 2, after about four seconds of rereads"), Trap("a merge no branch showed was reported as done")]
    [Trait("Job", "contract: DYD-903 (a merge no branch read shows is unverified, exit 2, after about four seconds of rereads); trap: DYD-3731 2, DYD-3749 B3")]
    [InlineData(ClosedLagging, "GitHub says PR #7 is merged")]
    [InlineData(ShownAfterThe204, "GitHub answered a moment ago that " + Target + " already holds PR #7")]
    [InlineData(ShownOnce, "GitHub answered a moment ago that " + Target + " already holds PR #7")]
    public void ALandingNoReadShows_IsUnverified(string state, string sign)
    {
        LandAs("another tree");
        Show(state == ShownOnce ? Open : state, lag: 50);
        if (state == ShownOnce)
            _m.GitHub.On("GET", Branch, Reply(200, BranchAt(_m.Tip)), Reply(200, BranchAt(_pin)));

        var (exit, stdout, stderr) = _m.Dydo(_pin, _m.Head);

        Assert.True(exit == 2, $"exit {exit}: {stdout}{stderr}");
        Assert.StartsWith($"error: {sign}, but {Target} at {_pin[..12]} does not hold its reviewed head {_m.Head[..12]}; this run merged nothing; ", stderr, StringComparison.Ordinal);
        Assert.Contains("rerun in a minute", stderr);
        Assert.Contains(Compared, stderr);
        Assert.Empty(stdout);
        MergeLandingTests.AssertRereads(_m.Scenario.Waits, 3, "pending");
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a merged PR whose branch is gone is unverified, exit 2")]
    [Trait("Job", "contract: DYD-903 (a merged PR whose branch is gone is unverified, exit 2)")]
    public void AMergedPrWhoseBranchIsGone_IsUnverified()
    {
        LandAs("good");
        Show(Closed);
        _m.GitHub.On("GET", Branch, Reply(404, """{ "message": "Branch not found" }"""));

        var (exit, stdout, stderr) = _m.Dydo(_pin, _m.Head);

        Assert.True(exit == 2, $"exit {exit}: {stdout}{stderr}");
        Assert.StartsWith($"error: GitHub says PR #7 is merged, but {Target} is gone; ", stderr, StringComparison.Ordinal);
    }

    // The landed tip is not in the checkout and origin is out of reach: the PR did land, so "nothing merged" would be false.
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Trap("a git error on a rerun after a landing said that nothing had merged")]
    [Trait("Job", "trap: DYD-3856 3 (a git error on a rerun after a landing said that nothing had merged)")]
    public void AGitErrorAfterALanding_SpeaksOfThisRunAlone()
    {
        LandAs("good");
        Show(Closed);
        _m.GitHub.On("GET", Branch, Reply(200, BranchAt(MergeSha)));
        _m.GitHub.On("GET", Compare(_m.Head, MergeSha), Reply(200, """{ "status": "ahead" }"""));

        var (exit, _, stderr) = _m.Dydo(_pin, _m.Head);

        Assert.True(exit == 2, $"exit {exit}: {stderr}");
        Assert.StartsWith($"error: could not fetch {MergeSha[..12]} from origin; this run merged nothing: ", stderr, StringComparison.Ordinal);
    }

    // A local refs/replace entry can show git another commit under the same name; GitHub never sees it.
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("the landed merge is read as it is, not through a local replace ref")]
    [Trait("Job", "contract: 4.0.0 spec R19 (the landed merge is read as it is, not through a local replace ref)")]
    public void AReplaceRef_DoesNotHideABadLanding()
    {
        _m.Run("branch", "good", Target);
        var good = _m.MergeInto("good", "ticket");
        LandAs("another tree");
        _m.Run("replace", _m.Run("rev-parse", _m.Tip + "^"), good);
        Show(Closed);

        Assert.Equal(2, _m.Dydo(_pin, _m.Head).Exit);
    }

    // PR numbers are a repository's own, and any text can be in a commit. The separators are named, not written: in a
    // test's name they break the line in dotnet test's own list, so nothing that reads the list can find the test.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("no commit text on the target stops a PR that has not landed"), Trap("a commit message that named the PR passed for its landing")]
    [Trait("Job", "contract: DYD-903 (no commit text on the target stops a PR that has not landed); trap: DYD-3763 B3 and B4")]
    [InlineData("Merge pull request #7 from upstream/topic")]
    [InlineData("Merge pull request #7 from acme/tauntphoenix/dyd-1-frame\n\nDydo-Merge: dydo 4.0.0")]
    [InlineData("fix{U+2028}format")]
    [InlineData("fix{U+0085}format")]
    [InlineData("fix\tthe\ttable")]
    public void AnUnlandedPr_IsNotStoppedByCommitText(string message)
    {
        _m.CommitOn(Target, message.Replace("{U+2028}", "\u2028").Replace("{U+0085}", "\u0085"));

        var (exit, stdout, stderr) = _m.Merge(dryRun: true);

        Assert.True(exit == 0, stderr);
        Assert.StartsWith("would merge", stdout);
    }
}

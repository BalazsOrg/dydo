namespace DynaDocs.Tests.Merge;

using System.Text.Json.Nodes;
using DynaDocs.Services.Merge;
using DynaDocs.Utils;
using Dytest.TestTags;
using static FakeGitHub;
using static MergeScenario;

/// <summary>
/// The merge itself on GitHub's <c>POST /merges</c> path, where the pin is not an ancestor of the SHA
/// (dydo/reference/dydo-commands-delivery.md, "Then it merges", the output and the exit codes;
/// DR 061 §3 and Consequences): it names the validated base and the SHA, re-reads the ref just before,
/// checks the first parent after, and prints the captain's merge receipt.
/// </summary>
[Collection("Integration")]
public sealed class MergeLandingTests : IDisposable
{
    private const string Receipt = "merged PR #7 (0123456789ab) into feature/x at 111111111111 as 333333333333; PR marked merged: ";
    private const string AlreadyIntegrated = "already integrated (no new merge commit): PR #7 (0123456789ab) is in feature/x";

    private readonly MergeScenario _s = new();

    public void Dispose() => _s.Dispose();

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("POST merges names the validated base and the SHA, after re-reading the ref; the receipt names the pin")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (POST merges names the validated base and the SHA, after re-reading the ref; the receipt names the pin)")]
    public void AReviewedGreenPr_LandsOnceOnItsFeatureBase()
    {
        var (exit, stdout, stderr) = _s.Merge();

        Assert.True(exit == 0, stderr);
        Assert.Equal([Receipt + "yes"], Lines(stdout));
        var post = Assert.Single(_s.GitHub.Writes);
        Assert.Equal(("POST", Merges, Target, Sha), (post.Method, post.Path, post.Body!["base"]!.GetValue<string>(), post.Body["head"]!.GetValue<string>()));
        var calls = _s.GitHub.Calls.Select(call => $"{call.Method} {call.Path}").ToList();
        Assert.Equal(2, calls.Count(call => call == $"GET {Branch}"));
        Assert.Equal(calls.IndexOf($"POST {Merges}") - 1, calls.LastIndexOf($"GET {Branch}"));
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("the commit message: title line, PR title, and the Dydo-Merge, Reviewed-Candidate, Target-Tip and Review trailers")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (the commit message: title line, PR title, and the Dydo-Merge, Reviewed-Candidate, Target-Tip and Review trailers)")]
    public void TheMergeCommitMessage_CarriesTheTrailers()
    {
        _s.Merge();

        var message = Assert.Single(_s.GitHub.Writes).Body!["commit_message"]!.GetValue<string>();
        Assert.Equal($"Merge pull request #7 from acme/tauntphoenix/dyd-1-frame\n\nWidgets get a frame\n\nDydo-Merge: dydo {DydoVersion.Build}\n"
            + $"Reviewed-Candidate: {Sha}\nTarget-Tip: {Tip}\nReview: DYD-9 {FakeReviews.CommentUrl}", message);
    }

    // Two builds can share a version: the installed 3.6.0 and a later build of the branch both said "dydo 3.6.0".
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("the Dydo-Merge trailer names the build that ran: version, the assembly's own id and its source commit")]
    [Trait("Job", "contract: DYD-903 (the Dydo-Merge trailer names the build that ran: version, the assembly's own id and its source commit)")]
    public void TheTrailer_NamesTheBuildThatRan()
    {
        _s.Merge();

        var trailer = Assert.Single(_s.GitHub.Writes).Body!["commit_message"]!.GetValue<string>().Split('\n').Single(line => line.StartsWith("Dydo-Merge: ", StringComparison.Ordinal));
        var build = typeof(DydoVersion).Assembly.ManifestModule.ModuleVersionId;
        Assert.NotEqual(Guid.Empty, build);
        Assert.Matches($"^Dydo-Merge: dydo {System.Text.RegularExpressions.Regex.Escape(DydoVersion.Current)}; build {build}; commit [0-9a-f]{{40}}$", trailer);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("the ref read again just before the POST refuses when it left the pin"), Trap("a target that moved after the checks still got the merge")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (the ref read again just before the POST refuses when it left the pin); trap: DYD-523")]
    public void ATipThatMovedBeforeThePost_IsRefused_AndNothingMerges()
    {
        _s.GitHub.On("GET", Branch, Reply(200, _s.BranchJson), Reply(200, BranchAt(Moved)));

        var (exit, _, stderr) = _s.Merge();

        Assert.Equal(1, exit);
        Assert.Equal(["refused: feature/x is at 777777777777, not the pinned 111111111111; nothing merged - re-pin the target and re-contract"], Lines(stderr));
        Assert.Empty(_s.GitHub.Writes);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a conflict, 409, is refused for the change's own captain; nothing merges")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (a conflict, 409, is refused for the change's own captain; nothing merges)")]
    public void AConflict_IsRefusedForTheChangesCaptain()
    {
        _s.GitHub.On("POST", Merges, Reply(409, """{ "message": "Merge conflict" }"""));

        var (exit, stdout, stderr) = _s.Merge();

        Assert.Equal(1, exit);
        Assert.Equal(["refused: 0123456789ab conflicts with feature/x; the change's own captain resolves it on its branch, and the resolution gets a new Review"],
            Lines(stderr));
        Assert.Empty(stdout);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a base gone when the merge arrives, 404, is refused; nothing merges")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (a base gone when the merge arrives, 404, is refused; nothing merges)")]
    public void ABaseGoneWhenTheMergeArrives_IsRefused()
    {
        _s.GitHub.On("POST", Merges, Reply(404, """{ "message": "Base does not exist" }"""));

        var (exit, stdout, stderr) = _s.Merge();

        Assert.Equal(1, exit);
        Assert.Equal(["refused: feature/x moved or no longer exists on acme/widgets; nothing merged - rerun"], Lines(stderr));
        Assert.Empty(stdout);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("an unexpected GitHub answer such as a 403, 422 or ruleset rejection is a tool error with GitHub's message")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (an unexpected GitHub answer such as a 403, 422 or ruleset rejection is a tool error with GitHub's message)")]
    [InlineData(403, "Resource not accessible by integration")]
    [InlineData(422, "Validation Failed")]
    [InlineData(422, "Repository rule violations found")]
    public void AnUnexpectedMergeAnswer_IsAToolError(int status, string message)
    {
        _s.GitHub.On("POST", Merges, Reply(status, new JsonObject { ["message"] = message }));

        var (exit, _, stderr) = _s.Merge();

        Assert.Equal(2, exit);
        Assert.Equal([$"error: GitHub refused the merge of PR #7: {message} (HTTP {status})"], Lines(stderr));
    }

    // GitHub may have merged before the answer was lost.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Trap("a merge whose answer was lost was reported as refused by GitHub")]
    [Trait("Job", "trap: DYD-3856 1 (a merge whose answer was lost was reported as refused by GitHub)")]
    [InlineData(0, "network down")]
    [InlineData(502, "Bad Gateway (HTTP 502)")]
    [InlineData(201, "GitHub answered HTTP 201, but gh ended with an error: unexpected EOF")]
    [InlineData(200, "HTTP 200")]
    public void ALostMergeAnswer_SaysTheMergeMayHaveLanded(int status, string reason)
    {
        _s.GitHub.On("POST", Merges, status switch
        {
            201 => Gh(201, """{ "sha": "3333""", exit: 1, error: "unexpected EOF"),
            200 => Gh(200, "{}"),
            _ => Reply(status, new JsonObject { ["message"] = "Bad Gateway" })
        });

        var (exit, _, stderr) = _s.Merge();

        Assert.Equal(2, exit);
        Assert.Equal([$"error: GitHub gave no clear answer to the merge of PR #7: {reason}; it may have landed - rerun, which says whether it did"], Lines(stderr));
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a SHA already in the base is already integrated, exit 0")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (a SHA already in the base is already integrated, exit 0)")]
    public void AShaAlreadyInTheBase_IsAlreadyIntegrated()
    {
        _s.GitHub.On("POST", Merges, Gh(204, ""));
        _s.GitHub.On("GET", Compare(Sha, Tip), Reply(200, """{ "status": "diverged" }"""), Reply(200, """{ "status": "ahead" }"""));

        var (exit, stdout, stderr) = _s.Merge();

        Assert.True(exit == 0, stderr);
        Assert.Equal([AlreadyIntegrated], Lines(stdout));
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a rerun after a lost answer is safe: exit 0, no second merge")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (a rerun after a lost answer is safe: exit 0, no second merge)")]
    [InlineData("closed and integrated")]
    [InlineData("still shows open, GitHub answers 204")]
    public void ARerunAfterALostMergeAnswer_IsAlreadyIntegrated(string rerun)
    {
        var absent = Reply(200, """{ "status": "diverged" }""");
        var present = Reply(200, """{ "status": "ahead" }""");
        _s.GitHub.On("GET", Compare(Sha, Tip), rerun == "closed and integrated" ? [absent, present] : [absent, absent, present]);
        if (rerun == "closed and integrated")
        {
            _s.GitHub.On("POST", Merges, Reply(0));
        }
        else
        {
            _s.GitHub.On("GET", Pulls, Reply(200, _s.PullJson));
            _s.GitHub.On("POST", Merges, Reply(0), Reply(204));
        }

        var lost = _s.Merge();
        var again = _s.Merge();

        Assert.Equal(2, lost.Exit);
        Assert.Equal((0, AlreadyIntegrated), (again.Exit, Lines(again.Stdout).Single()));
        Assert.Equal(rerun == "closed and integrated" ? 1 : 2, _s.GitHub.Writes.Count());
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a merge that landed on another tip exits 2 naming the merge, its first parent and the pin")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (a merge that landed on another tip exits 2 naming the merge, its first parent and the pin)")]
    [InlineData("moved", "first parent is 777777777777, not the pinned 111111111111")]
    [InlineData("no parents", "first parent is unnamed, not the pinned 111111111111")]
    [InlineData("unreadable", "parents could not be read")]
    public void AMergeWhoseFirstParentIsNotThePin_ExitsTwo(string parents, string named)
    {
        var commit = MergeCommitJson(Moved);
        if (parents == "no parents")
            commit["parents"] = new JsonArray();
        _s.GitHub.On("GET", MergeCommit, parents == "unreadable" ? Reply(404, """{ "message": "Not Found" }""") : Reply(200, commit));

        var (exit, stdout, stderr) = _s.Merge();

        Assert.Equal(2, exit);
        Assert.StartsWith("error: PR #7 merged into feature/x as 333333333333, but its ", stderr, StringComparison.Ordinal);
        Assert.Contains(named, stderr);
        Assert.Contains("the merge landed and its actual parents need merge review", stderr);
        Assert.Empty(stdout);
    }

    // GitHub marks a PR merged asynchronously (DYD-535): after a successful write the receipt never says no.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("PR marked merged: yes, pending after about four seconds of rereads, or unverified; never no"), Trap("a merge GitHub had not marked yet was reported as not merged")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (PR marked merged: yes, pending after about four seconds of rereads, or unverified; never no); trap: DYD-535")]
    [InlineData("marked at once", "yes", 0)]
    [InlineData("marked on the third reread", "yes", 2)]
    [InlineData("never marked", "pending", 3)]
    [InlineData("reread fails", "unverified", 0)]
    [InlineData("reread fails after not yet", "unverified", 1)]
    public void AfterALanding_TheReceiptSaysWhatGitHubShows(string rereads, string marked, int pauses)
    {
        ArrangeRereads(_s, rereads);

        var (exit, stdout, stderr) = _s.Merge();

        Assert.True(exit == 0, stderr);
        Assert.Equal([Receipt + marked], Lines(stdout));
        AssertRereads(_s.Waits, pauses, marked);
        AssertLandedOnce();
    }

    /// <summary>What GitHub answers when the PR is read again after the merge, by the row's name for it.</summary>
    internal static void ArrangeRereads(MergeScenario scenario, string rereads)
    {
        var open = Reply(200, scenario.PullJson);
        switch (rereads)
        {
            case "marked on the third reread":
                scenario.GitHub.On("GET", Pulls, open, open, open, Reply(200, MergedPull()));
                break;
            case "never marked":
                scenario.GitHub.On("GET", Pulls, open);
                break;
            case "reread fails":
                scenario.GitHub.On("GET", Pulls, open, Reply(0));
                break;
            case "reread fails after not yet":
                scenario.GitHub.On("GET", Pulls, open, open, Reply(502, """{ "message": "Bad Gateway" }"""));
                break;
        }
    }

    /// <summary>
    /// The pauses before each reread: <paramref name="pauses"/> real ones, and rereads that ran out took
    /// about four seconds in all (delivery: "rereads a few times over about four seconds").
    /// </summary>
    internal static void AssertRereads(IReadOnlyList<TimeSpan> waits, int pauses, string marked)
    {
        Assert.Equal(pauses, waits.Count);
        Assert.All(waits, wait => Assert.True(wait >= TimeSpan.FromMilliseconds(500), $"a pause of {wait}"));
        var total = waits.Sum(wait => wait.TotalSeconds);
        if (marked == "pending")
            Assert.InRange(total, 3.5, 4.5);
        else
            Assert.InRange(total, 0, 4.5);
    }

    private void AssertLandedOnce()
    {
        var post = Assert.Single(_s.GitHub.Writes);
        Assert.Equal(("POST", Merges), (post.Method, post.Path));
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a warning line follows when the default branch changed during the run")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (a warning line follows when the default branch changed during the run)")]
    public void ADefaultBranchSwitchedDuringTheRun_IsWarned()
    {
        _s.GitHub.On("GET", Repo,
            Reply(200, """{ "full_name": "acme/widgets", "default_branch": "master" }"""),
            Reply(200, """{ "full_name": "acme/widgets", "default_branch": "feature/x" }"""));

        var (exit, stdout, stderr) = _s.Merge();

        Assert.True(exit == 0, stderr);
        Assert.Equal([Receipt + "yes", "warning: acme/widgets's default branch changed during the run, from master to feature/x"], Lines(stdout));
    }
}

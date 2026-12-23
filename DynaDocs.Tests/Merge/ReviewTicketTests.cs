namespace DynaDocs.Tests.Merge;

using System.Net;
using System.Text.Json.Nodes;
using static MergeScenario;

/// <summary>
/// The PASS is the Review ticket's, not the PR text's (4.0.0 spec R17): the PR's line names its Review, and
/// <c>dydo merge</c> reads that ticket from Linear and needs it Done, holding the same PASS for the same commit and no
/// FAIL. Whatever it cannot read refuses, in a dry run and a real one, and nothing is written.
/// </summary>
[Collection("Integration")]
public sealed class ReviewTicketTests : IDisposable
{
    private const string Commit = "0123456789ab";

    private readonly MergeScenario _s = new();

    public void Dispose() => _s.Dispose();

    private string AssertRefused(string refusal)
    {
        // Refused twice, the PR is still open the second time.
        _s.GitHub.On("GET", Pulls, FakeGitHub.Reply(200, _s.PullJson));
        var dry = _s.Merge(dryRun: true);
        Assert.True(dry.Exit == 1, $"the dry run was not refused: {dry}");
        var real = _s.Merge();

        Assert.Equal(1, real.Exit);
        Assert.StartsWith("refused: " + refusal, real.Stderr, StringComparison.Ordinal);
        Assert.Equal(real.Stderr, dry.Stderr);
        Assert.Empty(dry.Stdout + real.Stdout);
        Assert.Empty(_s.GitHub.Writes);
        return real.Stderr;
    }

    [Theory]
    [Trait("Job", "contract: 4.0.0 spec R17 (a finished Review holding the PR's PASS merges, and the trailer references that verdict)")]
    [InlineData("DYD-9")]
    [InlineData("https://linear.app/acme/issue/DYD-9")]
    [InlineData("https://linear.app/acme/issue/DYD-9/review-dyd-1-at-0123")]
    [InlineData("[DYD-9](https://linear.app/acme/issue/DYD-9)")]
    [InlineData("dyd-9")]
    [InlineData("DYD-9.")]
    [InlineData("<https://linear.app/acme/issue/DYD-9>")]
    [InlineData("https://linear.app/acme/issue/DYD-9/review-dyd-1#comment-93314733")]
    [InlineData("[https://linear.app/acme/issue/DYD-9](<https://linear.app/acme/issue/DYD-9>)")]
    public void AFinishedReviewHoldingThePass_Merges(string link)
    {
        _s.PullJson["body"] = Body($"PASS - rubric/type: code; candidate {Sha}; base {ReviewBase}; review {link}");

        var (exit, _, stderr) = _s.Merge();

        Assert.True(exit == 0, stderr);
        var call = Assert.Single(_s.Reviews.Calls);
        Assert.Equal((FakeReviews.ApiKey, "DYD-9"), (call.Authorization, call.Variables["id"]!.GetValue<string>()));
        Assert.EndsWith($"\nReview: DYD-9 {FakeReviews.CommentUrl}", Assert.Single(_s.GitHub.Writes).Body!["commit_message"]!.GetValue<string>());
    }

    [Theory]
    [Trait("Job", "contract: 4.0.0 spec R17 (a PASS line that does not name one Review ticket is refused, naming the form)")]
    [InlineData("")]
    [InlineData("; review pending")]
    [InlineData("; reviewer/model: r, DYD-9")]
    [InlineData("; review [DYD-9](https://linear.app/acme/issue/DYD-8)")]
    [InlineData("; review [dyd-8](https://linear.app/acme/issue/DYD-9)")]
    [InlineData("; review [_dyd-8_](https://linear.app/acme/issue/DYD-9)")]
    [InlineData("; review DYD-9, after round 2")]
    [InlineData("; review https://example.com/issue/DYD-9")]
    [InlineData("; review DYD-9; review DYD-8")]
    [InlineData("; review DYD-9; review pending")]
    public void APassNamingNoSingleReview_IsRefused(string field)
    {
        _s.PullJson["body"] = Body($"PASS - rubric/type: code; candidate {Sha}; base {ReviewBase}{field}");

        Assert.Contains("; review <Review ticket link>", AssertRefused($"the PASS for {Commit} does not name one Review ticket"));
        Assert.Empty(_s.Reviews.Calls);
    }

    [Theory]
    [Trait("Job", "contract: 4.0.0 spec R17 (a Review that is not Done is refused)")]
    [InlineData("In Progress", "started")]
    [InlineData("Todo", "unstarted")]
    [InlineData("Canceled", "canceled")]
    [InlineData("Duplicate", "duplicate")]
    public void AReviewThatIsNotDone_IsRefused(string name, string type)
    {
        _s.Reviews.State = new JsonObject { ["name"] = name, ["type"] = type };

        AssertRefused($"Review DYD-9 is {name}, not Done");
    }

    [Theory]
    [Trait("Job", "contract: 4.0.0 spec R17 (a finished ticket that is not a Review holds no verdict)")]
    [InlineData("Bug", "Type")]
    [InlineData("Review", null)]
    [InlineData("Review", "Scope")]
    public void ATicketThatIsNotAReview_IsRefused(string label, string? group)
    {
        _s.Reviews.Labels = [FakeReviews.Label(label, group)];

        AssertRefused("DYD-9 is not a Review ticket");
    }

    [Fact]
    [Trait("Job", "contract: 4.0.0 spec R17 (a deleted Review is refused)")]
    public void ADeletedReview_IsRefused()
    {
        _s.Reviews.Trashed = true;

        AssertRefused("Review DYD-9 is deleted");
    }

    [Theory]
    [Trait("Job", "contract: 4.0.0 spec R17 (the PR's PASS must be the Review's own: same commit, rubric and base)")]
    [InlineData("no verdict", "Looks good.", "Review DYD-9 holds no PASS for " + Commit)]
    [InlineData("a quoted PASS", "> PASS - rubric/type: code; candidate " + Sha + "; base " + ReviewBase, "Review DYD-9 holds no PASS for " + Commit)]
    [InlineData("another commit", "PASS - rubric/type: code; candidate " + Moved + "; base " + ReviewBase, "Review DYD-9 holds no PASS for " + Commit)]
    [InlineData("another rubric", "PASS - rubric/type: docs; candidate " + Sha + "; base " + ReviewBase, "Review DYD-9's PASS for " + Commit + " differs from the PR's")]
    [InlineData("another base", "PASS - rubric/type: code; candidate " + Sha + "; base " + Stale, "Review DYD-9's PASS for " + Commit + " differs from the PR's")]
    [InlineData("no base", "PASS - rubric/type: code; candidate " + Sha, "Review DYD-9's PASS for " + Commit + " differs from the PR's")]
    [InlineData("a copied verdict", "PASS - rubric/type: code; candidate " + Sha + "; base " + ReviewBase + "; review DYD-8", "Review DYD-9's PASS for " + Commit + " differs from the PR's: the Review says rubric code, base 222222222222, review DYD-8")]
    [InlineData("two Reviews", "PASS - rubric/type: code; candidate " + Sha + "; base " + ReviewBase + "; review DYD-9, DYD-8", "Review DYD-9's PASS for " + Commit + " differs from the PR's")]
    [InlineData("a second review field", "PASS - rubric/type: code; candidate " + Sha + "; base " + ReviewBase + "; review DYD-9; review DYD-8", "Review DYD-9's PASS for " + Commit + " differs from the PR's")]
    [InlineData("a second review field with a colon", "PASS - rubric/type: code; candidate " + Sha + "; base " + ReviewBase + "; review DYD-9; Review:DYD-8", "Review DYD-9's PASS for " + Commit + " differs from the PR's")]
    [InlineData("a lower-case link", "PASS - rubric/type: code; candidate " + Sha + "; base " + ReviewBase + "; review https://linear.app/acme/issue/dyd-8", "Review DYD-9's PASS for " + Commit + " differs from the PR's")]
    [InlineData("a link whose text says otherwise", "PASS - rubric/type: code; candidate " + Sha + "; base " + ReviewBase + "; review [DYD-9](https://linear.app/acme/issue/dyd-8/review)", "Review DYD-9's PASS for " + Commit + " differs from the PR's")]
    [InlineData("lower-case text over another link", "PASS - rubric/type: code; candidate " + Sha + "; base " + ReviewBase + "; review [dyd-8](https://linear.app/acme/issue/DYD-9)", "Review DYD-9's PASS for " + Commit + " differs from the PR's")]
    [InlineData("emphasis over another link", "PASS - rubric/type: code; candidate " + Sha + "; base " + ReviewBase + "; review [_dyd-8_](https://linear.app/acme/issue/DYD-9)", "Review DYD-9's PASS for " + Commit + " differs from the PR's")]
    [InlineData("bold text over the link", "PASS - rubric/type: code; candidate " + Sha + "; base " + ReviewBase + "; review [**DYD-9**](https://linear.app/acme/issue/DYD-9)", "Review DYD-9's PASS for " + Commit + " differs from the PR's")]
    [InlineData("words around the key", "PASS - rubric/type: code; candidate " + Sha + "; base " + ReviewBase + "; review DYD-9 as agreed", "Review DYD-9's PASS for " + Commit + " differs from the PR's")]
    [InlineData("another site", "PASS - rubric/type: code; candidate " + Sha + "; base " + ReviewBase + "; review https://example.com/issue/DYD-9", "Review DYD-9's PASS for " + Commit + " differs from the PR's")]
    [InlineData("a field that names no ticket", "PASS - rubric/type: code; candidate " + Sha + "; base " + ReviewBase + "; review pending", "Review DYD-9's PASS for " + Commit + " differs from the PR's")]
    [InlineData("an empty field", "PASS - rubric/type: code; candidate " + Sha + "; base " + ReviewBase + "; review", "Review DYD-9's PASS for " + Commit + " differs from the PR's")]
    public void APassTheReviewDoesNotHold_IsRefused(string what, string comment, string refusal)
    {
        _s.Reviews.Pages = [["Started.", comment]];

        var stderr = AssertRefused(refusal);
        Assert.Equal(what == "another commit", stderr.Contains("found PASS for 777777777777"));
    }

    // The single-family reviews of 23 December (DYD-3797, DYD-3806) set the whole line as code.
    [Theory]
    [Trait("Job", "contract: 4.0.0 spec R17 (a verdict line set as code counts as the line it is); trap: PRs 541 and 542 refused")]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void AVerdictSetAsCode_Counts(bool onTheTicket, bool inThePr)
    {
        var line = $"PASS - rubric/type: code; candidate {Sha}; base {ReviewBase}; review https://linear.app/acme/issue/DYD-9";
        _s.PullJson["body"] = Body(inThePr ? $"`{line}`" : line);
        _s.Reviews.Pages = [["## Verdict: PASS\n\n" + (onTheTicket ? $"`{line}`" : line) + "\n\nNo blockers."]];

        var (exit, _, stderr) = _s.Merge();

        Assert.True(exit == 0, stderr);
    }

    [Theory]
    [Trait("Job", "contract: 4.0.0 spec R17 (a FAIL set as code refuses like any other)")]
    [InlineData("`{0}`")]
    [InlineData("`{0}")]
    public void AFailSetAsCode_Refuses(string form)
    {
        _s.Reviews.Pages = [[PassLine(), string.Format(form, $"FAIL - rubric/type: code; candidate {Sha}; base {ReviewBase}")]];

        AssertRefused($"Review DYD-9 also holds a FAIL for {Commit}");
    }

    [Theory]
    [Trait("Job", "contract: 4.0.0 spec R17 (a line that names two commits or two bases passes neither, and fails each)")]
    [InlineData("PASS", "candidate " + Sha + "; candidate " + Moved + "; base " + ReviewBase, "holds no PASS for")]
    [InlineData("PASS", "candidate " + Moved + "; candidate " + Sha + "; base " + ReviewBase, "holds no PASS for")]
    [InlineData("PASS", "candidate " + Sha + "; base " + ReviewBase + "; base " + Stale, "holds no PASS for")]
    [InlineData("FAIL", "candidate " + Moved + "; candidate " + Sha + "; base " + ReviewBase, "also holds a FAIL for")]
    public void ALineThatContradictsItself_IsHeldAgainstTheMerge(string verdict, string fields, string refusal)
    {
        var line = $"{verdict} - rubric/type: code; {fields}; review DYD-9";
        _s.Reviews.Pages = [[verdict == "FAIL" ? PassLine() : "Started.", line]];
        AssertRefused($"Review DYD-9 {refusal} {Commit}");

        _s.PullJson["body"] = verdict == "FAIL" ? Body(PassLine(), line) : Body(line);
        _s.Reviews.Pages = [[PassLine()]];
        AssertRefused(verdict == "FAIL" ? $"the review section also holds a FAIL for {Commit}" : $"PR #7's Independent review holds no PASS for candidate {Commit}");
    }

    // skills/roles/officers/ticket-captain/resources/review.md gives the comment's line without its own key.
    [Theory]
    [Trait("Job", "contract: 4.0.0 spec R17 (the Review's own line may leave out its key, or name it in any form)")]
    [InlineData("")]
    [InlineData("; review [DYD-9](https://linear.app/acme/issue/DYD-9/review-dyd-1)")]
    [InlineData("; review [https://linear.app/acme/issue/DYD-9](<https://linear.app/acme/issue/DYD-9>)")]
    [InlineData("; review https://linear.app/acme/issue/dyd-9/review-dyd-1498-at-7b21e8de")]
    [InlineData("; reviewer/model: r; review: DYD-9")]
    public void TheReviewsOwnLine_NeedNotNameItself(string field)
    {
        _s.Reviews.Pages = [[$"PASS - rubric/type: code; candidate {Sha}; base {ReviewBase}{field}"]];

        var (exit, _, stderr) = _s.Merge();

        Assert.True(exit == 0, stderr);
    }

    [Theory]
    [Trait("Job", "contract: DYD-903 (a Linear answer whose fields are of another kind than asked for refuses the merge); trap: DYD-3737 4")]
    [InlineData("trashed", "\"true\"")]
    [InlineData("trashed", "1")]
    [InlineData("state", "\"completed\"")]
    [InlineData("labels", "[]")]
    [InlineData("labels", """{ "nodes": [ { "name": "Review", "parent": { "name": "Type" } }, 42 ] }""")]
    [InlineData("labels", """{ "nodes": [ { "name": "Review", "parent": { "name": "Type" } }, { "name": "x", "parent": "Type" } ] }""")]
    [InlineData("labels", """{ "nodes": [ { "name": "Review", "parent": { "name": "Type" } }, { "name": null, "parent": null } ] }""")]
    [InlineData("identifier", "null")]
    [InlineData("comments", """{ "nodes": [ { "url": "u", "body": 1 } ], "pageInfo": { "hasNextPage": false } }""")]
    [InlineData("comments", """{ "nodes": [], "pageInfo": { "hasNextPage": "no" } }""")]
    [InlineData("comments", """{ "nodes": [], "pageInfo": { "hasNextPage": true, "endCursor": null } }""")]
    [InlineData("comments", """{ "nodes": [], "pageInfo": { "hasNextPage": true, "endCursor": "same" } }""")]
    [InlineData("pageInfo", """{ "hasNextPage": false, "endCursor": 42 }""")]
    [InlineData("pageInfo", """{ "hasNextPage": false }""")]
    [InlineData("pageInfo", "[]")]
    public void AnAnswerOfAnotherShape_RefusesTheMerge(string field, string value)
    {
        _s.Reviews.Broken = (field, value);

        AssertRefused("could not read Review DYD-9 from Linear: its answer is incomplete");
    }

    [Theory]
    [Trait("Job", "contract: DYD-903 (every page of the ticket is read whole: a later one of another shape, or of a ticket changed meanwhile, refuses); trap: DYD-3750 4")]
    [InlineData("trashed", "\"true\"")]
    [InlineData("trashed", "true")]
    [InlineData("state", """{ "name": "In Progress", "type": "started" }""")]
    public void AFirstPageUnlikeTheLast_RefusesTheMerge(string field, string value)
    {
        _s.Reviews.Pages = [[PassLine()], ["Thanks."]];
        _s.Reviews.Broken = (field, value);
        _s.Reviews.BrokenPage = 0;

        AssertRefused("could not read Review DYD-9 from Linear: ");
    }

    [Fact]
    [Trait("Job", "contract: DYD-903 (Linear leaves the deletion flag null on a ticket never deleted)")]
    public void ANullDeletionFlag_IsNotDeleted() => AssertMergesWith("trashed", "null");

    [Theory]
    [Trait("Job", "contract: DYD-903 (a page that says more follow must name a new one, or the read stops there); trap: DYD-3783 2")]
    [InlineData("null")]
    [InlineData("\"1\"")]
    [InlineData("\"0\"")]
    public void AMiddlePageThatNamesNoNewPage_StopsTheRead(string cursor)
    {
        _s.Reviews.Pages = [[PassLine()], ["Thanks."], ["Last."]];
        _s.Reviews.BrokenPage = 1;
        _s.Reviews.Broken = ("pageInfo", $$"""{ "hasNextPage": true, "endCursor": {{cursor}} }""");

        AssertRefused("could not read Review DYD-9 from Linear: its answer is incomplete");
        Assert.InRange(_s.Reviews.Calls.Count, 2, 6);
    }

    [Fact]
    [Trait("Job", "contract: DYD-903 (Linear gives no cursor after the last page)")]
    public void ANullLastCursor_IsTheEnd() => AssertMergesWith("pageInfo", """{ "hasNextPage": false, "endCursor": null }""");

    private void AssertMergesWith(string field, string value)
    {
        _s.Reviews.Broken = (field, value);

        var (exit, _, stderr) = _s.Merge();

        Assert.True(exit == 0, stderr);
    }

    [Theory]
    [Trait("Job", "contract: 4.0.0 spec R17 (a FAIL for the commit on the Review refuses, whatever page it is on and whatever the PR shows)")]
    [InlineData(false)]
    [InlineData(true)]
    public void AFailOnTheReview_Refuses(bool onALaterPage)
    {
        var fail = $"FAIL - rubric/type: code; candidate {Sha}; base {ReviewBase}. One blocker.";
        _s.Reviews.Pages = onALaterPage ? [[PassLine()], [fail]] : [[PassLine(), fail]];

        AssertRefused($"Review DYD-9 also holds a FAIL for {Commit}");
    }

    [Fact]
    [Trait("Job", "contract: 4.0.0 spec R17 (every PASS line for the commit must hold on the Review it names)")]
    public void ASecondPassTheReviewLacks_IsRefused()
    {
        _s.PullJson["body"] = Body(PassLine(), PassLine(rubric: "docs"));
        _s.Reviews.Pages = [[PassLine()]];

        AssertRefused($"Review DYD-9's PASS for {Commit} differs from the PR's");
    }

    [Theory]
    [Trait("Job", "contract: DYD-903 (with no LINEAR_API_KEY the Review cannot be read, and the merge is refused before any request)")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void WithoutALinearKey_TheMergeIsRefused(string? key)
    {
        _s.Reviews.Configured = key;

        Assert.Contains("nothing merged", AssertRefused("LINEAR_API_KEY is not set, so Review DYD-9 cannot be read"));
        Assert.Empty(_s.Reviews.Calls);
    }

    [Theory]
    [Trait("Job", "contract: DYD-903 (a Linear that cannot be reached or gives no ticket refuses the merge, with its reason, and never prints the key)")]
    [InlineData("unreachable", "Could not reach Linear")]
    [InlineData("timeout", "did not answer in time")]
    [InlineData("bad key", "Linear rejected LINEAR_API_KEY")]
    [InlineData("rate limit", "rate limit")]
    [InlineData("server error", "HTTP 502")]
    [InlineData("no such ticket", "Entity not found")]
    [InlineData("null ticket", "no such ticket")]
    [InlineData("half an answer", "incomplete")]
    [InlineData("not json", "without data")]
    public void ALinearThatGivesNoTicket_RefusesTheMerge(string what, string reason)
    {
        _s.Reviews.Instead = () => what switch
        {
            "unreachable" => throw new HttpRequestException("Connection refused"),
            "timeout" => throw new TaskCanceledException("timed out"),
            "bad key" => FakeReviews.Reply(HttpStatusCode.Unauthorized, """{ "errors": [ { "message": "Authentication required", "extensions": { "type": "authentication error" } } ] }"""),
            "rate limit" => FakeReviews.Reply(HttpStatusCode.TooManyRequests, "{}"),
            "server error" => FakeReviews.Reply(HttpStatusCode.BadGateway, "{}"),
            "no such ticket" => FakeReviews.Reply(HttpStatusCode.OK, """{ "errors": [ { "message": "Entity not found: Issue" } ] }"""),
            "null ticket" => FakeReviews.Reply(HttpStatusCode.OK, """{ "data": { "issue": null } }"""),
            "half an answer" => FakeReviews.Reply(HttpStatusCode.OK, """{ "data": { "issue": { "identifier": "DYD-9", "state": { "name": "Done", "type": "completed" } } } }"""),
            _ => FakeReviews.Reply(HttpStatusCode.OK, "<html>")
        };

        var stderr = AssertRefused("could not read Review DYD-9 from Linear");

        Assert.Contains(reason, stderr);
        Assert.Contains("nothing merged", stderr);
        Assert.DoesNotContain(FakeReviews.ApiKey, stderr);
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (a PR already in its base needs no Review read, so a rerun after a lost answer works without Linear)")]
    public void AnAlreadyIntegratedPr_NeedsNoLinear()
    {
        _s.Reviews.Configured = null;
        _s.PullJson["state"] = "closed";
        _s.GitHub.On("GET", Compare(Sha, Tip), FakeGitHub.Reply(200, """{ "status": "ahead" }"""));

        var (exit, _, stderr) = _s.Merge();

        Assert.True(exit == 0, stderr);
        Assert.Empty(_s.Reviews.Calls);
    }
}

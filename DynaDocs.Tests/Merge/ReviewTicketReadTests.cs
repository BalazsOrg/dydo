namespace DynaDocs.Tests.Merge;

using System.Net;
using DynaDocs.Services.Merge;
using Dytest.TestTags;
using static MergeScenario;

/// <summary>
/// How <c>dydo merge</c> reads the Review ticket from Linear (4.0.0 spec R17): whatever it cannot read whole refuses, in a
/// dry run and a real one, and nothing is written.
/// </summary>
[Collection("Integration")]
public sealed class ReviewTicketReadTests : ReviewTicketCase
{
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a Linear answer whose fields are of another kind than asked for refuses the merge"), Trap("a Linear answer of another shape ended in an exception")]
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
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("every page of the ticket is read whole: a later one of another shape, or of a ticket changed meanwhile, refuses"), Trap("a later page that could not be read was left out, unsaid")]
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
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("Linear leaves the deletion flag null on a ticket never deleted")]
    [Trait("Job", "contract: DYD-903 (Linear leaves the deletion flag null on a ticket never deleted)")]
    public void ANullDeletionFlag_IsNotDeleted() => AssertMergesWith("trashed", "null");

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a page that says more follow must name a new one, or the read stops there"), Trap("a page that named itself as the next kept the read going")]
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
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("Linear gives no cursor after the last page")]
    [Trait("Job", "contract: DYD-903 (Linear gives no cursor after the last page)")]
    public void ANullLastCursor_IsTheEnd() => AssertMergesWith("pageInfo", """{ "hasNextPage": false, "endCursor": null }""");

    private void AssertMergesWith(string field, string value)
    {
        _s.Reviews.Broken = (field, value);

        var (exit, _, stderr) = _s.Merge();

        Assert.True(exit == 0, stderr);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("with no LINEAR_API_KEY the Review cannot be read, and the merge is refused before any request")]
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
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a Linear that cannot be reached or gives no ticket refuses the merge, with its reason, and never prints the key")]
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
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a PR already in its base needs no Review read, so a rerun after a lost answer works without Linear")]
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

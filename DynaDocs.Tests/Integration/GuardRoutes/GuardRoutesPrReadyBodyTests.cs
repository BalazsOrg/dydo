namespace DynaDocs.Tests.Integration.GuardRoutes;

using Dytest.TestTags;

[Collection("Integration")]
public sealed class GuardRoutesPrReadyBodyTests
{
    private const string ExpectedForm = "PASS - rubric/type: code; candidate <SHA>; base <SHA>; review <Review ticket link>";

    [Theory]
    [Feature("dydo.guard.routes"), EndToEndTest, Contract("delivery dydo pr-ready --body accepts a parsable PASS block, grammar only; trap: a PASS writing candidate: and base: with colons was not read")]
    [Trait("Job", "contract: delivery dydo pr-ready --body accepts a parsable PASS block, grammar only; trap: DYD-624 a PASS writing candidate: and base: with colons was not read")]
    [InlineData("PASS - rubric/type: code; candidate abcdef0; base def0123; review DYD-9")]
    [InlineData("PASS - rubric/type: docs; candidate abcdef0; base def0123; review DYD-9")]
    [InlineData("PASS - rubric/type: merge; candidate abcdef0; base def0123; review DYD-9")]
    [InlineData("PASS - rubric/type: code; candidate: abcdef0; base def0123; review DYD-9")]
    [InlineData("PASS - rubric/type: code; candidate abcdef0; base: def0123; review DYD-9")]
    [InlineData("PASS - rubric/type: code; candidate: abcdef0; base: def0123; review DYD-9")]
    [InlineData("PASS - rubric/type: code; candidate `abcdef0`; base `def0123`; review DYD-9")]
    [InlineData("PASS - rubric/type: code; candidate 0123456789abcdef0123456789abcdef01234567; base def0123; review DYD-9")]
    [InlineData("PASS - rubric/type: code; candidate ABCDEF0; base DEF0123; review DYD-9")]
    [InlineData("PASS - rubric/type: code; contract DYD-1 description; candidate abcdef0; base def0123; review DYD-9; reviewer/model: r.")]
    [InlineData("PASS – rubric/type: code; candidate abcdef0; base def0123; review DYD-9")]
    [InlineData("PASS — rubric/type: code; candidate abcdef0; base def0123; review DYD-9")]
    [InlineData("PASS—rubric/type: code; candidate abcdef0; base def0123; review DYD-9")]
    [InlineData("PASS - rubric/type: code; candidate abcdef0; review DYD-9")]
    [InlineData("PASS - rubric/type: code; candidate abcdef0; base nope; review DYD-9")]
    [InlineData("PASS - rubric/type: code; candidate abcdef0; base def012; review DYD-9")]
    [InlineData("PASS - rubric/type: code; candidate abcdef0; base 0123456789abcdef0123456789abcdef012345678; review DYD-9")]
    public void AParsablePass_IsReady(string line)
    {
        var run = PrReady($"Closes DYD-1.\n\n## Independent review\n\n{line}\n");

        run.AssertReady();
    }

    [Fact]
    [Feature("dydo.guard.routes"), EndToEndTest, Trap("an em-dash review line from another project's ticket was refused")]
    [Trait("Job", "trap: DYD-391 an em-dash review line from another project's ticket was refused")]
    public void AnEmDashLineUnderAnotherProjectsKey_IsReady()
    {
        var run = PrReady("Closes LC-1111.\n\n## Independent review\n\n"
            + "PASS — rubric/type: code; contract LC-1111 description as of 2026-10-26T20:51:09.455Z; candidate 2148f550; "
            + "base f65e5647; review LC-1112; reviewer/model: reviewer/claude-opus-5-5 (requested identity, requested effort high; fresh round-3 code review); "
            + "applicable tests 83/83.\n\nChecks: I read the whole candidate.\n");

        run.AssertReady();
    }

    [Theory]
    [Feature("dydo.guard.routes"), EndToEndTest, Contract("delivery dydo pr-ready --body reads the PASS block fenced or not")]
    [Trait("Job", "contract: delivery dydo pr-ready --body reads the PASS block fenced or not")]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void AFencedPass_IsReady(string newline)
    {
        var body = string.Join(newline, "Closes DYD-1.", "", "## Independent review", "",
            "```text", "PASS - rubric/type: code; candidate abcdef0; base def0123; review DYD-9", "```", "");

        var run = PrReady(body);

        run.AssertReady();
    }

    [Theory]
    [Feature("dydo.guard.routes"), EndToEndTest, Contract("delivery dydo pr-ready --body refuses prose-only PASS lines and a missing or invalid candidate with the expected form; trap: pr-ready accepted a PASS line dydo merge cannot parse")]
    [Trait("Job", "contract: delivery dydo pr-ready --body refuses prose-only PASS lines and a missing or invalid candidate with the expected form; trap: DYD-618 pr-ready accepted a PASS line dydo merge cannot parse")]
    [InlineData("PASS - rubric/type: code, fix-hop re-review.")]
    [InlineData("PASS - rubric/type: code")]
    [InlineData("PASS - rubric/type: code; base def0123")]
    [InlineData("PASS - rubric/type: spec; candidate abcdef0; base def0123")]
    [InlineData("PASS - rubric/type: code; candidate abcdef; base def0123")]
    [InlineData("PASS - rubric/type: code; candidate abcdef0g; base def0123")]
    [InlineData("PASS - rubric/type: code; candidate 0123456789abcdef0123456789abcdef012345678; base def0123")]
    [InlineData("PASS - rubric/type: code; Checks: candidate abcdef0; base def0123")]
    [InlineData("FAIL - rubric/type: code; candidate abcdef0; base def0123")]
    public void AnUnusablePass_IsRefusedWithTheExpectedForm(string line)
    {
        var run = PrReady($"Closes DYD-1.\n\n## Independent review\n\n{line}\n");

        run.AssertNotReady(1);
        Assert.Contains(ExpectedForm, run.NotReady[0]);
    }

    private const string Reviewed = "PASS - rubric/type: code; candidate abcdef0; base def0123";

    [Theory]
    [Feature("dydo.guard.routes"), EndToEndTest, Trap("pr-ready called a body ready whose PASS line names no Review ticket, which dydo merge refuses")]
    [Trait("Job", "trap: DYD-3842 pr-ready called a body ready whose PASS line names no Review ticket, which dydo merge refuses")]
    [InlineData(Reviewed)]
    [InlineData(Reviewed + "; review pending")]
    [InlineData(Reviewed + "; review [_dyd-8_](https://linear.app/acme/issue/DYD-9)")]
    [InlineData(Reviewed + "; review DYD-8; review DYD-9")]
    [InlineData(Reviewed + "; review DYD-9\n\nPASS - rubric/type: docs; candidate abcdef01; base def0123")]
    public void APassThatNamesNoOneReviewTicket_IsRefusedWithTheExpectedForm(string lines)
    {
        var run = PrReady($"Closes DYD-1.\n\n## Independent review\n\n{lines}\n");

        run.AssertNotReady(1);
        Assert.Contains("does not name one Review ticket", run.NotReady[0]);
        Assert.Contains(ExpectedForm, run.NotReady[0]);
    }

    [Theory]
    [Feature("dydo.guard.routes"), EndToEndTest, Trap("pr-ready called a body ready whose PASS line for HEAD names no Review ticket, beside an earlier complete one")]
    [Trait("Job", "trap: DYD-4619 pr-ready called a body ready whose PASS line for HEAD names no Review ticket, beside an earlier complete one")]
    [InlineData(40)]
    [InlineData(7)]
    public void ANamelessPassForHead_IsRefusedBesideACompleteEarlierOne(int digits)
    {
        using var row = new GuardRoutesPrReadyCase();
        var head = row.Git(row.Tree, "rev-parse", "HEAD").Text.Trim()[..digits];

        var run = row.Run("pr-ready", "--body", row.Body($"Closes DYD-1.\n\n## Independent review\n\nPASS - rubric/type: code; candidate 1234567; review DYD-9\n\n"
            + $"PASS - rubric/type: code; candidate {head}\n"));

        run.AssertNotReady(1);
        Assert.Contains($"the PASS for {head} does not name one Review ticket", run.NotReady[0]);
    }

    [Fact]
    [Feature("dydo.guard.routes"), EndToEndTest, Contract("delivery dydo pr-ready --body, an earlier round's line for another commit does not count against a good one")]
    [Trait("Job", "contract: delivery dydo pr-ready --body, an earlier round's line for another commit does not count against a good one")]
    public void AnEarlierRoundsLineWithoutAReview_DoesNotCount()
    {
        PrReady($"Closes DYD-1.\n\n## Independent review\n\nPASS - rubric/type: code; candidate 1234567\n\n{Reviewed}; review DYD-9\n").AssertReady();
    }

    [Fact]
    [Feature("dydo.guard.routes"), EndToEndTest, Contract("delivery dydo pr-ready --body uses the merge parser, whose section ends at the next level-two heading")]
    [Trait("Job", "contract: delivery dydo pr-ready --body uses the merge parser, whose section ends at the next level-two heading")]
    public void APassBelowTheSection_IsRefused()
    {
        var run = PrReady("Closes DYD-1.\n\n## Independent review\n\nlooks fine\n\n## Notes\n\n"
            + "PASS - rubric/type: code; candidate abcdef0; base def0123\n");

        run.AssertNotReady(1);
        Assert.Contains(ExpectedForm, run.NotReady[0]);
    }

    [Theory]
    [Feature("dydo.guard.routes"), EndToEndTest, Contract("delivery dydo pr-ready --body requires a ticket key and an Independent review section")]
    [Trait("Job", "contract: delivery dydo pr-ready --body requires a ticket key and an Independent review section")]
    [InlineData("Closes the ticket.\n\n## Independent review\n\nPASS - rubric/type: code; candidate abcdef0; base def0123; review DYD-9\n", "names no ticket key, such as DYD-123; one in a review line's 'review' field names the Review")]
    [InlineData("Adds a frame.\n\n## Independent review\n\nPASS - rubric/type: code; candidate abcdef0; review round 2 of DYD-7\n\nPASS - rubric/type: code; candidate 1234567; review DYD-9\n\nFAIL - rubric/type: code; candidate 1234568; review DYD-8\n", "names the Review")]
    [InlineData("Closes DYD-1.\n\nPASS - rubric/type: code; candidate abcdef0; base def0123\n", "Independent review")]
    [InlineData("Closes DYD-1.\n\n### Independent review\n\nPASS - rubric/type: code; candidate abcdef0; base def0123\n", "Independent review")]
    public void ABodyMissingItsKeyOrSection_IsOneProblem(string body, string named)
    {
        var run = PrReady(body);

        run.AssertNotReady(1);
        Assert.Contains(named, run.NotReady[0]);
    }

    [Theory]
    [Feature("dydo.guard.routes"), EndToEndTest, Trap("pr-ready refused a body that names its ticket below the review line")]
    [Trait("Job", "trap: DYD-4651 pr-ready refused a body that names its ticket below the review line")]
    [InlineData("Adds a frame.", "</details>\n\nCloses DYD-1")]
    [InlineData("Adds a frame.", "Linear: [DYD-1](https://linear.app/acme/issue/DYD-1/frame)")]
    [InlineData("Adds a frame.", "### Ticket\n\nDYD-1")]
    [InlineData("Adds a frame.", "PASS - rubric/type: docs; contract DYD-1 description; candidate abcdef0; review DYD-9")]
    [InlineData("Closes DYD-9, which its own review line names too.", "")]
    public void ABodyThatNamesItsTicketAnywhere_IsReady(string top, string below)
    {
        PrReady($"{top}\n\n## Independent review\n\n{Reviewed}; review https://linear.app/acme/issue/DYD-9/review-dyd-1-frame\n\n{below}\n").AssertReady();
    }

    [Fact]
    [Feature("dydo.guard.routes"), EndToEndTest, Contract("delivery dydo pr-ready --body, a body file that is not there names no ticket and holds no review")]
    [Trait("Job", "contract: delivery dydo pr-ready --body, a body file that is not there names no ticket and holds no review")]
    public void AMissingBodyFile_IsNotReady()
    {
        using var row = new GuardRoutesPrReadyCase();

        var run = row.Run("pr-ready", "--body", Path.Combine(row.Scratch, "absent.md"));

        Assert.True(run.Code == 1, run.Describe);
        Assert.NotEmpty(run.NotReady);
        Assert.Empty(run.Ready);
    }

    private static PrReadyRun PrReady(string body)
    {
        using var row = new GuardRoutesPrReadyCase();
        return row.Run("pr-ready", "--body", row.Body(body));
    }
}

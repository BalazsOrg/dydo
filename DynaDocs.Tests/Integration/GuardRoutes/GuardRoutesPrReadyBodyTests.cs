namespace DynaDocs.Tests.Integration.GuardRoutes;

/// <summary>
/// <c>dydo pr-ready --body</c>, as an agent runs it (dydo/reference/dydo-commands-pr-ready.md,
/// <c>dydo pr-ready</c>; guard-routes R20). The body must name a ticket key and hold a
/// <c>## Independent review</c> section with a parsable PASS block; grammar only. Each row runs on its
/// own clean, pushed checkout, so the body decides the answer. Carries the <c>pr-ready</c> half of the
/// merge rebuild's <c>review-pass-grammar.feature</c> (DYD-618, DYD-624).
/// </summary>
[Collection("Integration")]
public sealed class GuardRoutesPrReadyBodyTests
{
    private const string ExpectedForm = "PASS - rubric/type: code; candidate <SHA>; base <SHA>; review <Review ticket link>";

    // The SHAs below name no commit in the row's repository, so a check that resolved them, matched
    // the candidate to HEAD or checked the base's ancestry would refuse every one.
    [Theory]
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

    // DYD-391: LC's PR bodies (bodnarbalazs/LC#473) write the review line with an em dash, under an
    // LC key, among fields the parser does not read.
    [Fact]
    [Trait("Job", "trap: DYD-391 an em-dash review line from another project's ticket was refused")]
    public void AnEmDashLineUnderAnotherProjectsKey_IsReady()
    {
        var run = PrReady("Closes LC-1111.\n\n## Independent review\n\n"
            + "PASS — rubric/type: code; contract LC-1111 description as of 2026-10-26T20:51:09.455Z; candidate 2148f550; "
            + "base f65e5647; review LC-1112; reviewer/model: reviewer/claude-opus-5-5 (requested identity, requested effort high; fresh round-3 code review); "
            + "applicable tests 83/83.\n\nChecks: I read the whole candidate.\n");

        run.AssertReady();
    }

    // Fenced or not; a body written on Windows ends its lines with CRLF.
    [Theory]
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

    // dydo merge refuses each of these with "does not name one Review ticket"; one good line does not carry a bad one for the same commit.
    [Theory]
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

    // dydo merge starts at the head, so an earlier round's complete line does not carry the newest one.
    [Theory]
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

    // dydo merge reads only the lines for the commit it follows.
    [Fact]
    [Trait("Job", "contract: delivery dydo pr-ready --body, an earlier round's line for another commit does not count against a good one")]
    public void AnEarlierRoundsLineWithoutAReview_DoesNotCount()
    {
        PrReady($"Closes DYD-1.\n\n## Independent review\n\nPASS - rubric/type: code; candidate 1234567\n\n{Reviewed}; review DYD-9\n").AssertReady();
    }

    // The section runs to the next level-one or level-two heading, as merge's parser reads it, so a
    // PASS line under a later section is not in it.
    [Fact]
    [Trait("Job", "contract: delivery dydo pr-ready --body uses the merge parser, whose section ends at the next level-two heading")]
    public void APassBelowTheSection_IsRefused()
    {
        var run = PrReady("Closes DYD-1.\n\n## Independent review\n\nlooks fine\n\n## Notes\n\n"
            + "PASS - rubric/type: code; candidate abcdef0; base def0123\n");

        run.AssertNotReady(1);
        Assert.Contains(ExpectedForm, run.NotReady[0]);
    }

    [Theory]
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

    // The section runs to the next level-one or level-two heading, so what people write below it stands in it.
    [Theory]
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

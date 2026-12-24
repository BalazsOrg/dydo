namespace DynaDocs.Tests.Merge;

using DynaDocs.Commands;
using DynaDocs.Tests.Integration.GuardRoutes;
using Dytest.TestTags;

/// <summary>
/// <c>dydo pr-ready --opening --body</c> (dydo/reference/dydo-commands-delivery.md, Opening before
/// review; DYD-2536): the writer opens a PR whose review is still pending. The command runs parsed, on
/// a clean, pushed checkout of its own; the same body then meets <c>dydo merge</c> on the offline
/// fixture, so a pending body is shown never to pass as a reviewed one.
/// </summary>
[Collection("Integration")]
public sealed class PrOpeningTests
{
    private const string Pending = "Pending independent review.";
    // Stands for the emoji in a case's arguments: DYTEST cannot match a test whose name holds one (DYD-4222).
    private const string Robot = "{robot}";
    private const string Verdict = "PASS - rubric/type: code; candidate " + MergeScenario.Sha + "; base " + MergeScenario.ReviewBase;

    private const string Body =
        "**Door:** two-way\n\nAdds a frame, as [DYD-1](https://linear.app/acme/issue/DYD-1) asks.\n\n"
        + "<details>\n<summary>For agents: summary, evidence, review</summary>\n\n"
        + "## Evidence\n\n```console\nPASS - 25 tests\n```\n\n"
        + "## Independent review\n\n" + Pending + "\n\n</details>\n";

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PrReadyCommand)), Contract("a pending body opens a PR, and neither plain --body nor dydo merge takes it")]
    [Trait("Job", "contract: DYD-2536 a pending body opens a PR, and neither plain --body nor dydo merge takes it")]
    [InlineData("\n", "")]
    [InlineData("\r\n", "")]
    [InlineData("\n", "\n{robot} Generated with [Claude Code](https://claude.com/claude-code)\n")]
    public void APendingBody_OpensAndNothingElse(string newline, string attribution)
    {
        var body = (Body + attribution.Replace(Robot, "🤖")).ReplaceLineEndings(newline);

        var opening = PrReady(body, "--opening");
        Assert.True(opening.Code == 0, opening.Describe);
        Assert.StartsWith("ready to open:", opening.Stdout, StringComparison.Ordinal);
        Assert.Contains("independent review is pending", opening.Stdout);

        var plain = PrReady(body);
        plain.AssertNotReady(1);
        Assert.Contains("holds no reviewer 'PASS - rubric/type: ...' block", plain.NotReady[0]);

        AssertMergeRefuses(body);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PrReadyCommand)), Contract("the reviewer's line in place of the pending one passes plain --body and dydo merge")]
    [Trait("Job", "contract: DYD-2536 the reviewer's line in place of the pending one passes plain --body and dydo merge")]
    public void TheReviewersLine_ReplacesThePendingOne()
    {
        var body = Body.Replace(Pending, Verdict + "; review https://linear.app/acme/issue/DYD-2");

        PrReady(body).AssertReady();

        using var merge = new MergeScenario();
        merge.PullJson["body"] = body;
        var (exit, _, stderr) = merge.Merge();
        Assert.True(exit == 0, stderr);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PrReadyCommand)), Contract("--opening takes one review section holding the pending line alone, up to </details>")]
    [Trait("Job", "contract: DYD-2536 --opening takes one review section holding the pending line alone, up to </details>")]
    [InlineData(Pending, "")]
    [InlineData(Pending, "Pending independent review")]
    [InlineData(Pending, "    " + Pending)]
    [InlineData(Pending, "> " + Pending)]
    [InlineData(Pending, "```\n" + Pending + "\n```")]
    [InlineData(Pending, "<!--\n" + Pending + "\n-->")]
    [InlineData(Pending, Pending + "\n" + Pending)]
    [InlineData(Pending, Pending + " Looks good so far.")]
    [InlineData(Pending, Pending + "\n\nPASS, says the writer.")]
    [InlineData("</details>\n", "")]
    [InlineData("</details>\n", "</details>\n\nReviewed and approved.\n")]
    [InlineData("</details>\n", "</details>\n\n## Notes\n")]
    public void AnythingBesideThePendingLine_IsRefused(string original, string replacement) =>
        AssertOpeningRefused(Body.Replace(original, replacement), "must end the body, holding only");

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PrReadyCommand)), Contract("--opening refuses a missing or a second review section")]
    [Trait("Job", "contract: DYD-2536 --opening refuses a missing or a second review section")]
    [InlineData("## Independent review", "### Independent review", "no '## Independent review' section")]
    [InlineData("## Evidence", "## Independent review\n\n" + Pending + "\n\n## Evidence", "2 '## Independent review' sections")]
    [InlineData("PASS - 25 tests", "## independent review", "2 '## Independent review' sections")]
    public void AMissingOrSecondSection_IsRefused(string original, string replacement, string named) =>
        AssertOpeningRefused(Body.Replace(original, replacement), named);

    // Wherever it stands and however it is wrapped: the check never decides whether Markdown shows it.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PrReadyCommand)), Contract("a body that carries a verdict is not pending"), Trap("a quoted or nested verdict opened beside the pending line")]
    [Trait("Job", "contract: DYD-2536 a body that carries a verdict is not pending; trap: DYD-2554, DYD-2570 a quoted or nested verdict opened beside the pending line")]
    [InlineData("## Evidence", Verdict + "\n\n## Evidence")]
    [InlineData("## Evidence", "> - **FAIL** — rubric/type: code; candidate abcdef0\n\n## Evidence")]
    [InlineData("PASS - 25 tests", Verdict)]
    [InlineData("</details>\n", "</details>\n\n{robot} Generated with PASS - Rubric/Type: code; candidate abcdef0\n")]
    public void AVerdictAnywhereInThePendingBody_IsRefused(string original, string replacement) =>
        AssertOpeningRefused(Body.Replace(original, replacement.Replace(Robot, "🤖")), "a reviewer verdict");

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PrReadyCommand)), Contract("a reviewed body is for plain --body, not --opening")]
    [Trait("Job", "contract: DYD-2536 a reviewed body is for plain --body, not --opening")]
    public void AReviewedBody_IsRefused()
    {
        var run = PrReady(Body.Replace(Pending, Verdict), "--opening");

        Assert.True(run.Code == 1, run.Describe);
        Assert.Contains("check a reviewed body without --opening", run.Stderr);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PrReadyCommand)), Contract("--opening keeps the ticket key and tree checks")]
    [Trait("Job", "contract: DYD-2536 --opening keeps the ticket key and tree checks")]
    public void OpeningKeepsTheOtherChecks()
    {
        using var row = new GuardRoutesPrReadyCase();
        row.Write(row.Tree, "new.txt", "untracked");

        var run = row.Run("pr-ready", "--opening", "--body", row.Body(Body.Replace("DYD-1", "the ticket")));

        run.AssertNotReady(2);
        Assert.Contains("untracked files: new.txt", run.Stderr);
        Assert.Contains("no ticket key", run.Stderr);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PrReadyCommand)), Contract("--opening needs a body to check")]
    [Trait("Job", "contract: DYD-2536 --opening needs a body to check")]
    public void OpeningWithoutABody_IsRefused()
    {
        using var row = new GuardRoutesPrReadyCase();

        var run = row.Run("pr-ready", "--opening");

        run.AssertNotReady(1);
        Assert.Contains("--opening needs --body <file>", run.NotReady[0]);
    }

    private static void AssertOpeningRefused(string body, string named)
    {
        Assert.NotEqual(Body, body);

        var run = PrReady(body, "--opening");

        run.AssertNotReady(1);
        Assert.Contains(named, run.NotReady[0]);
    }

    private static void AssertMergeRefuses(string body)
    {
        using var merge = new MergeScenario();
        merge.PullJson["body"] = body;
        var (exit, _, stderr) = merge.Merge();
        Assert.Equal(1, exit);
        Assert.Contains("holds no PASS for candidate", stderr);
        Assert.Empty(merge.GitHub.Writes);
    }

    private static PrReadyRun PrReady(string body, params string[] options)
    {
        using var row = new GuardRoutesPrReadyCase();
        return row.Run(["pr-ready", .. options, "--body", row.Body(body)]);
    }
}

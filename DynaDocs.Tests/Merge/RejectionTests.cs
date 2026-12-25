namespace DynaDocs.Tests.Merge;

using DynaDocs.Services.Merge;
using Dytest.TestTags;
using static MergeScenario;

/// <summary>
/// A FAIL is read coarsely, so that none is overlooked (DYD-3840, DYD-4673): a line that opens with the word, behind any markup,
/// refuses every commit it names, on the Review ticket and in the PR's review section, and so does a whole Review comment that
/// opens so. A PASS for the same commit stands beside it in every case. A line that opens with other words refuses nothing.
/// </summary>
[Collection("Integration")]
public sealed class RejectionTests : ReviewTicketCase
{
    private const string Commit = "0123456789ab";
    private const string Line = "FAIL - rubric/type: code; candidate " + Sha + "; base " + ReviewBase;

    private void Put(bool inThePr, params string[] text)
    {
        _s.Reviews.Pages = [inThePr ? [PassLine()] : [PassLine(), .. text]];
        _s.PullJson["body"] = inThePr ? Body([PassLine(), .. text]) : Body(PassLine());
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a FAIL line for the commit refuses in any spelling a person reads as one, on the Review and in the PR"), Trap("a FAIL in another spelling than the canonical line was not seen")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Review (a FAIL line for the commit refuses in any spelling a person reads as one, on the Review and in the PR); trap: DYD-3840")]
    [InlineData("FAIL - rubric/type: code; Candidate: " + Sha + "; base " + ReviewBase)]
    [InlineData("FAIL - rubric/type: code. candidate " + Sha)]
    [InlineData("- " + Line)]
    [InlineData("2. " + Line)]
    [InlineData("> " + Line)]
    [InlineData("> `" + Line + "`")]
    [InlineData("- `" + Line + "`")]
    [InlineData("``" + Line + "``")]
    [InlineData("` " + Line + " `")]
    [InlineData("**" + Line + "**")]
    [InlineData("**FAIL** - rubric/type: code; candidate " + Sha)]
    [InlineData("`FAIL` - rubric/type: code; candidate `" + Sha + "`")]
    [InlineData("**FAIL, 1 blocker.** Candidate `" + Sha + "`, base `" + ReviewBase + "`. Scope: Leaf evidence check.")]
    [InlineData("**FAIL: 4 blockers.** Rulings on the sixteen findings of DYD-8, on candidate `" + Sha + "` (base `" + ReviewBase + "`).")]
    [InlineData("### Verdict: FAIL on `" + Sha + "`")]
    [InlineData("**FAIL** `" + Sha + "`: 1 blocker")]
    [InlineData("FAIL candidate " + Sha + ": the receipt is missing")]
    [InlineData("**FAIL with 2 blockers.** Candidate `" + Sha + "`")]
    [InlineData("FAIL on `" + Sha + "`, 2 blockers. Candidate " + Moved + " closes both.")]
    [InlineData("FAIL on `" + Moved + "`, 2 blockers. Candidate " + Sha + " closes both.")]
    public void AFailInAnySpelling_Refuses(string line)
    {
        Put(inThePr: false, line);
        AssertRefused($"Review DYD-9 also holds a FAIL for {Commit}");

        Put(inThePr: true, line);
        AssertRefused($"the review section also holds a FAIL for {Commit}");
    }

    // The openings of the FAILs on DYD-4644, DYD-4543 and DYD-4510.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a Review comment whose first line opens with FAIL rejects every commit it names outside its PASS lines"), Trap("the FAILs reviewers write as a heading over the candidate were not seen")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge The Review ticket (a Review comment whose first line opens with FAIL rejects every commit it names outside its PASS lines); trap: DYD-3840, DYD-4673")]
    [InlineData("**FAIL, 2 blockers.** Both are in `places.mjs`.\n\nCandidate `" + Sha + "`, base `" + ReviewBase + "`.")]
    [InlineData("## FAIL: 1 blocker\n\n**Scope:** Leaf evidence check.\n**Candidate** `" + Sha + "`, **base** `" + ReviewBase + "`.")]
    [InlineData("## Verdict: FAIL, 1 blocker\n\nScope `Ticket review`, code rubric. Candidate `" + Sha + "`, the guard before `" + ReviewBase + "`.")]
    [InlineData("## Verdict: FAIL, 1 blocker\n\nCandidate `" + Sha + "`.\n\n## Round 1\n\n- FAIL on `" + Moved + "`, closed.")]
    [InlineData("## Verdict: FAIL, 1 blocker\n\nCandidate `" + Sha + "`. Round 1 was:\n\nPASS - rubric/type: code; candidate " + Moved + "; base " + ReviewBase)]
    public void ACommentThatOpensWithAFail_Refuses(string comment)
    {
        Put(inThePr: false, comment);

        AssertRefused($"Review DYD-9 also holds a FAIL for {Commit}");
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Trap("text that mentions a FAIL in a line opening with other words, or a PASS below one, would refuse the commit that answers it")]
    [Trait("Job", "trap: DYD-3840 (text that mentions a FAIL in a line opening with other words, or a PASS below one, would refuse the commit that answers it)")]
    [InlineData("- Round 1 (DYD-8): **FAIL** at `" + Moved + "`, fixed in `" + Sha + "`.")]
    [InlineData("Round 1 (DYD-8) FAILed `" + Moved + "`; its blocker is fixed in candidate " + Sha + ".")]
    [InlineData("| 1 | `" + Moved + "` | FAIL, 3 blockers | fix `" + Sha + "` |")]
    [InlineData("Candidate `" + Sha + "`, ruled by another seat. No PASS or FAIL on the candidate.")]
    [InlineData("Candidate `" + Sha + "`, judged again.\n\n- FAIL, 1 blocker: round 1's verdict, closed.")]
    [InlineData("## FAIL, 1 blocker, in round 1\n\nClosed since.\n\nPASS - rubric/type: code; candidate " + Sha + "; base " + ReviewBase)]
    public void AFailThatIsOnlyMentioned_RefusesNothing(string text)
    {
        foreach (var inThePr in new[] { false, true })
        {
            Put(inThePr, inThePr ? text.Replace("base " + ReviewBase, "base " + ReviewBase + "; review DYD-9") : text);
            _s.GitHub.On("GET", Pulls, FakeGitHub.Reply(200, _s.PullJson));

            var (exit, _, stderr) = _s.Merge(dryRun: true);

            Assert.True(exit == 0, $"{(inThePr ? "in the PR" : "on the Review")}, exit {exit}, expected 0: {stderr}");
        }
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a FAIL in a second review section refuses, and a PASS there counts for nothing"), Trap("only the first review section of a body was read")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Review (a FAIL in a second review section refuses, and a PASS there counts for nothing); trap: DYD-3840")]
    [InlineData(true)]
    [InlineData(false)]
    public void ASecondReviewSection_CanOnlyRefuse(bool fail)
    {
        _s.Reviews.Pages = [[PassLine()]];
        _s.PullJson["body"] = Body(fail ? PassLine() : "Pending.") + "\n## Notes\n\nNone.\n\n## Independent review\n\n" + (fail ? Line : PassLine()) + "\n";

        AssertRefused(fail ? $"the review section also holds a FAIL for {Commit}" : $"PR #7's Independent review holds no PASS for candidate {Commit}");
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a PASS with a second commit or base counts for none, though the second field's name is capitalised, which alone names nothing")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Review (a PASS with a second commit or base counts for none, though the second field's name is capitalised, which alone names nothing)")]
    [InlineData("candidate " + Sha + "; Candidate " + Moved + "; base " + ReviewBase)]
    [InlineData("candidate " + Sha + "; base " + ReviewBase + "; Base " + Stale)]
    [InlineData("Candidate " + Sha + "; base " + ReviewBase)]
    public void ACapitalisedField_NeverHelpsAPass(string fields)
    {
        var line = $"PASS - rubric/type: code; {fields}; review DYD-9";
        _s.Reviews.Pages = [[line]];
        AssertRefused($"Review DYD-9 holds no PASS for {Commit}");

        _s.PullJson["body"] = Body(line);
        _s.Reviews.Pages = [[PassLine()]];
        AssertRefused($"PR #7's Independent review holds no PASS for candidate {Commit}");
    }
}

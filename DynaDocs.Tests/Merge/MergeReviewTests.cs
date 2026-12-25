namespace DynaDocs.Tests.Merge;

using DynaDocs.Services.Merge;
using Dytest.TestTags;
using static FakeGitHub;
using static MergeScenario;

/// <summary>
/// The independent-review check of <c>dydo merge</c> (dydo/reference/dydo-commands-delivery.md,
/// Review; DR 061 §4; DR 058 and DR 065 for the verdict line): the PR body's
/// <c>## Independent review</c> section, up to the next level-one or level-two heading, must hold a
/// <c>code</c>, <c>docs</c> or <c>merge</c> PASS whose candidate is the SHA, no FAIL for it, and a
/// named base the target's tip contains.
/// </summary>
[Collection("Integration")]
public sealed class MergeReviewTests : IDisposable
{
    private const string NoPass = "refused: PR #7's Independent review holds no PASS for candidate 0123456789ab";
    private const string Other = "5555555555555555555555555555555555555555";

    private readonly MergeScenario _s = new();

    public void Dispose() => _s.Dispose();

    private (int Exit, string Stdout, string Stderr) MergeWithBody(string body)
    {
        _s.PullJson["body"] = body;
        return _s.Merge(dryRun: true);
    }

    private void Resolves(string prefix, string sha) =>
        _s.GitHub.On("GET", $"{Repo}/commits/{prefix}", Reply(200, $$"""{ "sha": "{{sha}}" }"""));

    private void AssertRefused(string expected, (int Exit, string Stdout, string Stderr) run)
    {
        Assert.Equal(1, run.Exit);
        Assert.StartsWith(expected, run.Stderr, StringComparison.Ordinal);
        Assert.Empty(_s.GitHub.Writes);
    }

    #region The PASS line's grammar

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a PASS line counts fenced or not, after any dash, with optional colons and backticks"), Trap("a true PASS written with another dash or in a fence was not seen")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Review (a PASS line counts fenced or not, after any dash, with optional colons and backticks); trap: DYD-618, DYD-624")]
    [InlineData("PASS - rubric/type: code; contract DYD-1; candidate {0}; base {1}; reviewer/model: r. Checks: holds.; review DYD-9")]
    [InlineData("PASS - rubric/type: code; contract DYD-1; candidate: {0}; base {1}; reviewer/model: r.; review DYD-9")]
    [InlineData("PASS - rubric/type: code; contract DYD-1; candidate {0}; base: {1}; reviewer/model: r.; review DYD-9")]
    [InlineData("PASS - rubric/type: code; contract DYD-1; candidate: {0}; base: {1}; reviewer/model: r.; review DYD-9")]
    [InlineData("```text\nPASS - rubric/type: code; candidate {0}; base {1}.; review DYD-9\n```")]
    [InlineData("PASS – rubric/type: code; candidate {0}; base {1}.; review DYD-9")]
    [InlineData("PASS — rubric/type: code; candidate {0}; base {1}.; review DYD-9")]
    [InlineData("PASS—rubric/type: code; candidate {0}; base {1}.; review DYD-9")]
    [InlineData("  PASS -  rubric/type:  Code ; candidate {0}; base {1}.; review DYD-9")]
    [InlineData("PASS - rubric/type: docs; contract DYD-1; candidate `{0}`; base `{1}`.; review DYD-9")]
    [InlineData("PASS - rubric/type: code; candidate {0}; base {1}; reviewer/model: r. Deferred: 1. Where: a.cs:3; severity: should; owner: code-writer.; review DYD-9")]
    [InlineData("PASS - rubric/type: code; candidate {2}; base {1}.; review DYD-9")]
    [InlineData("Round 1 FAILed on a nit.\n\n### Round 2\n\nPASS - rubric/type: code; candidate {0}; base {1}.; review DYD-9")]
    public void APassLineForTheSha_Counts(string line)
    {
        var (exit, stdout, stderr) = MergeWithBody(Body(string.Format(line, Sha, ReviewBase, Sha.ToUpperInvariant())));

        Assert.True(exit == 0, stderr);
        // Every row names its base, so the base was read and checked, not skipped.
        Assert.DoesNotContain("names no base", stdout);
        Assert.Contains(_s.GitHub.Calls, call => call.Path == Compare(ReviewBase, Tip));
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("only a PASS line in the section, naming the SHA in its candidate field, counts")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Review (only a PASS line in the section, naming the SHA in its candidate field, counts)")]
    [InlineData("prose", "Round 2 PASS - rubric/type: code; candidate {0}.; review DYD-9")]
    [InlineData("prose", "PASS - rubric/type: code, fix-hop re-review.; review DYD-9")]
    [InlineData("no candidate field", "PASS - rubric/type: code; reviewer/model: r. Checks: the candidate {0} holds.; review DYD-9")]
    [InlineData("six hex digits", "PASS - rubric/type: code; candidate 012345.; review DYD-9")]
    [InlineData("41 hex digits", "PASS - rubric/type: code; candidate {0}8.; review DYD-9")]
    [InlineData("another SHA", "PASS - rubric/type: code; candidate 0123456789abcdef0123456789abcdef01234568.; review DYD-9")]
    [InlineData("before the section", "PASS - rubric/type: code; candidate {0}.\n\n## Independent review\n\nNone yet.")]
    [InlineData("after the next level-two heading", "## Independent review\n\nPending.\n\n## Notes\n\nPASS - rubric/type: code; candidate {0}.; review DYD-9")]
    [InlineData("after a level-one heading", "## Independent review\n\nPending.\n\n# Appendix\n\nPASS - rubric/type: code; candidate {0}.; review DYD-9")]
    [InlineData("no section", "Closes DYD-1.\n\nPASS - rubric/type: code; candidate {0}.; review DYD-9")]
    public void AnythingButAPassLineForTheSha_IsRefused(string what, string body)
    {
        var text = string.Format(body, Sha);

        AssertRefused(NoPass, MergeWithBody(text.Contains("## Independent review") || what == "no section" ? text : Body(text)));
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a missing PASS adds a found PASS line for each other candidate the section passed")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (a missing PASS adds a found PASS line for each other candidate the section passed)")]
    public void AMissingPass_NamesEachOtherCandidatePassed()
    {
        var (exit, _, stderr) = MergeWithBody(Body(PassLine(Other), PassLine(Other, rubric: "docs"), PassLine("abcdef1"),
            $"FAIL - rubric/type: code; candidate {Moved}."));

        Assert.Equal(1, exit);
        Assert.Equal([NoPass, "found PASS for 555555555555", "found PASS for abcdef1"], Lines(stderr));
    }

    #endregion

    #region An abbreviated candidate

    // bodnarbalazs/dydo#205: real bodies carry abbreviated candidates, and a merge PASS names two parents.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("an abbreviation of 7+ hex digits counts only when GitHub resolves it to exactly the SHA")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Review (an abbreviation of 7+ hex digits counts only when GitHub resolves it to exactly the SHA)")]
    [InlineData("0123456", Sha, 0)]
    [InlineData("0123456789ab", Sha, 0)]
    [InlineData("0123456", Other, 1)]
    [InlineData("0123456", null, 1)]
    public void AnAbbreviatedCandidate_CountsOnlyWhenGitHubResolvesItToTheSha(string prefix, string? resolved, int expected)
    {
        if (resolved == null)
            _s.GitHub.On("GET", $"{Repo}/commits/{prefix}", Reply(422, """{ "message": "No commit found for SHA: 0123456" }"""));
        else
            Resolves(prefix, resolved);
        _s.GitHub.On("GET", Compare(ReviewBase[..8], Tip), Reply(200, """{ "status": "ahead" }"""));

        var (exit, _, stderr) = MergeWithBody(Body(
            $"PASS - rubric/type: merge; contract DYD-400; candidate {prefix}; base {ReviewBase[..8]}, second parent 7f11ef46; review DYD-9; reviewer/model: r. Checks: hunks hold."));

        Assert.Equal(expected, exit);
        if (expected == 1)
            Assert.StartsWith(NoPass, stderr, StringComparison.Ordinal);
    }

    #endregion

    #region Rubric and FAIL

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a code, docs or merge PASS merges, and the merge's Review trailer references that verdict")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Review (a code, docs or merge PASS merges, and the merge's Review trailer references that verdict)")]
    [InlineData("code")]
    [InlineData("docs")]
    [InlineData("merge")]
    public void ACodeDocsOrMergePass_Merges(string rubric)
    {
        _s.PullJson["body"] = Body(PassLine(rubric: "spec"), PassLine(rubric: rubric));

        var (exit, _, stderr) = _s.Merge();

        Assert.True(exit == 0, stderr);
        Assert.EndsWith($"\nReview: DYD-9 {FakeReviews.CommentUrl}", Assert.Single(_s.GitHub.Writes).Body!["commit_message"]!.GetValue<string>());
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a PASS of any other rubric is refused")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Review (a PASS of any other rubric is refused)")]
    [InlineData("spec")]
    [InlineData("project-plan")]
    [InlineData("ux")]
    public void APassOfAnotherRubric_IsRefused(string rubric)
    {
        AssertRefused($"refused: the PASS for 0123456789ab is a {rubric} review; a merge needs a code, docs or merge PASS",
            MergeWithBody(Body(PassLine(rubric: rubric))));
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a FAIL line for the same candidate refuses")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Review (a FAIL line for the same candidate refuses)")]
    [InlineData(Sha)]
    [InlineData("01234567")]
    public void AFailForTheSha_Refuses(string candidate)
    {
        Resolves("01234567", Sha);

        AssertRefused("refused: the review section also holds a FAIL for 0123456789ab",
            MergeWithBody(Body(PassLine(), $"FAIL - rubric/type: code; candidate {candidate}; gates 2/3.")));
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a FAIL for another candidate does not refuse")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Review (a FAIL for another candidate does not refuse)")]
    public void AFailForAnotherCandidate_DoesNotRefuse()
    {
        var (exit, _, stderr) = MergeWithBody(Body($"FAIL - rubric/type: code; candidate {Other}; gates 2/3.", PassLine()));

        Assert.True(exit == 0, stderr);
    }

    #endregion

    #region The reviewed base

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a PASS naming a base needs the target's tip to contain it")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Review (a PASS naming a base needs the target's tip to contain it)")]
    [InlineData(200, """{ "status": "ahead" }""", 0)]
    [InlineData(200, """{ "status": "identical" }""", 0)]
    [InlineData(200, """{ "status": "diverged" }""", 1)]
    [InlineData(200, """{ "status": "behind" }""", 1)]
    [InlineData(404, """{ "message": "Not Found" }""", 1)]
    public void APassNamingABase_NeedsItInTheTarget(int status, string compare, int expected)
    {
        _s.GitHub.On("GET", Compare(ReviewBase, Tip), Reply(status, compare));

        var (exit, _, stderr) = _s.Merge(dryRun: true);

        Assert.Equal(expected, exit);
        if (expected == 1)
            Assert.Equal(["refused: the PASS for 0123456789ab reviewed against 222222222222, which feature/x does not contain"], Lines(stderr));
    }

    // DYD-618/624: the base is optional, and a base field that names no SHA is no base.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a PASS naming no base, or a base that is not a SHA, merges, and a note says the base check was skipped")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Review (a PASS naming no base, or a base that is not a SHA, merges, and a note says the base check was skipped)")]
    [InlineData("")]
    [InlineData("; base nope")]
    [InlineData("; reviewer/model: r; base: pending")]
    public void APassNamingNoBase_MergesWithANote(string suffix)
    {
        _s.PullJson["body"] = Body($"PASS - rubric/type: code; candidate {Sha}{suffix}; review DYD-9");

        var (exit, stdout, stderr) = _s.Merge();

        Assert.True(exit == 0, stderr);
        Assert.Equal("note: the PASS for 0123456789ab names no base; the base check is skipped", Lines(stdout)[0]);
        Assert.Single(_s.GitHub.Writes);
    }

    #endregion

    #region On the write path

    // The write path reads the review as the dry run does: a refusal on a real merge writes nothing.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a real merge without a usable PASS for the SHA is refused, and nothing is written")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Review (a real merge without a usable PASS for the SHA is refused, and nothing is written)")]
    [InlineData("no review section", NoPass)]
    [InlineData("a PASS for another SHA", NoPass)]
    [InlineData("an abbreviation GitHub resolves elsewhere", NoPass)]
    [InlineData("a spec PASS", "refused: the PASS for 0123456789ab is a spec review")]
    [InlineData("a FAIL for the SHA", "refused: the review section also holds a FAIL for 0123456789ab")]
    [InlineData("a base outside the target", "refused: the PASS for 0123456789ab reviewed against 222222222222")]
    public void ARealMergeWithoutAUsablePass_IsRefused_AndWritesNothing(string review, string refusal)
    {
        switch (review)
        {
            case "no review section":
                _s.PullJson["body"] = "Closes DYD-1.\n\n" + PassLine() + "\n";
                break;
            case "a PASS for another SHA":
                _s.PullJson["body"] = Body(PassLine(Other));
                break;
            case "an abbreviation GitHub resolves elsewhere":
                Resolves("0123456", Other);
                _s.PullJson["body"] = Body(PassLine("0123456"));
                break;
            case "a spec PASS":
                _s.PullJson["body"] = Body(PassLine(rubric: "spec"));
                break;
            case "a FAIL for the SHA":
                _s.PullJson["body"] = Body(PassLine(), $"FAIL - rubric/type: code; candidate {Sha}; gates 2/3.");
                break;
            default:
                _s.GitHub.On("GET", Compare(ReviewBase, Tip), Reply(200, """{ "status": "diverged" }"""));
                break;
        }

        var (exit, stdout, stderr) = _s.Merge();

        Assert.Equal(1, exit);
        Assert.StartsWith(refusal, stderr, StringComparison.Ordinal);
        Assert.Empty(stdout);
        Assert.Empty(_s.GitHub.Writes);
    }

    #endregion
}

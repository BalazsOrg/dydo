namespace DynaDocs.Tests.Merge;

using DynaDocs.Services.Merge;
using Dytest.TestTags;
using static FakeGitHub;
using static MergeScenario;

/// <summary>
/// GitHub answers a comparison with 404 when it does not know both commits or finds no history they share. That does not say
/// whether the target holds the head, so it stops the merge, and after an attempt it never reads as nothing merged (DYD-4802).
/// Two answers stay known: a SHA GitHub never saw is not the PR's head, and a reviewed base it never saw is not in the target
/// (<see cref="MergeReviewTests.APassNamingABase_NeedsItInTheTarget"/>).
/// </summary>
[Collection("Integration")]
public sealed class UnknownComparisonTests : IDisposable
{
    private const string MayHaveLanded = "the merge may have landed - rerun, which says whether it did";

    private readonly MergeScenario _s = new();

    public void Dispose() => _s.Dispose();

    // As gh prints it: a whole 404, and exit 1.
    private static GitHubReply NotFound() => Gh(404, """{ "message": "Not Found" }""", exit: 1, error: "gh: Not Found (HTTP 404)");

    private static GitHubReply Relation(string? status) => status == null ? NotFound() : Gh(200, $$"""{ "status": "{{status}}" }""");

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Trap("a comparison GitHub could not make read as not merged yet, and the merge went on")]
    [Trait("Job", "trap: DYD-4801 (a comparison GitHub could not make read as not merged yet, and the merge went on)")]
    [InlineData("GitHub would write the merge", Tip)]
    [InlineData("GitHub would fast-forward", Tip)]
    [InlineData("the target moved just before the write", Moved)]
    public void BeforeTheMerge_ItStops(string when, string tip)
    {
        if (when == "GitHub would fast-forward")
            _s.FastForwardEligible();
        _s.GitHub.On("GET", Branch, Reply(200, _s.BranchJson), Reply(200, BranchAt(tip)));
        _s.GitHub.On("GET", Compare(Sha, tip), NotFound());

        var (exit, stdout, stderr) = _s.Merge();

        Assert.True(exit == 2, $"exit {exit}: {stdout}{stderr}");
        Assert.Equal([$"error: could not compare 0123456789ab with {tip[..12]}: GitHub does not know both or finds no history they share (HTTP 404); this run merged nothing"], Lines(stderr));
        Assert.Empty(_s.GitHub.Writes);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a SHA GitHub does not know is refused as not the PR's head")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (a SHA GitHub does not know is refused as not the PR's head)")]
    public void AShaGitHubNeverSaw_IsNotThePrsHead()
    {
        _s.GitHub.On("GET", Compare(Stale, Tip), NotFound());

        var (exit, _, stderr) = _s.Merge(sha: Stale);

        Assert.Equal(1, exit);
        Assert.StartsWith("refused: PR #7 head is 0123456789ab, not the pinned 666666666666", stderr, StringComparison.Ordinal);
        Assert.Empty(_s.GitHub.Writes);
    }

    // GitHub did move the ref and a later merge landed on top; only the answer was lost.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Trap("a merge that landed was reported as nothing merged, because its answer was lost and GitHub could not compare the new tip")]
    [Trait("Job", "trap: DYD-4802 (a merge that landed was reported as nothing merged, because its answer was lost and GitHub could not compare the new tip)")]
    [InlineData("diverged")]
    [InlineData("behind")]
    [InlineData(null)]
    public void AfterALostAnswer_TheMergeMayHaveLanded(string? withTheMerge)
    {
        ArrangeAMove(Gh(200, "", exit: 1, error: "unexpected EOF", graphQl: true), withTheMerge, withTheHead: null);

        var (exit, stdout, stderr) = _s.Merge();

        Assert.True(exit == 2, $"exit {exit}: {stdout}{stderr}");
        Assert.StartsWith("error: GitHub gave no clear answer to the move of feature/x to the merge commit: ", stderr, StringComparison.Ordinal);
        Assert.EndsWith(MayHaveLanded, stderr.TrimEnd(), StringComparison.Ordinal);
        Assert.DoesNotContain("nothing merged", stderr);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Trap("a move GitHub refused lost its reason, because GitHub could not compare the new tip")]
    [Trait("Job", "trap: DYD-4802 (a move GitHub refused lost its reason, because GitHub could not compare the new tip)")]
    [InlineData("diverged", null, 2, "error: GitHub refused to move feature/x to the merge commit: Bad credentials (HTTP 401)")]
    [InlineData(null, null, 2, "error: GitHub refused to move feature/x to the merge commit: Bad credentials (HTTP 401)")]
    [InlineData(null, "diverged", 1, "refused: feature/x moved or no longer exists on acme/widgets; nothing merged - rerun")]
    public void AfterARefusal_GitHubsReasonStays(string? withTheMerge, string? withTheHead, int expected, string said)
    {
        ArrangeAMove(Gh(401, """{ "message": "Bad credentials" }""", exit: 1, error: "gh: Bad credentials (HTTP 401)", graphQl: true), withTheMerge, withTheHead);

        var (exit, _, stderr) = _s.Merge();

        Assert.Equal((expected, said), (exit, Lines(stderr).Single()));
    }

    private void ArrangeAMove(GitHubReply answer, string? withTheMerge, string? withTheHead)
    {
        _s.FastForwardEligible();
        _s.GitHub.On("POST", "graphql", answer);
        _s.GitHub.On("GET", Branch, Reply(200, _s.BranchJson), Reply(200, BranchAt(Moved)));
        _s.GitHub.On("GET", Compare(MergeSha, Moved), Relation(withTheMerge));
        _s.GitHub.On("GET", Compare(Sha, Moved), Relation(withTheHead));
    }

    // GitHub says there is nothing to merge, or that the PR is merged; the comparison that would show it does not come.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Trap("a target GitHub could not compare was said not to hold the head")]
    [Trait("Job", "trap: DYD-4802 (a target GitHub could not compare was said not to hold the head)")]
    [InlineData(true)]
    [InlineData(false)]
    public void WhatGitHubSaysIsMerged_IsUnknown_NotAbsent(bool afterTheAttempt)
    {
        if (afterTheAttempt)
            _s.GitHub.On("POST", Merges, Gh(204, ""));
        else
            _s.GitHub.On("GET", Pulls, Reply(200, MergedPull()));
        _s.GitHub.On("GET", Compare(Sha, Tip), afterTheAttempt ? [Relation("diverged"), NotFound()] : [NotFound()]);

        var (exit, stdout, stderr) = _s.Merge();

        Assert.True(exit == 2, $"exit {exit}: {stdout}{stderr}");
        var said = afterTheAttempt ? "GitHub answered a moment ago that feature/x already holds PR #7" : "GitHub says PR #7 is merged";
        Assert.Equal([$"error: {said}, but could not compare its reviewed head 0123456789ab with feature/x at 111111111111 (HTTP 404), "
            + "so whether it landed is unknown; rerun in a minute, and if that says the same, compare what landed with the reviewed head and get a Review of any difference"],
            Lines(stderr));
        Assert.Equal(3, _s.Waits.Count);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a comparison GitHub can make only a moment later still counts")]
    [Trait("Job", "contract: DYD-903 (a comparison GitHub can make only a moment later still counts)")]
    public void AComparisonThatComesLate_StillCounts()
    {
        _s.GitHub.On("POST", Merges, Gh(204, ""));
        _s.GitHub.On("GET", Compare(Sha, Tip), Relation("diverged"), NotFound(), Relation("ahead"));

        var (exit, stdout, stderr) = _s.Merge();

        Assert.True(exit == 0, stderr);
        Assert.Equal(["already integrated (no new merge commit): PR #7 (0123456789ab) is in feature/x"], Lines(stdout));
        Assert.Single(_s.Waits);
    }
}

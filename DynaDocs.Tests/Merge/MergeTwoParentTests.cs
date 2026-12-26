namespace DynaDocs.Tests.Merge;

using System.Text.Json.Nodes;
using DynaDocs.Services.Merge;
using DynaDocs.Utils;
using Dytest.TestTags;
using static FakeGitHub;
using static MergeScenario;

/// <summary>
/// The merge where GitHub would fast-forward, the pin an ancestor of the SHA
/// (dydo/reference/dydo-commands-delivery.md, "Then it merges"; DR 061 §3 and the POST-window
/// Consequence): <c>dydo merge</c> writes a two-parent commit, the SHA's tree on parents the pin and
/// the SHA, and moves the base atomically only if it is still at the pin: GraphQL <c>updateRefs</c>
/// with <c>beforeOid</c> the pin, without force. <see cref="TargetBranch"/> keeps the ref as GitHub does.
/// </summary>
[Collection("Integration")]
public sealed class MergeTwoParentTests : IDisposable
{
    private const string Commits = Repo + "/git/commits";
    private const string Receipt = "merged PR #7 (0123456789ab) into feature/x at 111111111111 as 333333333333; PR marked merged: yes";

    private readonly MergeScenario _s = new();

    public void Dispose() => _s.Dispose();

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("where GitHub would fast-forward, a two-parent commit lands on the pin through an unforced updateRefs from the pin")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (where GitHub would fast-forward, a two-parent commit lands on the pin through an unforced updateRefs from the pin)")]
    public void APinInTheShasHistory_LandsATwoParentCommit()
    {
        var target = _s.FastForwardEligible();

        var (exit, stdout, stderr) = _s.Merge();

        Assert.True(exit == 0, stderr);
        Assert.Equal([Receipt], Lines(stdout));
        Assert.Equal(MergeSha, target.Tip);
        Assert.DoesNotContain(_s.GitHub.Writes, write => write.Path == Merges);
        var commit = Assert.Single(_s.GitHub.Writes, write => write.Path == Commits).Body!;
        Assert.Equal(Tree, commit["tree"]!.GetValue<string>());
        Assert.Equal([Tip, Sha], commit["parents"]!.AsArray().Select(parent => parent!.GetValue<string>()));
        Assert.Equal($"Merge pull request #7 from acme/tauntphoenix/dyd-1-frame\n\nWidgets get a frame\n\nDydo-Merge: dydo {DydoVersion.Build}\n"
            + $"Reviewed-Candidate: {Sha}\nTarget-Tip: {Tip}\nReview: DYD-9 {FakeReviews.CommentUrl}", commit["message"]!.GetValue<string>());
        var move = Assert.Single(_s.GitHub.Writes, write => write.Path == "graphql").Body!["variables"]!["input"]!;
        Assert.Equal(RepositoryId, move["repositoryId"]!.GetValue<string>());
        var update = move["refUpdates"]!.AsArray().Single()!;
        Assert.Equal((TargetBranch.RefName, Tip, MergeSha, false),
            (update["name"]!.GetValue<string>(), update["beforeOid"]!.GetValue<string>(), update["afterOid"]!.GetValue<string>(), update["force"]!.GetValue<bool>()));
    }

    // DYD-523 review round 1: an unforced fast-forward would still have taken a tip moved into the SHA's history.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a base that moved meanwhile, even into the SHA's history, fails the move and is refused, nothing merged"), Trap("a base that moved into the history of the merge was moved on unseen")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (a base that moved meanwhile, even into the SHA's history, fails the move and is refused, nothing merged); trap: DYD-523 r1")]
    [InlineData(true)]
    [InlineData(false)]
    public void ABaseThatMovedBeforeTheRefMove_IsRefused(bool movedIntoTheShasHistory)
    {
        var target = _s.FastForwardEligible(
            movedIntoTheShasHistory ? new() { [Moved] = [Tip], [Sha] = [Moved] } : new() { [Moved] = [Tip], [Sha] = [Tip] },
            landsMeanwhile: Moved);

        var (exit, stdout, stderr) = _s.Merge();

        Assert.Equal(1, exit);
        Assert.StartsWith("refused: feature/x moved or no longer exists on acme/widgets; nothing merged", stderr, StringComparison.Ordinal);
        Assert.Empty(stdout);
        Assert.Equal(Moved, target.Tip);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a base gone before the ref move is refused, nothing merged")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (a base gone before the ref move is refused, nothing merged)")]
    public void ABaseGoneBeforeTheRefMove_IsRefused()
    {
        _s.FastForwardEligible();
        _s.GitHub.On("POST", "graphql", Reply(200, """{ "data": { "updateRefs": null }, "errors": [ { "message": "A ref update was rejected" } ] }"""));
        _s.GitHub.On("GET", Branch, Reply(200, _s.BranchJson), Reply(404, """{ "message": "Branch not found" }"""));

        var (exit, _, stderr) = _s.Merge();

        Assert.Equal(1, exit);
        Assert.StartsWith("refused: feature/x moved or no longer exists on acme/widgets; nothing merged", stderr, StringComparison.Ordinal);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a failed move with the base still at the pin is a tool error with GitHub's message")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (a failed move with the base still at the pin is a tool error with GitHub's message)")]
    [InlineData(200, """{ "data": { "updateRefs": null }, "errors": [ { "message": "Repository rule violations found" } ] }""", "Repository rule violations found")]
    [InlineData(200, """{ "data": { "updateRefs": null }, "errors": [ { "message": "one" }, { "type": "FORBIDDEN" } ] }""", "one; an unnamed error")]
    [InlineData(200, """{ "data": { "updateRefs": { "clientMutationId": null } }, "errors": [ { "message": "partial" } ] }""", "partial")]
    [InlineData(401, """{ "message": "Bad credentials" }""", "Bad credentials (HTTP 401)")]
    public void AFailedMoveFromAnUnmovedBase_IsAToolError(int status, string json, string message)
    {
        var target = _s.FastForwardEligible();
        // gh exits 1 on every one of these, a whole 200 with errors included.
        _s.GitHub.On("POST", "graphql", Gh(status, json, exit: 1, error: "gh: said elsewhere", graphQl: true));

        var (exit, stdout, stderr) = _s.Merge();

        Assert.Equal(2, exit);
        Assert.StartsWith("error: GitHub refused to move feature/x to the merge commit", stderr, StringComparison.Ordinal);
        Assert.Contains(message, stderr);
        Assert.Empty(stdout);
        Assert.Equal(Tip, target.Tip);
    }

    // GitHub may have moved the ref before the answer was lost, whether the read after it lags or fails.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Trap("a move whose answer was lost was reported as refused, or not at all")]
    [Trait("Job", "trap: DYD-3856 1 (a move whose answer was lost was reported as refused, or not at all)")]
    [InlineData(200, """{ "data": null }""", true)]
    [InlineData(200, "", true, "GitHub answered HTTP 200, but gh ended with an error: unexpected EOF")]
    [InlineData(500, """{ "data": { "updateRefs": { "clientMutationId": null } } }""", true)]
    [InlineData(502, """{ "message": "Bad Gateway" }""", true)]
    [InlineData(0, null, true)]
    [InlineData(0, null, false)]
    [InlineData(502, """{ "data": null, "errors": [ { "message": "Something went wrong" } ] }""", true, "Something went wrong (HTTP 502)")]
    public void ALostMoveAnswer_SaysTheMergeMayHaveLanded(int status, string? json, bool readable, string said = "")
    {
        _s.FastForwardEligible();
        _s.GitHub.On("POST", "graphql", json switch { null => Reply(status), "" => Gh(status, "", exit: 1, error: "unexpected EOF", graphQl: true), _ => Reply(status, json) });
        if (!readable)
            _s.GitHub.On("GET", Branch, Reply(200, _s.BranchJson), Reply(0));

        var (exit, stdout, stderr) = _s.Merge();

        Assert.Equal(2, exit);
        Assert.StartsWith(readable ? "error: GitHub gave no clear answer to the move of feature/x to the merge commit: " : "error: could not read feature/x: network down; ", stderr, StringComparison.Ordinal);
        Assert.EndsWith("may have landed - rerun, which says whether it did", stderr.TrimEnd(), StringComparison.Ordinal);
        Assert.Contains(said, stderr);
        Assert.Empty(stdout);
    }

    // GitHub did move the ref; only its answer and what could be read after it were lost.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Trap("a merge that landed was reported as nothing merged, because its answer was lost and the branch could not be found after it")]
    [Trait("Job", "trap: DYD-4802 (a merge that landed was reported as nothing merged, because its answer was lost and the branch could not be found after it)")]
    [InlineData("the branch reads as gone")]
    [InlineData("a later tip that cannot be compared with the merge")]
    [InlineData("a later tip whose second comparison fails")]
    public void ALandedMoveWhoseAnswerWasLost_NeverReadsAsNothingMerged(string after)
    {
        _s.FastForwardEligible();
        var server = new FakeGitHub();
        var target = new TargetBranch(server, new() { [Sha] = [Tip] });
        _s.GitHub.On("POST", Commits, body => server.Send("POST", Commits, body));
        _s.GitHub.On("POST", "graphql", body =>
        {
            server.Send("POST", "graphql", body);
            return Gh(200, "", exit: 1, error: "unexpected EOF", graphQl: true);
        });
        var notFound = Gh(404, """{ "message": "Not Found" }""", exit: 1, error: "gh: Not Found (HTTP 404)");
        _s.GitHub.On("GET", Branch, Reply(200, _s.BranchJson), after == "the branch reads as gone" ? notFound : Reply(200, BranchAt(Moved)));
        _s.GitHub.On("GET", Compare(MergeSha, Moved), after == "a later tip whose second comparison fails" ? Reply(200, """{ "status": "diverged" }""") : notFound);
        _s.GitHub.On("GET", Compare(Sha, Moved), after == "a later tip whose second comparison fails" ? Reply(0) : Reply(200, """{ "status": "diverged" }"""));

        var (exit, stdout, stderr) = _s.Merge();

        Assert.Equal(MergeSha, target.Tip);
        Assert.True(exit == 2, $"exit {exit}: {stdout}{stderr}");
        Assert.EndsWith("the merge may have landed - rerun, which says whether it did", stderr.TrimEnd(), StringComparison.Ordinal);
        Assert.DoesNotContain("nothing merged", stderr);
    }

    // What GitHub refused stays refused, with its reason, whatever the read after it gives.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Trap("a move GitHub refused was said to have perhaps landed, because the read after it failed")]
    [Trait("Job", "trap: DYD-4803 (a move GitHub refused was said to have perhaps landed, because the read after it failed)")]
    [InlineData(0, 2, "error: GitHub refused to move feature/x to the merge commit: Bad credentials (HTTP 401)")]
    [InlineData(404, 1, "refused: feature/x moved or no longer exists on acme/widgets; nothing merged - rerun")]
    public void ARefusedMove_StaysRefused_WhateverIsReadAfterIt(int reread, int exit, string said)
    {
        _s.FastForwardEligible();
        _s.GitHub.On("POST", "graphql", Gh(401, """{ "message": "Bad credentials" }""", exit: 1, error: "gh: Bad credentials (HTTP 401)", graphQl: true));
        _s.GitHub.On("GET", Branch, Reply(200, _s.BranchJson), Reply(reread));

        var (actual, _, stderr) = _s.Merge();

        Assert.Equal((exit, said), (actual, Lines(stderr).Single()));
    }

    // DYD-535 was found on this path: GitHub had not yet marked the PR merged after the hand-built merge moved the ref.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("after the hand-built merge, PR marked merged: yes, pending after about four seconds of rereads, or unverified; never no"), Trap("a hand-built merge GitHub had not marked yet was reported as not merged")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (after the hand-built merge, PR marked merged: yes, pending after about four seconds of rereads, or unverified; never no); trap: DYD-535")]
    [InlineData("marked at once", "yes", 0)]
    [InlineData("marked on the third reread", "yes", 2)]
    [InlineData("never marked", "pending", 3)]
    [InlineData("reread fails", "unverified", 0)]
    [InlineData("reread fails after not yet", "unverified", 1)]
    public void AfterTheHandBuiltMerge_TheReceiptSaysWhatGitHubShows(string rereads, string marked, int pauses)
    {
        var target = _s.FastForwardEligible();
        MergeLandingTests.ArrangeRereads(_s, rereads);

        var (exit, stdout, stderr) = _s.Merge();

        Assert.True(exit == 0, stderr);
        Assert.Equal([Receipt[..^"yes".Length] + marked], Lines(stdout));
        MergeLandingTests.AssertRereads(_s.Waits, pauses, marked);
        Assert.Equal(MergeSha, target.Tip);
        Assert.Equal(["POST git/commits", "POST graphql"],
            _s.GitHub.Writes.Select(write => $"{write.Method} {(write.Path == Commits ? "git/commits" : write.Path)}"));
    }

    // The re-read finds the ref on the merge commit: the move landed, though its answer was lost.
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a merge that succeeded exits 0, read from the ref when the move's answer was lost")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (a merge that succeeded exits 0, read from the ref when the move's answer was lost)")]
    public void AMoveWhoseAnswerWasLostButLanded_IsMerged()
    {
        _s.FastForwardEligible();
        _s.GitHub.On("POST", "graphql", Reply(0));
        _s.GitHub.On("GET", Branch, Reply(200, _s.BranchJson), Reply(200, BranchAt(MergeSha)));

        var (exit, stdout, stderr) = _s.Merge();

        Assert.True(exit == 0, stderr);
        Assert.Equal([Receipt], Lines(stdout));
    }

    // Another merge landed on top before the re-read: the ref holds the merge commit without being at it.
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a move whose answer was lost is read as landed when the ref holds it under a later merge, never as nothing merged")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (a move whose answer was lost is read as landed when the ref holds it under a later merge, never as nothing merged)")]
    public void AMoveWhoseAnswerWasLost_UnderALaterMerge_IsMerged()
    {
        _s.FastForwardEligible();
        _s.GitHub.On("POST", "graphql", Reply(0));
        _s.GitHub.On("GET", Branch, Reply(200, _s.BranchJson), Reply(200, BranchAt(Moved)));
        _s.GitHub.On("GET", Compare(MergeSha, Moved), Reply(200, """{ "status": "ahead" }"""));

        var (exit, stdout, stderr) = _s.Merge();

        Assert.True(exit == 0, stderr);
        Assert.Equal([Receipt], Lines(stdout));
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("the pin only refuses: every write targets the PR's base on the pin, and a pin off the tip writes nothing"), Trap("a pin off the tip still led to a write")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (the pin only refuses: every write targets the PR's base on the pin, and a pin off the tip writes nothing); trap: DYD-523")]
    [InlineData(false, Tip, 0)]
    [InlineData(true, Tip, 0)]
    [InlineData(false, Stale, 1)]
    [InlineData(true, Stale, 1)]
    public void EveryWrite_TargetsTheBaseOnThePin(bool twoParent, string pin, int expected)
    {
        if (twoParent)
            _s.FastForwardEligible();
        _s.PullJson["base"]!["sha"] = pin;

        var (exit, _, _) = _s.Merge(pin: pin);

        Assert.Equal(expected, exit);
        var writes = _s.GitHub.Writes.ToList();
        Assert.Equal(expected == 0, writes.Count > 0);
        Assert.All(writes, write => Assert.True(write switch
        {
            ("POST", Merges, var body) => Text(body, "base") == Target && Text(body, "head") == Sha,
            ("POST", Commits, var body) => body!["parents"]!.AsArray()[0]!.GetValue<string>() == Tip,
            ("POST", "graphql", var body) => body!["variables"]!["input"]!["refUpdates"]![0] is JsonObject update
                && Text(update, "name") == TargetBranch.RefName && Text(update, "beforeOid") == Tip,
            _ => false
        }, $"{write.Method} {write.Path}"));
    }

    private static string? Text(JsonObject? body, string name) => body?[name]?.GetValue<string>();
}

namespace DynaDocs.Tests.Merge;

using System.Text.Json.Nodes;
using DynaDocs.Commands;
using DynaDocs.Services.Merge;
using Dytest.TestTags;
using static FakeGitHub;
using static MergeScenario;

/// <summary>
/// <c>dydo merge</c> into master without the user's click (4.0.0 spec R26, R29, N6): the evidence it needs, the
/// second look right before landing, and what it says it did not check.
/// </summary>
[Collection("Integration")]
public sealed class MasterRouteTests : MasterMerge
{
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a two-way PR into master with whole evidence merges, dry run and real, and what DYTEST covers is said")]
    [Trait("Job", "contract: 4.0.0 spec R26 (a two-way PR into master with whole evidence merges, dry run and real, and what DYTEST covers is said)")]
    public void ATwoWayPrWithWholeEvidence_LandsOnMaster()
    {
        var dry = _m.Merge(dryRun: true);
        Assert.True(dry.Exit == 0, dry.Stderr);
        Assert.StartsWith("note: not covered by DYTEST: ", _m.Scenario.DytestNote, StringComparison.Ordinal);
        Assert.Equal([$"would merge {_m.Head[..12]} into master at {_m.Tip[..12]} (PR #7)"], Lines(dry.Stdout));
        Assert.Empty(_m.GitHub.Writes);

        AssertLands();
        Assert.StartsWith("note: not covered by DYTEST: ", _m.Scenario.DytestNote, StringComparison.Ordinal);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a change to covered source lands on master only on a DYTEST green, as on a feature branch")]
    [Trait("Job", "contract: 4.0.0 spec R23, R26 (covered source needs a DYTEST green for master too)")]
    public void ACoveredChangeWithoutAGreen_IsRefusedForMasterToo()
    {
        _m.CommitOn(Master, "the profile", ("dytest.profile.json", """{ "registry": [{ "id": "app" }], "gate": { "enabled": true, "sources": [{ "pattern": "*.cs", "owners": ["app"] }] } }"""));
        _m.MergeInto("ticket", Master);
        _m.CommitOn("ticket", "covered work", ("Widget.cs", "one\n"));
        _m.Scenario.Dytest = arguments => new DytestReply(2,
            $$"""{ "schema": "dytest.gate-receipt/v1", "status": "missing", "tree": "{{arguments[3]}}", "reason": "no evidence" }""", "");

        var refusal = AssertRefused("refused: the PR changes source DYTEST covers (Widget.cs), and DYTEST holds no green for the combined tree ");

        Assert.Contains($"dydo test gate --base {_m.Tip} --feature app", refusal, StringComparison.Ordinal);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("the review and CI rules of a feature merge hold for master too")]
    [Trait("Job", "contract: 4.0.0 spec R26 (the review and CI rules of a feature merge hold for master too)")]
    [InlineData("no PASS", "refused: PR #7's Independent review holds no PASS for candidate")]
    [InlineData("a FAIL beside the PASS", "refused: the review section also holds a FAIL for")]
    [InlineData("a Review that is not Done", "refused: Review DYD-9 is In Review, not Done")]
    [InlineData("red CI", "refused: checks on")]
    [InlineData("no CI", "refused: no checks reported on")]
    [InlineData("a check master requires is missing", "refused: checks on")]
    public void WithoutThatEvidence_ItIsRefused(string missing, string refusal)
    {
        var suites = Suites.Replace(Sha, _m.Head);
        switch (missing)
        {
            case "no PASS":
                _m.Reviewed = _m.Base;
                break;
            case "a FAIL beside the PASS":
                _m.Verdicts = $"FAIL - rubric/type: code; candidate {_m.Head}; base {_m.Base}";
                break;
            case "a Review that is not Done":
                _m.Scenario.Reviews.State = new() { ["name"] = "In Review", ["type"] = "started" };
                break;
            case "red CI":
                _m.Arrange = () => _m.GitHub.On("GET", suites, Reply(200, SuitePage(Suite("GitHub Actions", "completed", "failure"))));
                break;
            case "no CI":
                _m.Arrange = () => _m.GitHub.On("GET", suites, Reply(200, SuitePage()));
                break;
            default:
                _m.Arrange = () => _m.GitHub.On("GET", _m.RulesPath,
                    Reply(200, """[{ "type": "required_status_checks", "parameters": { "required_status_checks": [{ "context": "gate" }] } }]"""));
                break;
        }

        AssertRefused(refusal);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a PASS that names no base in full says nothing sure of what it was judged against, so master refuses it")]
    [Trait("Job", "contract: 4.0.0 spec R26 (a PASS that names no base in full says nothing sure of what it was judged against, so master refuses it)")]
    [InlineData(false)]
    [InlineData(true)]
    public void APassWithoutAFullBase_IsRefused(bool shortened)
    {
        _m.Arrange = () =>
        {
            var pull = ServedPull();
            pull["body"] = _m.Lead + Body(PassLine(_m.Head, reviewBase: shortened ? _m.Tip[..12] : null));
            _m.Scenario.PullJson["body"] = pull["body"]!.DeepClone();
            _m.GitHub.On("GET", Pulls, Reply(200, pull));
        };

        AssertRefused($"refused: the PASS for {_m.Head[..12]} names no base by its full SHA");
    }

    // The head's CI ran on the head's own tree. That is the tree master gets only while the head holds master's tip.
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("gates are green on the combined tree with current master only when the head holds it; a clean sync keeps the PASS")]
    [Trait("Job", "contract: 4.0.0 spec R26, R29 (gates are green on the combined tree with current master only when the head holds it; a clean sync keeps the PASS)")]
    public void AHeadBehindMaster_IsRefusedUntilItSyncs()
    {
        _m.Reviewed = _m.Head;
        _m.CommitOn(Master, "another landing", ("other.txt", "other\n"));

        var refusal = AssertRefused($"refused: {_m.Head[..12]} does not hold master's tip {_m.Tip[..12]}");
        Assert.Contains("merge origin/master into the branch, wait for its CI and rerun", refusal);

        _m.MergeInto("ticket", Master);
        AssertLands();
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("master that moves after the checks keeps the merge out, and nothing lands")]
    [Trait("Job", "contract: 4.0.0 spec R29 (master that moves after the checks keeps the merge out, and nothing lands)")]
    public void MasterThatMovesBeforeTheLanding_KeepsTheMergeOut()
    {
        _m.Arrange = () =>
        {
            _m.GitHub.On("GET", _m.BranchPath, Reply(200, BranchAt(_m.Tip)), Reply(200, BranchAt(Moved)));
            _m.GitHub.On("GET", Compare(_m.Head, Moved), Reply(200, """{ "status": "diverged" }"""));
            _m.GitHub.On("GET", Compare(MergeSha, Moved), Reply(200, """{ "status": "diverged" }"""));
            _m.GitHub.On("POST", "graphql", Reply(200, """{ "data": { "updateRefs": null }, "errors": [ { "message": "A ref update was rejected" } ] }"""));
        };

        var (exit, stdout, stderr) = _m.Merge();

        Assert.True(exit == 1, $"exit {exit}: {stdout}{stderr}");
        Assert.StartsWith("refused: master moved or no longer exists on acme/widgets; nothing merged", stderr, StringComparison.Ordinal);
        Assert.DoesNotContain(_m.GitHub.Writes, write => write.Path == Merges);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a PR that changes while the checks run is not the one they judged")]
    [Trait("Job", "contract: 4.0.0 spec R27, R29 (a PR that changes while the checks run is not the one they judged)")]
    [InlineData("its door")]
    [InlineData("its base")]
    [InlineData("back to a draft")]
    public void APrThatChangesDuringTheChecks_IsRefused(string change)
    {
        _m.Arrange = () =>
        {
            var pull = ServedPull();
            var changed = pull.DeepClone();
            switch (change)
            {
                case "its door":
                    changed["body"] = pull["body"]!.GetValue<string>().Replace(TwoWay, "**Door:** one-way: it migrates data");
                    break;
                case "its base":
                    changed["base"]!["ref"] = "feature/x";
                    break;
                default:
                    changed["draft"] = true;
                    break;
            }
            _m.GitHub.On("GET", Pulls, Reply(200, pull), Reply(200, changed));
        };

        var (exit, stdout, stderr) = _m.Merge();

        Assert.True(exit == 1, $"exit {exit}: {stdout}{stderr}");
        Assert.StartsWith("refused: PR #7 changed while it was checked; nothing merged - rerun", stderr, StringComparison.Ordinal);
        Assert.Empty(_m.GitHub.Writes);
    }

    // A person's click, or a merge by hand, is not this command's landing.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a rerun after the landing is already integrated, exit 0; a merge the command did not make is exit 2")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge, a SHA already in the base first (a rerun after the landing is already integrated, exit 0; a merge the command did not make is exit 2)")]
    [InlineData(true)]
    [InlineData(false)]
    public void ARerunAfterTheLanding_SaysWhoseMergeItWas(bool own)
    {
        var (pin, head) = (_m.Tip, _m.Head);
        _m.Run("switch", Master);
        _m.Run("merge", "--no-ff", "-m", "Merge pull request #7 from acme/tauntphoenix/dyd-1-frame" + (own ? $"\n\nTarget-Tip: {pin}" : ""), "ticket");
        _m.Serve(_m.Tip, head);
        var closed = ServedPull();
        closed["state"] = "closed";
        closed["merged"] = true;
        _m.GitHub.On("GET", Pulls, Reply(200, closed));

        var (exit, stdout, stderr) = _m.Dydo(pin, head);

        Assert.True(exit == (own ? 0 : 2), $"exit {exit}: {stdout}{stderr}");
        Assert.StartsWith(own ? "already integrated (no new merge commit): PR #7" : "error: master already holds", own ? stdout : stderr, StringComparison.Ordinal);
        Assert.Empty(_m.GitHub.Writes);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a landing PR lands on its own review of the feature branch's head, and the unseen walkthrough is said")]
    [Trait("Job", "contract: 4.0.0 spec N6 (a landing PR lands on its own review of the feature branch's head, and the unseen walkthrough is said)")]
    public void AFeatureBranchOfManyMergedPrs_LandsOnItsOwnReview()
    {
        _m.HeadRef = "feature/x";
        foreach (var part in new[] { "one", "two", "three" })
        {
            _m.Run("switch", "-c", part, "ticket");
            _m.Commit($"part {part}", ($"{part}.txt", $"{part}\n"));
            _m.MergeInto("ticket", part);
        }

        const string walkthrough = "note: not checked: the user's acceptance of feature/x at its landing walkthrough, which comes before this merge";
        Assert.Contains(walkthrough, Lines(_m.Merge(dryRun: true).Stdout));
        Assert.Contains(walkthrough, AssertLands());
    }

    // The steps' usual last push would land the restore on the feature branch without a PR or a review.
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a landing reverted on master is refused, and its steps push to a branch of their own, never to the feature branch")]
    [Trait("Job", "contract: 4.0.0 spec R22 (a landing reverted on master is refused, and its steps push to a branch of their own, never to the feature branch)")]
    public void ARevertedLanding_IsNotRestoredOntoTheFeatureBranchDirectly()
    {
        _m.HeadRef = "feature/x";
        _m.Run("switch", Master);
        _m.Run("merge", "--no-ff", "-m", "Merge pull request #6 from acme/feature/x", "ticket");
        _m.Run("revert", "--no-edit", "-m", "1", "HEAD");
        var revert = _m.Tip;
        _m.CommitOn("ticket", "repair", ("repair.txt", "repair\n"));

        var refusal = AssertRefused("refused: master reverted commits this branch builds on");

        Assert.Contains($"  git push origin HEAD:refs/heads/restore-{revert[..12]}", Lines(refusal));
        Assert.Contains("open a PR from it into feature/x", refusal);
        Assert.DoesNotContain("HEAD:refs/heads/feature/x", refusal);

        _m.RunPrintedSteps(refusal);
        Assert.Equal(_m.Head, _m.Run("rev-parse", "origin/feature/x"));
        _m.MergeInto("ticket", $"origin/restore-{revert[..12]}");
        AssertLands();
        Assert.Equal(("ticket", "repair"), (_m.Run("show", "ticket:ticket.txt"), _m.Run("show", "ticket:repair.txt")));
    }

    // What lands is the head against master's tip; what was reviewed is the commit against the base its PASS names.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("the review saw all that lands"), Trap("a sync that drops master's work, passed against an older base, took that work off master")]
    [Trait("Job", "contract: 4.0.0 spec R26 (the review saw all that lands); trap: DYD-4036 a sync that drops master's work, passed against an older base, took that work off master")]
    [InlineData("-s ours")]
    [InlineData("resolved by hand")]
    public void ASyncThatDropsMastersWork_IsRefusedWithoutAReviewAgainstThatMaster(string sync)
    {
        var old = _m.Tip;
        _m.CommitOn(Master, "another landing", ("other.txt", "other\n"));
        _m.Run("switch", "ticket");
        if (sync == "-s ours")
        {
            _m.Run("merge", "-s", "ours", "--no-edit", Master);
        }
        else
        {
            _m.Run("merge", "--no-ff", "--no-commit", Master);
            _m.Run("rm", "-q", "-f", "other.txt");
            _m.Run("commit", "-m", "merge master into ticket");
        }
        _m.ReviewedAgainst = old;

        AssertRefused($"refused: the PASS for {_m.Head[..12]} reviewed against {old[..12]}, but {_m.Head[..12]} already holds master up to {_m.Tip[..12]}");

        _m.ReviewedAgainst = _m.Tip;
        AssertLands();
    }

    // Of two merge bases git shows a reviewer one, and it may be the one that never held what the commit dropped.
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Trap("a commit with two merge bases dropped master's work, and a merge-base diff against the named base hid it")]
    [Trait("Job", "trap: DYD-4061 a commit with two merge bases dropped master's work, and a merge-base diff against the named base hid it")]
    public void APassOnACommitWithTwoMergeBases_IsRefusedUntilTheSyncedHeadIsReviewed()
    {
        _m.Run("branch", "side", Master);
        _m.CommitOn("side", "side work", ("side.txt", "side\n"));
        _m.CommitOn(Master, "one", ("one.txt", "one\n"));
        _m.MergeInto("ticket", Master);
        _m.Run("merge", "--no-ff", "--no-commit", "side");
        _m.Run("rm", "-q", "-f", "one.txt");
        _m.Run("commit", "-m", "merge side into ticket");
        var passed = _m.Head;
        _m.MergeInto(Master, "side");
        _m.MergeInto("ticket", Master);
        Assert.Equal(2, _m.Run("merge-base", "--all", passed, Master).Split('\n').Length);
        (_m.Reviewed, _m.ReviewedAgainst) = (passed, _m.Tip);

        AssertRefused($"refused: the PASS for {passed[..12]} is on a commit that shares more than one newest commit with master");

        (_m.Reviewed, _m.ReviewedAgainst) = (null, null);
        AssertLands();
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a PASS from before a clean sync names the master it was judged against, and stands")]
    [Trait("Job", "contract: 4.0.0 spec R24 (a PASS from before a clean sync names the master it was judged against, and stands)")]
    public void APassFromBeforeACleanSync_NamesTheOlderBaseAndLands()
    {
        (_m.Reviewed, _m.ReviewedAgainst) = (_m.Head, _m.Tip);
        _m.CommitOn(Master, "another landing", ("other.txt", "other\n"));
        _m.MergeInto("ticket", Master);

        AssertLands();
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a required check that names an app is green only by that app's run"), Trap("a commit status of the same name counted")]
    [Trait("Job", "contract: 4.0.0 spec R26 (a required check that names an app is green only by that app's run); trap: DYD-4037 a commit status of the same name counted")]
    [InlineData("a status", false)]
    [InlineData("another app's run", false)]
    [InlineData("the app's run", true)]
    public void ARequiredCheckOfAnApp_IsMetByThatAppAlone(string answer, bool lands)
    {
        _m.Arrange = () =>
        {
            _m.GitHub.On("GET", _m.RulesPath, Reply(200, """
                [{ "type": "required_status_checks", "parameters": { "required_status_checks": [{ "context": "gate", "integration_id": 15368 }] } }]
                """));
            var gate = Run("gate", "completed", "success");
            gate["app"] = new JsonObject { ["id"] = answer == "the app's run" ? 15368 : 1 };
            if (answer == "a status")
                _m.GitHub.On("GET", Statuses.Replace(Sha, _m.Head), Reply(200, StatusPage(Status("gate", "success"))));
            else
                _m.GitHub.On("GET", Runs.Replace(Sha, _m.Head), Reply(200, RunPage(gate)));
        };

        if (lands)
            AssertLands();
        else
            AssertRefused($"refused: checks on {_m.Head[..12]} are not green: gate from app 15368 missing");
    }

    // origin/HEAD is set in every ordinary clone.
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("the route is open where the local origin/HEAD names the default branch")]
    [Trait("Job", "contract: dydo-merge-into-master (the route is open where the local origin/HEAD names the default branch)")]
    public void AnOrdinaryClone_LandsOnMaster()
    {
        _m.Run("symbolic-ref", "refs/remotes/origin/HEAD", "refs/remotes/origin/master");

        AssertLands();
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a closed PR that never landed is refused")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (a closed PR that never landed is refused)")]
    public void AClosedPrThatNeverLanded_IsRefused()
    {
        _m.Arrange = () =>
        {
            var closed = ServedPull();
            closed["state"] = "closed";
            _m.GitHub.On("GET", Pulls, Reply(200, closed));
        };

        AssertRefused("refused: PR #7 is closed");
    }
}

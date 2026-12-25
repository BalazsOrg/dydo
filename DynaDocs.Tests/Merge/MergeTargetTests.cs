namespace DynaDocs.Tests.Merge;

using System.Text.Json.Nodes;
using DynaDocs.Services.Merge;
using Dytest.TestTags;
using static DynaDocs.Tests.Integration.PushedRepository;
using static FakeGitHub;
using static MergeScenario;

/// <summary>
/// What <c>dydo merge</c> merges into, and what (dydo/reference/dydo-commands-delivery.md: a closed PR
/// first, the PR, Base, Head, Target tip; DR 061 §1-§2 and its DYD-523 amendment). Every refusal exits
/// 1 with one <c>refused:</c> line and writes nothing to GitHub.
/// </summary>
[Collection("Integration")]
public sealed class MergeTargetTests : IDisposable
{
    private readonly MergeScenario _s = new();

    public void Dispose() => _s.Dispose();

    private void AssertRefused(string expected, (int Exit, string Stdout, string Stderr) run)
    {
        Assert.Equal(1, run.Exit);
        Assert.StartsWith(expected, run.Stderr, StringComparison.Ordinal);
        Assert.Empty(_s.GitHub.Writes);
    }

    // A PR whose base is another branch name: GitHub answers for that branch as it does for feature/x.
    private void Retarget(string name)
    {
        _s.PullJson["base"]!["ref"] = name;
        _s.GitHub.On("GET", $"{Repo}/branches/{name}", Reply(200, BranchAt(Tip)));
        _s.GitHub.On("GET", $"{Repo}/rules/branches/{name}?per_page=100&page=1", Reply(200, "[]"));
    }

    private void DefaultBranchIs(string name) =>
        _s.GitHub.On("GET", Repo, Reply(200, new JsonObject { ["full_name"] = "acme/widgets", ["default_branch"] = name, ["node_id"] = RepositoryId }));

    private void Closed(string status)
    {
        _s.PullJson["state"] = "closed";
        _s.PullJson["merged"] = true;
        _s.GitHub.On("GET", Compare(Sha, Tip), Reply(200, $$"""{ "status": "{{status}}" }"""));
    }

    #region A closed PR first

    // A rerun after a lost answer: the run's own merge moved the tip, so no pin is compared.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a closed PR whose SHA is in its feature base is already integrated, exit 0, whatever the pin")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (a closed PR whose SHA is in its feature base is already integrated, exit 0, whatever the pin)")]
    [InlineData("ahead", Tip)]
    [InlineData("ahead", Stale)]
    [InlineData("identical", Moved)]
    public void AClosedPrAlreadyInItsFeatureBase_IsAlreadyIntegrated(string status, string pin)
    {
        Closed(status);

        var (exit, stdout, stderr) = _s.Merge(pin: pin);

        Assert.True(exit == 0, stderr);
        Assert.Equal(["already integrated (no new merge commit): PR #7 (0123456789ab) is in feature/x"], Lines(stdout));
        Assert.Empty(_s.GitHub.Writes);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("any other closed PR, one GitHub does not say merged into its feature base, is refused")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (any other closed PR, one GitHub does not say merged into its feature base, is refused)")]
    [InlineData("not integrated")]
    [InlineData("base deleted")]
    [InlineData("base is the default branch")]
    [InlineData("base outside feature/*")]
    public void AnyOtherClosedPr_IsRefused(string why)
    {
        Closed(why == "not integrated" ? "diverged" : "ahead");
        if (why is "not integrated" or "base deleted")
            _s.PullJson["merged"] = false;
        switch (why)
        {
            case "base deleted":
                _s.GitHub.On("GET", Branch, Reply(404, """{ "message": "Branch not found" }"""));
                break;
            case "base is the default branch":
                DefaultBranchIs(Target);
                break;
            case "base outside feature/*":
                Retarget("develop");
                break;
        }

        AssertRefused("refused: PR #7 is closed", _s.Merge());
    }

    #endregion

    #region The PR

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("the PR is not a draft and not from a fork")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (the PR is not a draft and not from a fork)")]
    [InlineData("draft", "refused: PR #7 is a draft")]
    [InlineData("fork", "refused: PR #7 comes from mallory/widgets; dydo merge merges same-repository PRs only")]
    [InlineData("deleted fork", "refused: PR #7 comes from mallory:frame; dydo merge merges same-repository PRs only")]
    public void ADraftOrAForkPr_IsRefused(string pull, string refusal)
    {
        switch (pull)
        {
            case "draft":
                _s.PullJson["draft"] = true;
                break;
            case "fork":
                _s.PullJson["head"]!["repo"]!["full_name"] = "mallory/widgets";
                break;
            default:
                _s.PullJson["head"]!["repo"] = null;
                _s.PullJson["head"]!["label"] = "mallory:frame";
                break;
        }

        AssertRefused(refusal, _s.Merge(dryRun: true));
    }

    #endregion

    #region Base

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("feature/ and one or more segments that pass git's branch-name rule merge")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Base (feature/ and one or more segments that pass git's branch-name rule merge)")]
    [InlineData("feature/x")]
    [InlineData("feature/a/b")]
    [InlineData("feature/DYD-417_lane.A")]
    [InlineData("feature/9")]
    public void AFeatureBranch_IsMergedInto(string name)
    {
        Retarget(name);

        var (exit, stdout, stderr) = _s.Merge(dryRun: true);

        Assert.True(exit == 0, stderr);
        Assert.Equal([$"would merge 0123456789ab into {name} at 111111111111 (PR #7)"], Lines(stdout));
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("anything but feature/<segments> passing git check-ref-format is refused")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Base (anything but feature/<segments> passing git check-ref-format is refused)")]
    [InlineData("develop")]
    [InlineData("feature")]
    [InlineData("feature/")]
    [InlineData("Feature/x")]
    [InlineData("refs/heads/feature/x")]
    [InlineData("feature//x")]
    [InlineData("feature/x/")]
    [InlineData("feature/-x")]
    [InlineData("feature/_x")]
    [InlineData("feature/x/.y")]
    [InlineData("feature/a..b")]
    [InlineData("feature/x.lock")]
    [InlineData("feature/x@{-1}")]
    [InlineData("feature/../master")]
    [InlineData("feature/x\n")]
    public void ABaseOutsideTheFeaturePattern_IsRefused(string name)
    {
        Retarget(name);

        AssertRefused($"refused: PR #7 targets {name}; dydo merge merges only into feature/* branches", _s.Merge(dryRun: true));
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("any default branch but the one route's, and master or main where it is not the default, are refused, whatever the case")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Base (any default branch but the one route's, and master or main where it is not the default, are refused, whatever the case)")]
    [InlineData("feature/x", "feature/x", "refused: feature/x is this repository's default branch (feature/x)")]
    [InlineData("feature/x", "Feature/X", "refused: feature/x is this repository's default branch (Feature/X)")]
    [InlineData("master", "trunk", "refused: master is a default branch name (this repository's default is trunk)")]
    [InlineData("main", "trunk", "refused: main is a default branch name (this repository's default is trunk)")]
    [InlineData("Main", "trunk", "refused: Main is a default branch name (this repository's default is trunk)")]
    public void TheDefaultBranch_IsRefused(string name, string defaultBranch, string refusal)
    {
        Retarget(name);
        DefaultBranchIs(defaultBranch);

        AssertRefused(refusal, _s.Merge(dryRun: true));
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("the local origin/HEAD name is refused, whatever the case")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Base (the local origin/HEAD name is refused, whatever the case)")]
    [InlineData("feature/x")]
    [InlineData("FEATURE/X")]
    public void TheLocalOriginHeadsBranch_IsRefused(string originHead)
    {
        Git(_s.Root, "symbolic-ref", "refs/remotes/origin/HEAD", "refs/remotes/origin/" + originHead);

        AssertRefused($"refused: feature/x is this repository's default branch ({originHead})", _s.Merge(dryRun: true));
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("an unreadable default branch is refused")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Base (an unreadable default branch is refused)")]
    [InlineData(403, """{ "message": "Forbidden" }""")]
    [InlineData(200, """{ "full_name": "acme/widgets" }""")]
    [InlineData(200, """{ "full_name": "acme/widgets", "default_branch": "" }""")]
    [InlineData(0, null)]
    public void AnUnreadableDefaultBranch_IsRefused(int status, string? json)
    {
        _s.GitHub.On("GET", Repo, json == null ? Reply(status) : Reply(status, json));

        AssertRefused("refused: could not read acme/widgets's default branch from GitHub; this run merged nothing", _s.Merge(dryRun: true));
    }

    #endregion

    #region Head and the target tip

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("the PR head must equal the SHA")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Head (the PR head must equal the SHA)")]
    public void AHeadThatMovedPastTheReview_IsRefused()
    {
        _s.PullJson["head"]!["sha"] = "5555555555555555555555555555555555555555";

        AssertRefused("refused: PR #7 head is 555555555555, not the pinned 0123456789ab; if only clean syncs follow the reviewed commit, "
            + "rerun with --match-head-commit 5555555555555555555555555555555555555555; any other commit needs a Review of the head", _s.Merge(dryRun: true));
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("the branch ref's tip must equal the pin, dry run or real"), Trap("GitHub's stale base commit was taken for the branch's tip")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Target tip (the branch ref's tip must equal the pin, dry run or real); trap: DYD-523")]
    [InlineData(Stale, false, Tip)]
    [InlineData(Stale, true, Tip)]
    [InlineData(Moved, false, Moved)]
    [InlineData(Moved, true, Moved)]
    public void ABranchOffThePin_IsRefused(string pin, bool dryRun, string baseSha)
    {
        _s.PullJson["base"]!["sha"] = baseSha;

        AssertRefused($"refused: feature/x is at 111111111111, not the pinned {pin[..12]}; nothing merged - re-pin the target and re-contract",
            _s.Merge(dryRun: dryRun, pin: pin));
    }

    // DYD-523: the PR's base.sha kept a tip the branch had left; only the ref decides.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Trap("a stale PR base.sha with the pin on the actual ref lands onto the ref")]
    [Trait("Job", "trap: DYD-523 (a stale PR base.sha with the pin on the actual ref lands onto the ref)")]
    [InlineData(false)]
    [InlineData(true)]
    public void AStaleBaseShaWithThePinOnTheRef_LandsOnTheRef(bool twoParent)
    {
        var target = twoParent ? _s.FastForwardEligible() : null;
        _s.PullJson["base"]!["sha"] = Stale;

        var (exit, stdout, stderr) = _s.Merge(pin: Tip);

        Assert.True(exit == 0, stderr);
        Assert.StartsWith("merged PR #7 (0123456789ab) into feature/x at 111111111111 as 333333333333", stdout);
        if (target != null)
            Assert.Equal(MergeSha, target.Tip);
        else
            Assert.Equal(Target, Assert.Single(_s.GitHub.Writes).Body!["base"]!.GetValue<string>());
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a base gone before the checks is refused, nothing merged")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Target tip (a base gone before the checks is refused, nothing merged)")]
    public void ABaseGoneBeforeTheChecks_IsRefused()
    {
        _s.GitHub.On("GET", Branch, Reply(404, """{ "message": "Branch not found" }"""));

        AssertRefused("refused: feature/x moved or no longer exists on acme/widgets; nothing merged", _s.Merge(dryRun: true));
    }

    #endregion

    // The tip goes to git as an argument, where a value of another shape could read as an option.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Edge("a branch tip that is no full SHA is a tool error, and goes no further")]
    [Trait("Job", "edge: DYD-3858 (a branch tip that is no full SHA is a tool error, and goes no further)")]
    [InlineData("--upload-pack=other")]
    [InlineData("1111111")]
    public void ATipThatIsNoFullSha_IsAToolError(string tip)
    {
        _s.GitHub.On("GET", Branch, Reply(200, BranchAt(tip)));
        _s.GitHub.On("GET", Compare(Sha, tip), Reply(200, """{ "status": "ahead" }"""));

        var (exit, stdout, stderr) = _s.Merge();

        Assert.True(exit == 2, $"exit {exit}, expected 2: {stdout}{stderr}");
        Assert.Equal(["error: GitHub named no tip for feature/x"], Lines(stderr));
        Assert.Empty(_s.GitHub.Writes);
    }
}

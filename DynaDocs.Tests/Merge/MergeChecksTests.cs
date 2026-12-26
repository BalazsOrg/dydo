namespace DynaDocs.Tests.Merge;

using System.Text.Json.Nodes;
using DynaDocs.Services.Merge;
using Dytest.TestTags;
using static FakeGitHub;
using static MergeScenario;

/// <summary>
/// The checks rule of <c>dydo merge</c> (dydo/reference/dydo-commands-delivery.md, Checks; DR 061 §5),
/// through its dry run, which checks like a merge: every check suite, latest check run and legacy
/// status on the SHA, read to the last page, finished green; every required check present; the fixed
/// <c>blacksmith-sh</c> inert-app exception, and no ignored suite hidden.
/// </summary>
[Collection("Integration")]
public sealed class MergeChecksTests : IDisposable
{
    private const string NotGreen = "refused: checks on 0123456789ab are not green: ";
    private const string NoChecks = "refused: no checks reported on 0123456789ab; wait for CI, or this repo runs no CI for PRs into feature/x";
    private const string Ignored = "inert app blacksmith-sh (queued, no runs)";

    private readonly MergeScenario _s = new();

    public void Dispose() => _s.Dispose();

    private void SuitesAre(params JsonObject[] suites) => _s.GitHub.On("GET", Suites, Reply(200, SuitePage(suites)));

    private void RunsAre(params JsonObject[] runs) => _s.GitHub.On("GET", Runs, Reply(200, RunPage(runs)));

    private static JsonObject Blacksmith(string status = "queued", int runs = 0) => Suite("blacksmith.sh", status, null, runs, slug: "blacksmith-sh");

    private static JsonObject Actions(string? conclusion = "success") => Suite("GitHub Actions", "completed", conclusion);

    private void AssertGreen()
    {
        var (exit, _, stderr) = _s.Merge(dryRun: true);
        Assert.True(exit == 0, stderr);
    }

    private void AssertRefused(string refusal)
    {
        var (exit, _, stderr) = _s.Merge(dryRun: true);
        Assert.Equal(1, exit);
        Assert.Equal([refusal], Lines(stderr));
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("suites and runs finished success, neutral or skipped are green")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Checks (suites and runs finished success, neutral or skipped are green)")]
    [InlineData("success")]
    [InlineData("neutral")]
    [InlineData("skipped")]
    public void AGreenConclusion_Passes(string conclusion)
    {
        SuitesAre(Actions(conclusion));
        RunsAre(Run("build", "completed", conclusion));

        AssertGreen();
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("any other conclusion, or none, is not green")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Checks (any other conclusion, or none, is not green)")]
    [InlineData("failure", "build failure")]
    [InlineData("cancelled", "build cancelled")]
    [InlineData("timed_out", "build timed_out")]
    [InlineData("action_required", "build action_required")]
    [InlineData("stale", "build stale")]
    [InlineData("startup_failure", "build startup_failure")]
    [InlineData("exploded", "build exploded")]
    [InlineData(null, "build no conclusion")]
    public void ARunWithAnyOtherConclusion_IsNotGreen(string? conclusion, string problem)
    {
        RunsAre(Run("build", "completed", conclusion));

        AssertRefused(NotGreen + problem);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("an unfinished or unknown state refuses, whatever the suite's run count")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Checks (an unfinished or unknown state refuses, whatever the suite's run count)")]
    [InlineData("suite", "queued", 2)]
    [InlineData("suite", "in_progress", 0)]
    [InlineData("suite", "requested", 0)]
    [InlineData("suite", "mystery", 1)]
    [InlineData("run", "queued", 1)]
    [InlineData("run", "in_progress", 1)]
    [InlineData("run", "waiting", 1)]
    [InlineData("run", "mystery", 1)]
    public void AnUnfinishedCheck_IsNotGreen(string kind, string status, int runs)
    {
        if (kind == "suite")
            SuitesAre(Suite("GitHub Actions", status, null, runs));
        else
            RunsAre(Run("build", status, null));

        AssertRefused(NotGreen + (kind == "suite" ? "GitHub Actions " : "build ") + status);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("legacy commit statuses must be success")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Checks (legacy commit statuses must be success)")]
    [InlineData("pending")]
    [InlineData("failure")]
    [InlineData("error")]
    [InlineData("mystery")]
    public void ALegacyStatusThatIsNotSuccess_IsNotGreen(string state)
    {
        _s.GitHub.On("GET", Statuses, Reply(200, StatusPage(Status("ci/legacy", "success"), Status("ci/deploy", state))));

        AssertRefused(NotGreen + $"ci/deploy {state}");
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("every problem is named")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Checks (every problem is named)")]
    public void EveryProblem_IsNamed()
    {
        RunsAre(Run("build", "completed", "failure"), Run("lint", "completed", "success"), Run("e2e", "in_progress", null));

        AssertRefused(NotGreen + "build failure; e2e in_progress");
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("suites, runs and statuses are read to the last page")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Checks (suites, runs and statuses are read to the last page)")]
    [InlineData("suites")]
    [InlineData("runs")]
    [InlineData("statuses")]
    public void AProblemBeyondPageOne_IsRead(string list)
    {
        var (path, problem) = list switch
        {
            "suites" => (Suites, "late-ci failure"),
            "runs" => (Runs, "shard 100 failure"),
            _ => (Statuses, "ci/late error")
        };
        var page1 = list switch
        {
            "suites" => SuitePage([.. Enumerable.Range(0, 100).Select(_ => Actions())]),
            "runs" => RunPage([.. Enumerable.Range(0, 100).Select(i => Run($"shard {i}", "completed", "success"))]),
            _ => StatusPage([.. Enumerable.Range(0, 100).Select(i => Status($"ci/{i}", "success"))])
        };
        var page2 = list switch
        {
            "suites" => SuitePage(Suite("Late CI", "completed", "failure", slug: "late-ci")),
            "runs" => RunPage(Run("shard 100", "completed", "failure")),
            _ => StatusPage(Status("ci/late", "error"))
        };
        _s.GitHub.On("GET", path, Reply(200, page1));
        _s.GitHub.On("GET", path.Replace("&page=1", "&page=2"), Reply(200, page2));

        AssertRefused(NotGreen + problem);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("every check branch protection or a ruleset requires must be present")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Checks (every check branch protection or a ruleset requires must be present)")]
    [InlineData("protection")]
    [InlineData("ruleset")]
    public void ARequiredCheckMissing_IsNotGreen(string source)
    {
        if (source == "protection")
        {
            var required = _s.BranchJson["protection"]!["required_status_checks"]!;
            required["enforcement_level"] = "everyone";
            required["contexts"] = new JsonArray("build", "ci/legacy", "deploy-preview");
            _s.GitHub.On("GET", Statuses, Reply(200, StatusPage(Status("ci/legacy", "success"))));
        }
        else
            _s.GitHub.On("GET", Rules, Reply(200, """
                [
                  { "type": "deletion" },
                  { "type": "required_status_checks", "parameters": { "required_status_checks": [ { "context": "build" }, { "context": "deploy-preview" } ] } }
                ]
                """));

        AssertRefused(NotGreen + "deploy-preview missing");
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("branch protection requires checks only while it enforces them")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Checks (branch protection requires checks only while it enforces them)")]
    public void ProtectionThatIsOff_RequiresNothing()
    {
        _s.BranchJson["protection"]!["required_status_checks"]!["contexts"] = new JsonArray("deploy-preview");

        AssertGreen();
    }

    // bodnarbalazs/LC is private on GitHub's free plan: GitHub answers 403 asking for an upgrade, and no ruleset exists.
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Trap("LC merges refused on a private free-plan repository, whose rulesets read answers 403 Upgrade to GitHub")]
    [Trait("Job", "trap: LC merges refused on a private free-plan repository, whose rulesets read answers 403 Upgrade to GitHub")]
    public void APrivateFreePlanRepositorysRulesets_RequireNothing()
    {
        _s.GitHub.On("GET", Rules, Reply(403, """{ "message": "Upgrade to GitHub Pro or make this repository public to enable this feature.", "status": "403" }"""));

        AssertGreen();
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("an unexpected GitHub answer, such as a 403, is a tool error with GitHub's message")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (an unexpected GitHub answer, such as a 403, is a tool error with GitHub's message)")]
    [InlineData("rulesets", 403, "Resource not accessible by integration")]
    [InlineData("runs", 0, null)]
    [InlineData("suites", 502, "Bad Gateway")]
    public void UnreadableChecks_AreAToolError(string list, int status, string? message)
    {
        var path = list switch { "rulesets" => Rules, "runs" => Runs, _ => Suites };
        _s.GitHub.On("GET", path, message == null ? Reply(status) : Reply(status, new JsonObject { ["message"] = message }));

        var (exit, _, stderr) = _s.Merge(dryRun: true);

        Assert.Equal(2, exit);
        Assert.StartsWith("error: could not read the checks on 0123456789ab: " + (message == null ? "network down" : $"{message} (HTTP {status})"), stderr);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("no suite at all refuses no checks reported")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Checks (no suite at all refuses no checks reported)")]
    public void NoSuite_IsNoChecks()
    {
        SuitesAre();
        RunsAre();

        AssertRefused(NoChecks);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("blacksmith-sh's suite in a known waiting status with a valid integer zero run count is ignored, and a merge or dry run names it"), Trap("a hosted suite that never runs anything kept every merge waiting")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Checks (blacksmith-sh's suite in a known waiting status with a valid integer zero run count is ignored, and a merge or dry run names it); trap: DYD-1105")]
    [InlineData("queued", true)]
    [InlineData("in_progress", true)]
    [InlineData("pending", true)]
    [InlineData("requested", true)]
    [InlineData("waiting", true)]
    [InlineData("queued", false)]
    [InlineData("waiting", false)]
    public void AnInertAppsWaitingEmptySuite_IsIgnored_AndNamed(string status, bool dryRun)
    {
        SuitesAre(Blacksmith(status), Actions());

        var (exit, stdout, stderr) = _s.Merge(dryRun: dryRun);

        Assert.True(exit == 0, stderr);
        Assert.Equal([$"note: ignored inert app blacksmith-sh ({status}, no runs)", dryRun
                ? "would merge 0123456789ab into feature/x at 111111111111 (PR #7)"
                : "merged PR #7 (0123456789ab) into feature/x at 111111111111 as 333333333333; PR marked merged: yes"],
            Lines(stdout));
        Assert.Equal(dryRun ? 0 : 1, _s.GitHub.Writes.Count());
    }

    // The write path judges the checks as the dry run does: a refusal on a real merge writes nothing.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a real merge whose checks are not green is refused, and nothing is written")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Checks (a real merge whose checks are not green is refused, and nothing is written)")]
    [InlineData("a failed run")]
    [InlineData("an unfinished suite")]
    [InlineData("a legacy status")]
    [InlineData("a required check missing")]
    [InlineData("no checks")]
    [InlineData("an inert app outside the exception")]
    public void ARealMergeWhoseChecksAreNotGreen_IsRefused_AndWritesNothing(string problem)
    {
        switch (problem)
        {
            case "a failed run":
                RunsAre(Run("build", "completed", "failure"));
                break;
            case "an unfinished suite":
                SuitesAre(Suite("GitHub Actions", "in_progress", null, runs: 1));
                break;
            case "a legacy status":
                _s.GitHub.On("GET", Statuses, Reply(200, StatusPage(Status("ci/deploy", "error"))));
                break;
            case "a required check missing":
                _s.GitHub.On("GET", Rules, Reply(200, """[ { "type": "required_status_checks", "parameters": { "required_status_checks": [ { "context": "lint" } ] } } ]"""));
                break;
            case "no checks":
                SuitesAre();
                break;
            default:
                SuitesAre(Blacksmith(runs: 1), Actions());
                break;
        }

        var (exit, stdout, stderr) = _s.Merge();

        Assert.Equal(1, exit);
        Assert.StartsWith(problem == "no checks" ? NoChecks : NotGreen, stderr, StringComparison.Ordinal);
        Assert.Empty(stdout);
        Assert.Empty(_s.GitHub.Writes);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("an unknown, missing or malformed status or count never establishes the exception")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Checks (an unknown, missing or malformed status or count never establishes the exception)")]
    [InlineData("status", "\"mystery\"", "blacksmith-sh mystery")]
    [InlineData("status", null, "blacksmith-sh unknown")]
    [InlineData("status", "null", "blacksmith-sh unknown")]
    [InlineData("status", "0", "blacksmith-sh unknown")]
    [InlineData("status", "{}", "blacksmith-sh unknown")]
    [InlineData("latest_check_runs_count", null, "blacksmith-sh queued")]
    [InlineData("latest_check_runs_count", "null", "blacksmith-sh queued")]
    [InlineData("latest_check_runs_count", "\"0\"", "blacksmith-sh queued")]
    [InlineData("latest_check_runs_count", "true", "blacksmith-sh queued")]
    [InlineData("latest_check_runs_count", "[]", "blacksmith-sh queued")]
    [InlineData("latest_check_runs_count", "0.5", "blacksmith-sh queued")]
    [InlineData("latest_check_runs_count", "-1", "blacksmith-sh queued")]
    [InlineData("latest_check_runs_count", "1", "blacksmith-sh queued")]
    [InlineData("latest_check_runs_count", "9223372036854775808", "blacksmith-sh queued")]
    public void AnInertAppsSuiteOutsideTheException_IsJudged(string field, string? json, string problem)
    {
        var suite = Blacksmith();
        suite.Remove(field);
        if (json != null)
            suite[field] = JsonNode.Parse(json);
        SuitesAre(suite, Actions());

        AssertRefused(NotGreen + problem);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("only blacksmith-sh is inert: another app's waiting empty suite refuses, naming slug and status"), Trap("dytest-ci-balazsorg's queued empty suite is not exempt")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Checks (only blacksmith-sh is inert: another app's waiting empty suite refuses, naming slug and status); trap: DYD-1121 (dytest-ci-balazsorg's queued empty suite is not exempt)")]
    [InlineData("circleci-checks", "queued")]
    [InlineData("circleci-checks", "requested")]
    [InlineData("blacksmith", "queued")]
    [InlineData("dytest-ci-balazsorg", "queued")]
    public void AnotherAppsWaitingEmptySuite_IsNotGreen(string slug, string status)
    {
        SuitesAre(Suite("Other CI", status, null, runs: 0, slug: slug), Actions());

        AssertRefused(NotGreen + $"{slug} {status}");
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a completed suite is judged normally, even an inert app's with no runs")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Checks (a completed suite is judged normally, even an inert app's with no runs)")]
    [InlineData("blacksmith-sh", "success", null)]
    [InlineData("blacksmith-sh", "failure", "blacksmith-sh failure")]
    [InlineData("blacksmith-sh", null, "blacksmith-sh no conclusion")]
    [InlineData(null, "startup_failure", "GitHub Actions startup_failure")]
    public void ACompletedSuiteWithNoRuns_IsJudged(string? slug, string? conclusion, string? problem)
    {
        SuitesAre(slug == null ? Suite("GitHub Actions", "completed", conclusion, runs: 0) : Suite("blacksmith.sh", "completed", conclusion, runs: 0, slug: slug));
        if (slug == null)
            RunsAre();

        if (problem == null)
            AssertGreen();
        else
            AssertRefused(NotGreen + problem);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a checks refusal appends each ignored inert app; no suite left is no checks")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Checks (a checks refusal appends each ignored inert app; no suite left is no checks)")]
    [InlineData(true)]
    [InlineData(false)]
    public void ARefusalBesideAnIgnoredSuite_NamesIt(bool onlyTheInertSuite)
    {
        if (onlyTheInertSuite)
        {
            SuitesAre(Blacksmith());
            RunsAre();
        }
        else
        {
            SuitesAre(Blacksmith(), Actions());
            RunsAre(Run("build", "completed", "failure"));
        }

        AssertRefused((onlyTheInertSuite ? NoChecks : NotGreen + "build failure") + "; ignored " + Ignored);
    }
}

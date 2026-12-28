namespace DynaDocs.Tests.Merge;

using System.Text.Json.Nodes;
using DynaDocs.Services.Merge;
using Dytest.TestTags;
using static FakeGitHub;
using static MergeScenario;

/// <summary>
/// The app classic branch protection names for a required check (dydo/reference/dydo-commands-delivery.md, Checks). GitHub
/// lists each check by name in <c>contexts</c>, and with its app in <c>checks</c>, where -1 is any app.
/// </summary>
[Collection("Integration")]
public sealed class ProtectionAppTests : IDisposable
{
    private readonly MergeScenario _s = new();

    public void Dispose() => _s.Dispose();

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a check branch protection ties to an app is met by that app's run alone"), Trap("anyone who can push could post a commit status by the name of an app's required check, and it met the check")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Checks (a check branch protection ties to an app is met by that app's run alone); trap: DYD-4064")]
    [InlineData("15368", "its run", true)]
    [InlineData("15368", "another app's run", false)]
    [InlineData("15368", "a status", false)]
    [InlineData("-1", "a status", true)]
    [InlineData("null", "a status", true)]
    public void ACheckProtectionTiesToAnApp_IsMetByItsRunAlone(string app, string met, bool merges)
    {
        var required = _s.BranchJson["protection"]!["required_status_checks"]!;
        required["enforcement_level"] = "non_admins";
        required["contexts"] = new JsonArray("gate");
        required["checks"] = JsonNode.Parse($$"""[ { "context": "gate", "app_id": {{app}} } ]""");
        var run = Run(met == "a status" ? "build" : "gate", "completed", "success");
        run["app"] = new JsonObject { ["id"] = met == "its run" ? 15368 : 99 };
        _s.GitHub.On("GET", Runs, Reply(200, RunPage(run)));
        if (met == "a status")
            _s.GitHub.On("GET", Statuses, Reply(200, StatusPage(Status("gate", "success"))));

        var (exit, stdout, stderr) = _s.Merge(dryRun: true);

        Assert.True(exit == (merges ? 0 : 1), $"exit {exit}, expected {(merges ? 0 : 1)}: {stdout}{stderr}");
        Assert.Equal(merges ? [] : ["refused: checks on 0123456789ab are not green: gate from app 15368 missing"], Lines(stderr));
    }

    // Only "off" switches the checks off. A blank level says nothing, so the checks GitHub names beside it still count.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Trap("a blank enforcement level was read as no protection, so the app's required check was never asked for")]
    [Trait("Job", "trap: DYD-5094 (a blank enforcement level was read as no protection, so the app's required check was never asked for)")]
    [InlineData("", false, false, false)]
    [InlineData("", true, false, false)]
    [InlineData("", false, true, true)]
    [InlineData("off", false, false, true)]
    public void ABlankEnforcementLevel_StillAsksForTheAppsCheck(string level, bool statusAlone, bool appRan, bool merges)
    {
        Require(level, """[ { "context": "gate", "app_id": 15368 } ]""");
        if (statusAlone)
            _s.GitHub.On("GET", Statuses, Reply(200, StatusPage(Status("gate", "success"))));
        if (appRan)
        {
            var run = Run("gate", "completed", "success");
            run["app"] = new JsonObject { ["id"] = 15368 };
            _s.GitHub.On("GET", Runs, Reply(200, RunPage(run)));
        }

        var (exit, stdout, stderr) = _s.Merge();

        Assert.True(exit == (merges ? 0 : 1), $"exit {exit}, expected {(merges ? 0 : 1)}: {stdout}{stderr}");
        Assert.Equal(merges ? [] : ["refused: checks on 0123456789ab are not green: gate from app 15368 missing"], Lines(stderr));
        Assert.Equal(merges ? 1 : 0, _s.GitHub.Writes.Count());
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a GitHub that sends no list of app checks ties none to an app")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Checks (a GitHub that sends no list of app checks ties none to an app)")]
    public void AnAnswerWithoutAListOfAppChecks_StillMerges()
    {
        Require("everyone", "[]").AsObject().Remove("checks");
        _s.GitHub.On("GET", Statuses, Reply(200, StatusPage(Status("gate", "success"))));

        var (exit, stdout, stderr) = _s.Merge();

        Assert.True(exit == 0, $"exit {exit}: {stdout}{stderr}");
        Assert.Single(_s.GitHub.Writes);
    }

    private JsonNode Require(string level, string checks)
    {
        var required = _s.BranchJson["protection"]!["required_status_checks"]!;
        required["enforcement_level"] = level;
        required["contexts"] = new JsonArray("gate");
        required["checks"] = JsonNode.Parse(checks);
        return required;
    }

    // Read as no tie, each of these would let a status anyone can post meet the check.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Trap("an app a check is tied to went unseen, because GitHub's list of them came broken")]
    [Trait("Job", "trap: DYD-4791 (an app a check is tied to went unseen, because GitHub's list of them came broken)")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("[ null ]")]
    [InlineData("""[ { "app_id": 15368 } ]""")]
    public void ABrokenListOfAppChecks_StopsTheMerge(string checks)
    {
        Require("non_admins", checks);
        _s.GitHub.On("GET", Statuses, Reply(200, StatusPage(Status("gate", "success"))));

        var (exit, stdout, stderr) = _s.Merge();

        Assert.True(exit == 2, $"exit {exit}: {stdout}{stderr}");
        Assert.Equal(["error: could not read the checks on 0123456789ab: GitHub's answer holds no list of the required checks"], Lines(stderr));
        Assert.Empty(_s.GitHub.Writes);
    }
}

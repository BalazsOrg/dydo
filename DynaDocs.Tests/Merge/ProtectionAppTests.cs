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

    // Read as no tie, each of these would let a status anyone can post meet the check.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Trap("an app a check is tied to went unseen, because GitHub's list of them came broken")]
    [Trait("Job", "trap: DYD-4791 (an app a check is tied to went unseen, because GitHub's list of them came broken)")]
    [InlineData("{}")]
    [InlineData("[ null ]")]
    [InlineData("""[ { "app_id": 15368 } ]""")]
    public void ABrokenListOfAppChecks_StopsTheMerge(string checks)
    {
        var required = _s.BranchJson["protection"]!["required_status_checks"]!;
        required["enforcement_level"] = "non_admins";
        required["contexts"] = new JsonArray("gate");
        required["checks"] = JsonNode.Parse(checks);
        _s.GitHub.On("GET", Statuses, Reply(200, StatusPage(Status("gate", "success"))));

        var (exit, stdout, stderr) = _s.Merge(dryRun: true);

        Assert.True(exit == 2, $"exit {exit}: {stdout}{stderr}");
        Assert.Equal(["error: could not read the checks on 0123456789ab: GitHub's answer holds no list of the required checks"], Lines(stderr));
    }
}

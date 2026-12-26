namespace DynaDocs.Tests.Merge;

using System.Text.Json.Nodes;
using DynaDocs.Services.Merge;
using Dytest.TestTags;
using static FakeGitHub;
using static MergeScenario;

/// <summary>
/// gh prints GitHub's status line before it reads the body, so a connection that drops in between leaves a 200 with half an
/// answer. What was cut off may be the one thing that forbids the merge, so half an answer is none (DYD-4791). Each answer
/// here is gh's output as <see cref="GhApi"/> reads it.
/// </summary>
[Collection("Integration")]
public sealed class CutOffAnswerTests : IDisposable
{
    private const string Dropped = "unexpected EOF";
    private const string CouldNotRead = "error: could not read the checks on 0123456789ab: ";

    private readonly MergeScenario _s = new();
    private readonly string? _path = Environment.GetEnvironmentVariable("PATH");

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("PATH", _path);
        _s.Dispose();
    }

    private void AssertStopsBeforeTheWrite(string start, string reason)
    {
        var (exit, stdout, stderr) = _s.Merge();

        Assert.True(exit == 2, $"exit {exit}: {stdout}{stderr}");
        Assert.StartsWith(start, stderr, StringComparison.Ordinal);
        Assert.Contains(reason, stderr, StringComparison.Ordinal);
        Assert.Empty(_s.GitHub.Writes);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Trap("a failed check cut off GitHub's answer was not seen, and the merge went through")]
    [Trait("Job", "trap: DYD-4791 (a failed check cut off GitHub's answer was not seen, and the merge went through)")]
    [InlineData("a failed status")]
    [InlineData("a failed status on the second page")]
    [InlineData("a failed run")]
    [InlineData("a check the rules require")]
    public void WhatWasCutOff_StopsTheMerge(string hidden)
    {
        var passed = Enumerable.Range(0, 100).Select(one => Status($"ci/{one}", "success")).ToArray();
        var (path, whole, from) = hidden switch
        {
            "a failed status" => (Statuses, StatusPage(Status("ci/deploy", "failure")).ToJsonString(), "\"ci/deploy\""),
            "a failed status on the second page" => (Statuses.Replace("&page=1", "&page=2"), StatusPage(Status("ci/deploy", "failure")).ToJsonString(), "\"ci/deploy\""),
            "a failed run" => (Runs, RunPage(Run("build", "completed", "success"), Run("lint", "completed", "failure")).ToJsonString(), "\"lint\""),
            _ => (Rules, """[ { "type": "required_status_checks", "parameters": { "required_status_checks": [ { "context": "deploy" } ] } } ]""", "\"deploy\"")
        };
        if (path != Statuses)
            _s.GitHub.On("GET", Statuses, Reply(200, StatusPage(passed)));
        if (path != Statuses.Replace("&page=1", "&page=2"))
            _s.GitHub.On("GET", Statuses.Replace("&page=1", "&page=2"), Reply(200, StatusPage()));
        _s.GitHub.On("GET", Pulls, Reply(200, _s.PullJson));

        _s.GitHub.On("GET", path, Gh(200, whole));
        Assert.Equal(1, _s.Merge().Exit);

        _s.GitHub.On("GET", path, Gh(200, whole[..whole.IndexOf(from, StringComparison.Ordinal)], exit: 1, error: Dropped));
        AssertStopsBeforeTheWrite(CouldNotRead + "GitHub answered HTTP 200, but ", Dropped);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("an answer that is not whole counts as none, whatever its status")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (an answer that is not whole counts as none, whatever its status)")]
    [InlineData("""{ "total_count": 0, "statuses": [] }""", 1, "gh ended with an error: unexpected EOF")]
    [InlineData("", 0, "its body is not whole JSON")]
    [InlineData("", 1, "gh ended with an error: unexpected EOF")]
    [InlineData("<html>Bad Gateway</html>", 0, "its body is not whole JSON")]
    [InlineData("""{ "total_count": 0 }""", 0, "GitHub's answer holds no list of statuses")]
    [InlineData("""{ "statuses": [ null ] }""", 0, "GitHub's answer holds no list of statuses")]
    [InlineData("""{ "total_count": 0, "statuses": [], "errors": [ { "message": "partial" } ] }""", 1, "gh ended with an error: unexpected EOF")]
    [InlineData("""{ "state": "failure", "total_count": 1, "statuses": [] }""", 0, "GitHub's answer lists 0 of 1 statuses")]
    [InlineData("""{ "statuses": [] }""", 0, "GitHub's answer does not say how many statuses there are")]
    public void AnAnswerThatIsNotWhole_StopsTheMerge(string body, int exit, string reason)
    {
        _s.GitHub.On("GET", Statuses, Gh(200, body, exit, exit == 0 ? "" : Dropped));

        AssertStopsBeforeTheWrite(CouldNotRead, reason);
    }

    // GitHub counts the rows of all pages on each page.
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Trap("a list that GitHub says is longer counted as all there is")]
    [Trait("Job", "trap: DYD-4800 (a list that GitHub says is longer counted as all there is)")]
    public void APageThatEndsTooSoon_StopsTheMerge_AndOneThatDoesNot_Counts()
    {
        static JsonObject Counted(int total, int rows) => new()
        {
            ["total_count"] = total,
            ["statuses"] = new JsonArray([.. Enumerable.Range(0, rows).Select(one => Status($"ci/{one}", "success"))])
        };
        _s.GitHub.On("GET", Pulls, Reply(200, _s.PullJson));
        _s.GitHub.On("GET", Statuses, Reply(200, Counted(103, 100)));
        _s.GitHub.On("GET", Statuses.Replace("&page=1", "&page=2"), Reply(200, Counted(103, 2)), Reply(200, Counted(103, 3)));

        AssertStopsBeforeTheWrite(CouldNotRead, "GitHub's answer lists 102 of 103 statuses");
        Assert.Equal(0, _s.Merge().Exit);
    }

    // The answer is whole, but the one field that decides is not there, or says what nobody knows.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Trap("a pull request, a rule or a comparison that lacked its deciding field was read as one that forbids nothing")]
    [Trait("Job", "trap: DYD-4801 (a pull request, a rule or a comparison that lacked its deciding field was read as one that forbids nothing)")]
    [InlineData("the PR's state", "error: could not read PR #7 from github.com/acme/widgets: GitHub's answer has no readable state")]
    [InlineData("a state nobody knows", "error: could not read PR #7 from github.com/acme/widgets: GitHub's answer has no readable state")]
    [InlineData("the PR's draft mark", "error: could not read PR #7 from github.com/acme/widgets: GitHub's answer has no readable draft")]
    [InlineData("the PR's merged mark", "error: could not read PR #7 from github.com/acme/widgets: GitHub's answer has no readable merged")]
    [InlineData("the PR's branch", "error: could not read PR #7 from github.com/acme/widgets: GitHub's answer has no readable head branch")]
    [InlineData("a rule's type", CouldNotRead + "a rule in GitHub's answer has no type")]
    [InlineData("whether protection requires checks", CouldNotRead + "GitHub's answer does not say whether branch protection requires checks")]
    [InlineData("an empty comparison", "error: could not compare 111111111111 with 0123456789ab: GitHub's answer names no status")]
    [InlineData("a comparison nobody knows", "error: could not compare 111111111111 with 0123456789ab: GitHub's answer names no status")]
    [InlineData("a comparison of a commit GitHub does not know", "error: could not compare 111111111111 with 0123456789ab: GitHub does not know both")]
    public void AWholeAnswerWithoutTheFieldThatDecides_StopsTheMerge(string missing, string said)
    {
        switch (missing)
        {
            case "the PR's state": _s.PullJson.Remove("state"); break;
            case "a state nobody knows": _s.PullJson["state"] = "locked"; break;
            case "the PR's draft mark": _s.PullJson.Remove("draft"); break;
            case "the PR's merged mark": _s.PullJson.Remove("merged"); break;
            case "the PR's branch": _s.PullJson["head"]!.AsObject().Remove("ref"); break;
            case "a rule's type":
                _s.GitHub.On("GET", Rules, Gh(200, """[ { "parameters": { "required_status_checks": [ { "context": "deploy" } ] } } ]"""));
                break;
            case "whether protection requires checks":
                _s.BranchJson["protection"] = JsonNode.Parse("""{ "enabled": true, "required_status_checks": { "contexts": [ "deploy" ] } }""");
                break;
            case "an empty comparison": _s.GitHub.On("GET", Compare(Tip, Sha), Gh(200, """{ "status": "" }""")); break;
            case "a comparison nobody knows": _s.GitHub.On("GET", Compare(Tip, Sha), Gh(200, """{ "status": "sideways" }""")); break;
            default: _s.GitHub.On("GET", Compare(Tip, Sha), Gh(404, """{ "message": "Not Found" }""", 1, "gh: Not Found (HTTP 404)")); break;
        }

        AssertStopsBeforeTheWrite(said, "GitHub");
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Trap("a FAIL whose short SHA GitHub did not resolve disappeared")]
    [Trait("Job", "trap: DYD-4801 (a FAIL whose short SHA GitHub did not resolve disappeared)")]
    [InlineData("{}", 2, "error: could not resolve candidate 01234567: GitHub's answer names no commit")]
    [InlineData($$"""{ "sha": "{{Sha}}" }""", 1, "refused: the review section also holds a FAIL for 0123456789ab")]
    [InlineData($$"""{ "sha": "{{Moved}}" }""", 0, "")]
    public void AFailByItsShortSha_CountsUnlessItIsAnotherCommit(string answer, int exit, string said)
    {
        _s.PullJson["body"] = Body(PassLine(), "FAIL - rubric/type: code; candidate 01234567; gates 2/3.");
        _s.GitHub.On("GET", $"{Repo}/commits/01234567", Gh(200, answer));

        var (actual, stdout, stderr) = _s.Merge();

        Assert.True(actual == exit, $"exit {actual}: {stdout}{stderr}");
        Assert.StartsWith(said, stderr, StringComparison.Ordinal);
        Assert.Equal(exit == 0 ? 1 : 0, _s.GitHub.Writes.Count());
    }

    // These reads, all of them before the write, are cut off one at a time; the line names why.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("every read the merge relies on has to be whole before anything is written")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (every read the merge relies on has to be whole before anything is written)")]
    [InlineData(Pulls)]
    [InlineData(Repo)]
    [InlineData(Branch)]
    [InlineData(Suites)]
    [InlineData(Runs)]
    [InlineData(Statuses)]
    [InlineData(Rules)]
    [InlineData("the reviewed base against the tip")]
    [InlineData("the head against the tip")]
    [InlineData("the tip against the head")]
    [InlineData("a candidate by its short SHA")]
    public void ARead_ThatIsCutOff_StopsBeforeTheWrite(string read)
    {
        var path = read switch { "the reviewed base against the tip" => Compare(ReviewBase, Tip), "the head against the tip" => Compare(Sha, Tip), "the tip against the head" => Compare(Tip, Sha),
            "a candidate by its short SHA" => $"{Repo}/commits/01234567", _ => read };
        if (read == "a candidate by its short SHA")
            _s.PullJson["body"] = Body(PassLine("01234567"));
        _s.GitHub.On("GET", path, Gh(200, """{ "status": "ahe""", exit: 1, error: Dropped));

        var (exit, stdout, stderr) = _s.Merge();

        Assert.True(exit == (read == Repo ? 1 : 2), $"exit {exit}: {stdout}{stderr}");
        Assert.Contains("GitHub answered HTTP 200, but gh ended with an error: unexpected EOF", stderr, StringComparison.Ordinal);
        Assert.Empty(_s.GitHub.Writes);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Trap("a rule that asks for checks and names none that can be read required nothing")]
    [Trait("Job", "trap: DYD-4791 (a rule that asks for checks and names none that can be read required nothing)")]
    [InlineData("a rule without its list")]
    [InlineData("a rule whose check has no name")]
    [InlineData("protection without its list")]
    [InlineData("protection whose check has no name")]
    public void ARequiredCheckThatCannotBeRead_StopsTheMerge(string what)
    {
        var protection = _s.BranchJson["protection"]!["required_status_checks"]!.AsObject();
        switch (what)
        {
            case "a rule without its list":
                _s.GitHub.On("GET", Rules, Gh(200, """[ { "type": "required_status_checks", "parameters": {} } ]"""));
                break;
            case "a rule whose check has no name":
                _s.GitHub.On("GET", Rules, Gh(200, """[ { "type": "required_status_checks", "parameters": { "required_status_checks": [ { "integration_id": 5 } ] } } ]"""));
                break;
            default:
                protection["enforcement_level"] = "everyone";
                if (what == "protection without its list")
                    protection.Remove("contexts");
                else
                    protection["contexts"] = new JsonArray(17);
                break;
        }

        AssertStopsBeforeTheWrite(CouldNotRead, "GitHub's answer holds no list of the required checks");
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Trap("a comparison that did not say how the head and the target relate counted as not merged yet")]
    [Trait("Job", "trap: DYD-4791 (a comparison that did not say how the head and the target relate counted as not merged yet)")]
    public void AComparisonWithoutItsStatus_StopsTheMerge()
    {
        _s.GitHub.On("GET", Compare(Sha, Tip), Gh(200, """{ "ahead_by": 3 }"""));

        AssertStopsBeforeTheWrite("error: could not compare 0123456789ab with 111111111111: ", "GitHub's answer names no status");
    }

    // gh exits 1 on the second of these, though GitHub's answer is whole.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("a whole answer counts, an empty list and a plan without rulesets included")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (a whole answer counts, an empty list and a plan without rulesets included)")]
    [InlineData(200, "[]", 0)]
    [InlineData(403, """{ "message": "Upgrade to GitHub Pro or make this repository public to enable this feature.", "status": "403" }""", 1)]
    public void AWholeAnswer_Counts(int status, string rules, int exit)
    {
        _s.GitHub.On("GET", Rules, Gh(status, rules, exit, exit == 0 ? "" : "gh: HTTP 403"));

        var merged = _s.Merge();

        Assert.True(merged.Exit == 0, merged.Stderr);
        Assert.Single(_s.GitHub.Writes);
    }

    [SkippableFact]
    [Feature("dydo.merge"), IntegrationTest(typeof(GhApi)), Trap("gh's own word that the answer broke off was not read")]
    [Trait("Job", "trap: DYD-4791 (gh's own word that the answer broke off was not read)")]
    public void AGhThatFailsAfterTheStatusLine_GaveNoAnswer()
    {
        if (OperatingSystem.IsWindows())
            throw new SkipException("The stand-in for gh is a POSIX script.");
        var folder = _s.Scratch("programs");
        var gh = Path.Combine(folder, "gh");
        File.WriteAllText(gh, "#!/bin/sh\ncat > /dev/null\nprintf 'HTTP/2.0 200 OK\\r\\nContent-Type: application/json\\r\\n\\r\\n[]'\necho 'unexpected EOF' >&2\nexit 1\n");
        File.SetUnixFileMode(gh, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Environment.SetEnvironmentVariable("PATH", folder + ":" + _path);

        var reply = new GhApi("github.com").Send("GET", Rules);

        Assert.Equal((0, null, "GitHub answered HTTP 200, but gh ended with an error: unexpected EOF"), (reply.Status, reply.Json, reply.Error));
    }
}

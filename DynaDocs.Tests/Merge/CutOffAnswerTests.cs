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
    public void AnAnswerThatIsNotWhole_StopsTheMerge(string body, int exit, string reason)
    {
        _s.GitHub.On("GET", Statuses, Gh(200, body, exit, exit == 0 ? "" : Dropped));

        AssertStopsBeforeTheWrite(CouldNotRead, reason);
    }

    // Every read before the write, one at a time: what is refused as unreadable names why.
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
    public void ARead_ThatIsCutOff_StopsBeforeTheWrite(string read)
    {
        var path = read switch { "the reviewed base against the tip" => Compare(ReviewBase, Tip), "the head against the tip" => Compare(Sha, Tip), _ => read };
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
        _s.GitHub.On("GET", Rules, Gh(status, rules, exit, exit == 0 ? "" : "gh: Upgrade to GitHub Pro (HTTP 403)"));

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

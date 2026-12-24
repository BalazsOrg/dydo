namespace DynaDocs.Tests.Merge;

using System.Text.Json.Nodes;
using DynaDocs.Commands;
using DynaDocs.Services.Merge;
using Dytest.TestTags;
using static MergeScenario;

/// <summary>
/// What <c>dydo merge</c> asks DYTEST, on real commits with a scripted <c>dytest</c>: a PR that changes source the profile
/// lists needs a green for the combined tree, every other PR merges and is told it is not covered, and no answer that
/// falls short of a green for that very tree and target lets anything land.
/// </summary>
[Collection("Integration")]
public sealed class DytestGreenTests : IDisposable
{
    private const string Listed = "Source/Widget.cs";
    private const string Sources = """[{ "pattern": "Source/*.cs", "owners": ["app.widget"] }]""";
    private const string AllStand = "; the review and the hosted checks stand alone";

    private readonly RealMerge _m = new();

    public void Dispose() => _m.Dispose();

    private static string Profile(string sources = Sources, string enabled = "true") => $$"""
        {
          "registry": [{ "id": "app", "parent": null }, { "id": "app.widget", "parent": "app" }],
          "gate": { "enabled": {{enabled}}, "sources": {{sources}} }
        }
        """;

    private void OnTarget(string? profile, params (string Path, string Text)[] files) =>
        SyncTicket(_m.CommitOn(Target, "target work", [.. files, (Listed, "one\n"), .. profile == null ? Array.Empty<(string, string)>() : [("dytest.profile.json", profile)]]));

    private void SyncTicket(string tip)
    {
        _m.Run("switch", "ticket");
        _m.Run("merge", "--ff-only", tip);
    }

    private void OnTicket(params (string Path, string Text)[] files) => _m.CommitOn("ticket", "ticket work", files);

    /// <summary>dytest answers like 0.2.0 for the tree and target it is asked about; a case changes the one thing it is about.</summary>
    private void Dytest(string status, Action<JsonObject>? change = null, int? exit = null) => _m.Scenario.Dytest = arguments =>
    {
        var answer = JsonNode.Parse($$"""
            {
              "schema": "dytest.gate-receipt/v1", "status": "{{status}}", "tree": "{{After(arguments, "--tree")}}",
              "selection": { "families": ["app"], "full_required": false }, "key": "k",
              "receipt": { "run_id": "run1", "attempt": 1 }, "reason": {{(status is "green" or "red" ? "null" : "\"the reason DYTEST gives\"")}},
              "gate": {
                "status": "{{(status == "green" ? "passed" : "test-failed")}}", "pinned": { "target": "{{After(arguments, "--base")}}" },
                "failures": ["selected native tests failed"], "executed": { "run": 0, "passed": 0, "failed": 0, "rows": [] }, "reused": { "count": 2 }, "statics_gaps": [], "tagged_for_review": []
              }
            }
            """)!.AsObject();
        change?.Invoke(answer);
        return new DytestReply(exit ?? status switch { "green" => 0, "red" => 1, "missing" => 2, _ => 4 }, answer.ToJsonString() + "\n", "");
    };

    private static string After(IReadOnlyList<string> arguments, string option) => arguments.SkipWhile(argument => argument != option).ElementAt(1);

    private string AssertStops(int exit, string stderr)
    {
        var dry = _m.Merge(dryRun: true);
        var real = _m.Merge();

        Assert.True((dry.Exit, real.Exit) == (exit, exit), $"dry {dry}, real {real}");
        Assert.Contains(stderr, real.Stderr, StringComparison.Ordinal);
        Assert.Equal(dry.Stderr, real.Stderr);
        Assert.Null(_m.Scenario.DytestNote);
        Assert.Empty(_m.GitHub.Writes);
        return real.Stderr;
    }

    private void AssertMergesNotCovered(string why)
    {
        var (exit, _, stderr) = _m.Merge();

        Assert.True(exit == 0, stderr);
        Assert.Equal($"note: not covered by DYTEST: {why}{AllStand}", _m.Scenario.DytestNote);
        Assert.Empty(_m.Scenario.DytestCalls);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a project without DYTEST, or without a gate, still merges and is told that nothing was covered")]
    [Trait("Job", "contract: 4.0.0 spec R23 (a project without DYTEST still merges, and is told so)")]
    [InlineData("no profile", "this project has no dytest.profile.json")]
    [InlineData("no gate", "dytest.profile.json has no gate")]
    [InlineData("gate off", "the gate in dytest.profile.json is turned off")]
    [InlineData("no source", "the gate in dytest.profile.json lists no source")]
    public void AProjectDytestDoesNotGate_MergesAsNotCovered(string setup, string why)
    {
        OnTarget(setup switch
        {
            "no profile" => null,
            "no gate" => "{}",
            "gate off" => Profile(enabled: "false"),
            _ => Profile(sources: "[]")
        });
        OnTicket((Listed, "two\n"));

        AssertMergesNotCovered(why);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a change outside the listed source merges and is told it was not covered")]
    [Trait("Job", "contract: 4.0.0 spec R23 (a change DYTEST does not cover is said to be not covered, never green)")]
    [InlineData("docs/widget.md")]
    [InlineData("Other/Widget.cs")]
    [InlineData("source/Widget.cs")]
    [InlineData("Source/Widget.txt")]
    public void AChangeOutsideTheList_MergesAsNotCovered(string path)
    {
        OnTarget(Profile("""[{ "pattern": "Source/*", "owners": ["app.widget"] }]"""));
        _m.Run("config", "core.ignorecase", "false");
        OnTicket((path, "two\n"));

        AssertMergesNotCovered("the PR changes no source that dytest.profile.json lists");
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Edge("a PR that only deletes listed source can never get a green, and says what it deletes")]
    [Trait("Job", "contract: 4.0.0 spec R23 (deleted source has no green to ask for, and is named)")]
    public void ADeletedListedFile_MergesAsNotCovered_AndIsNamed()
    {
        OnTarget(Profile());
        _m.Run("rm", Listed);
        _m.Commit("ticket work");

        AssertMergesNotCovered($"the PR changes no source that dytest.profile.json lists; it removes {Listed}, and DYTEST checks only files that remain");
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a green for the combined tree on the pinned target lets a covered change land, and what it leaves uncovered is said")]
    [Trait("Job", "contract: 4.0.0 spec R23 (covered source lands on a green for the combined tree)")]
    public void ACoveredChange_LandsOnAGreen()
    {
        OnTarget(Profile("""[{ "pattern": "Source/**/*.cs", "owners": ["app.widget"] }, { "pattern": "Source/*", "owners": ["app"] }]"""));
        OnTicket(("Source/Deep/Down/Part.cs", "two\n"), ("notes.md", "notes\n"));
        _m.CommitOn(Target, "later target work", ("later.txt", "later\n"));
        Dytest("green");

        var dry = _m.Merge(dryRun: true);
        Assert.True(dry.Exit == 0, dry.Stderr);
        var real = _m.Merge();

        Assert.True(real.Exit == 0, real.Stderr);
        Assert.StartsWith("merged PR #7", real.Stdout, StringComparison.Ordinal);
        var tree = _m.AutomaticTree();
        Assert.Equal($"note: DYTEST is green for the combined tree {tree[..12]} (run run1, 2 tests), covering Source/Deep/Down/Part.cs; not covered by DYTEST: the PR's other changed files (1)",
            _m.Scenario.DytestNote);
        Assert.Equal(2, _m.Scenario.DytestCalls.Count);
        Assert.All(_m.Scenario.DytestCalls, call => Assert.Equal(
            ["gate", "--receipt-only", "--tree", tree, "--profile", "dytest.profile.json", "--base", _m.Tip, "--json", "--feature", "app", "--feature", "app.widget"], call));
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("red, missing, an error or no DYTEST each stop a covered change with the reason, and none is shown as not covered")]
    [Trait("Job", "contract: 4.0.0 spec R23 (without a green, covered source does not land, and the reason is said)")]
    [InlineData("red", 1, "and DYTEST is red for the combined tree")]
    [InlineData("missing", 1, "in this checkout: the reason DYTEST gives")]
    [InlineData("error", 2, "nothing merged: the reason DYTEST gives")]
    [InlineData("not installed", 1, "and DYTEST could not be asked: DYTEST is not installed: no runnable dytest on PATH. Install the pinned v0.2.0")]
    public void WithoutAGreen_ACoveredChangeStops(string answer, int exit, string reason)
    {
        OnTarget(Profile());
        OnTicket((Listed, "two\n"));
        if (answer != "not installed")
            Dytest(answer);

        var stderr = AssertStops(exit, reason);

        Assert.StartsWith((exit == 1 ? "refused: " : "error: ") + $"the PR changes source DYTEST covers ({Listed}), and DYTEST ", stderr, StringComparison.Ordinal);
        Assert.Equal(answer == "red", stderr.Contains("\n  selected native tests failed\nDYTEST does not name a test that failed: ", StringComparison.Ordinal));
        Assert.Equal(answer is "missing" or "not installed", stderr.Contains("To get one, in a clean checkout", StringComparison.Ordinal));
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Edge("an answer that is no green for this very tree, target and feature never lets a covered change land")]
    [Trait("Job", "contract: 4.0.0 spec R23 (a green for anything but this tree, target and feature is no green)")]
    [InlineData("another tree", 2)]
    [InlineData("another schema", 2)]
    [InlineData("a status of its own", 2)]
    [InlineData("an exit code that differs", 2)]
    [InlineData("another target", 2)]
    [InlineData("a gate that did not pass", 2)]
    [InlineData("no run", 2)]
    [InlineData("no tests", 2)]
    [InlineData("tests it does not count", 2)]
    [InlineData("another feature", 1)]
    public void AGreenForSomethingElse_StopsACoveredChange(string flaw, int exit)
    {
        OnTarget(Profile());
        OnTicket((Listed, "two\n"));
        Dytest("green", answer =>
        {
            switch (flaw)
            {
                case "another tree": answer["tree"] = Tree; break;
                case "another schema": answer["schema"] = "dytest.gate-receipt/v2"; break;
                case "a status of its own": answer["status"] = "greenish"; break;
                case "another target": answer["gate"]!["pinned"]!["target"] = Stale; break;
                case "a gate that did not pass": answer["gate"]!["status"] = "evidence-missing"; break;
                case "no run": answer["receipt"] = null; break;
                case "no tests": answer["gate"]!["reused"]!["count"] = 0; break;
                case "tests it does not count": answer["gate"]!["reused"]!["count"] = "two"; break;
                case "another feature": answer["selection"]!["families"] = new JsonArray("other"); break;
            }
        }, flaw == "an exit code that differs" ? 1 : null);

        AssertStops(exit, exit == 1 ? "leaves out app, which owns source the PR changes" : "DYTEST");
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Edge("a dytest that prints no answer stops a covered change, with the first line it said")]
    [Trait("Job", "contract: 4.0.0 spec R23 (an unreadable DYTEST answer is a tool error that names the tool)")]
    [InlineData("")]
    [InlineData("Gate receipt green")]
    [InlineData("[]")]
    public void AnUnreadableAnswer_StopsACoveredChange(string output)
    {
        OnTarget(Profile());
        OnTicket((Listed, "two\n"));
        _m.Scenario.Dytest = _ => new DytestReply(0, output, "\nunrecognized arguments: --receipt-only\nmore");

        AssertStops(2, "dytest exited 0 without an answer dydo can read: unrecognized arguments: --receipt-only; check that dytest --version says 0.2.0");
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Trap("a PR that takes its own change off the list would otherwise land unchecked")]
    [Trait("Job", "contract: 4.0.0 spec R23 (a PR cannot take its own change off DYTEST's list)")]
    [InlineData("unlisted")]
    [InlineData("gate off")]
    [InlineData("profile gone")]
    public void APrThatTakesItsOwnChangeOffTheList_IsRefused(string how)
    {
        OnTarget(Profile());
        OnTicket((Listed, "two\n"), ("dytest.profile.json", how == "gate off" ? Profile(enabled: "false") : Profile("[]")));
        if (how == "profile gone")
        {
            _m.Run("rm", "dytest.profile.json");
            _m.Commit("no profile");
        }

        AssertStops(1, $"refused: the PR changes {Listed} and takes it off the sources in dytest.profile.json");
        Assert.Empty(_m.Scenario.DytestCalls);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a profile that cannot be read is refused with what is wrong, since what it covers is unknown")]
    [Trait("Job", "contract: 4.0.0 spec R23 (an unreadable profile is never read as covering nothing)")]
    [InlineData("{", "it is not JSON: ")]
    [InlineData("[]", "it is not a JSON object")]
    [InlineData("""{ "gate": { "enabled": true, "sources": [] } }""", "registry is not a list of objects")]
    [InlineData("""{ "registry": [], "gate": { "enabled": true } }""", "sources is not a list of objects")]
    [InlineData("""{ "registry": [], "gate": { "enabled": true, "sources": [{}] } }""", "an entry has no pattern")]
    [InlineData("""{ "registry": [], "gate": { "enabled": true, "sources": [{ "pattern": "a.cs" }] } }""", "the source 'a.cs' has no owners")]
    [InlineData("""{ "registry": [], "gate": { "enabled": true, "sources": [{ "pattern": "a.cs", "owners": ["b"] }] } }""", "the registry leads 'b' to no top feature")]
    [InlineData("""{ "registry": [{ "id": "b", "parent": "b" }], "gate": { "enabled": true, "sources": [{ "pattern": "a.cs", "owners": ["b"] }] } }""", "the registry leads 'b' to no top feature")]
    [InlineData("""{ "registry": [], "gate": { "enabled": true, "sources": [{ "pattern": "a[bc].cs", "owners": ["b"] }] } }""", "cannot read the pattern 'a[bc].cs'")]
    public void AProfileThatCannotBeRead_IsRefused(string profile, string why)
    {
        OnTarget(Profile());
        OnTicket(("dytest.profile.json", profile));

        AssertStops(1, $"refused: dytest.profile.json in the combined tree cannot be read, so what DYTEST covers is unknown: {(why.StartsWith("cannot", StringComparison.Ordinal) ? "dydo merge " : "")}{why}");
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Edge("the PR that repairs a broken profile can land")]
    [Trait("Job", "contract: 4.0.0 spec R23 (a broken profile on the target does not stop its own repair)")]
    public void ThePrThatRepairsTheProfile_Merges()
    {
        OnTarget("{");
        OnTicket(("dytest.profile.json", Profile()));

        AssertMergesNotCovered("the PR changes no source that dytest.profile.json lists");
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("the git steps a refusal prints, run as printed, make the very tree DYTEST is asked about")]
    [Trait("Job", "contract: 4.0.0 spec R23 (the printed steps lead to the combined tree)")]
    public void ThePrintedSteps_MakeTheTreeDytestIsAskedAbout()
    {
        OnTarget(Profile());
        OnTicket((Listed, "two\n"));
        _m.CommitOn(Target, "later target work", ("later.txt", "later\n"));
        Dytest("missing");
        var lines = Lines(AssertStops(1, "holds no green")).Select(line => line.Trim()).ToList();

        foreach (var step in lines.Where(line => line.StartsWith("git ", StringComparison.Ordinal)).ToList())
            _m.Run(step.Split(' ')[1..]);

        Assert.Equal(After(_m.Scenario.DytestCalls[0], "--tree"), _m.Run("rev-parse", "HEAD^{tree}"));
        Assert.Contains($"dydo test gate --base {_m.Tip} --feature app.widget", lines);
    }
}

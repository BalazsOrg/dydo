namespace DynaDocs.Tests.Merge;

using System.Text.Json.Nodes;
using DynaDocs.Commands;
using DynaDocs.Services.Merge;
using Dytest.TestTags;
using static MergeScenario;

/// <summary>
/// What <c>dydo merge</c> asks DYTEST and what it takes for a green: no answer that falls short of a green for the very
/// tree and target lets a covered change land (DYD-3496, as decided on 24 December).
/// </summary>
[Collection("Integration")]
public sealed class DytestGreenTests : DytestCase
{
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
        Assert.Equal(answer is "missing" or "not installed", stderr.Contains("To get a green, in a clean checkout", StringComparison.Ordinal));
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Edge("an answer that is no green for this very tree, target and feature never lets a covered change land")]
    [Trait("Job", "edge: 4.0.0 spec R23 (a green for anything but this tree, target and feature is no green)")]
    [InlineData("another tree", 2)]
    [InlineData("another schema", 2)]
    [InlineData("a status of its own", 2)]
    [InlineData("an exit code that differs", 2)]
    [InlineData("another target", 2)]
    [InlineData("a gate that did not pass", 2)]
    [InlineData("no run", 2)]
    [InlineData("no tests", 2)]
    [InlineData("tests it does not count", 2)]
    [InlineData("a covered file it left out", 2)]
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
                case "a covered file it left out":
                    answer["gate"]!["exclusions"] = JsonNode.Parse($$"""[{ "path": "{{Listed}}", "kind": "generated", "reason": "a tool writes it" }]""");
                    break;
                case "another feature": answer["selection"]!["families"] = new JsonArray("other"); break;
            }
        }, flaw == "an exit code that differs" ? 1 : null);

        AssertStops(exit, exit == 1 ? "leaves out app, which owns source the PR changes" : "DYTEST");
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a red says that DYTEST names no failing test only when a test failed")]
    [Trait("Job", "contract: dydo-merge-dytest.md (a red lists the failures, and where to look when it names none)")]
    [InlineData("selected native tests failed", true)]
    [InlineData("Tests/WidgetTests.cs::Widget: no level", false)]
    [InlineData("Source/Widget.cs::Widget.Turn: cognitive complexity above 20", false)]
    public void ARed_PointsToTheTestCommand_OnlyWhenATestFailed(string failure, bool points)
    {
        OnTarget(Profile());
        OnTicket((Listed, "two\n"));
        Dytest("red", answer => answer["gate"]!["failures"] = new JsonArray(failure));

        var stderr = AssertStops(1, $"\n  {failure}\n");

        Assert.Equal(points, stderr.Contains("DYTEST does not name a test that failed: ", StringComparison.Ordinal));
    }

    // Python writes a file name that is not UTF-8 as half a character, which .NET reads as no text at all.
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Edge("an answer that holds half a character is still answered, not thrown over")]
    [Trait("Job", "edge: DYD-4286 text in DYTEST's answer that is not Unicode ends in a named refusal")]
    public void AnAnswerWithHalfACharacter_IsStillRead()
    {
        OnTarget(Profile());
        OnTicket((Listed, "two\n"));
        Dytest("missing");
        var whole = _m.Scenario.Dytest!;
        _m.Scenario.Dytest = arguments => whole(arguments) is { } reply ? reply with { Output = reply.Output.Replace("the reason DYTEST gives", "\\udcff", StringComparison.Ordinal) } : null;

        AssertStops(1, "in this checkout: it gave no reason");
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Edge("a dytest that prints no answer stops a covered change, with the first line it said")]
    [Trait("Job", "edge: 4.0.0 spec R23 (an unreadable DYTEST answer is a tool error that names the tool)")]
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

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("full evidence covers every feature, whatever families it names")]
    [Trait("Job", "contract: DYTEST 0.2.0 dytest.gate-receipt/v1 (full_required is evidence for every feature)")]
    public void AGreenOnFullEvidence_CoversEveryFeature()
    {
        OnTarget(Profile());
        OnTicket((Listed, "two\n"));
        Dytest("green", answer => answer["selection"] = JsonNode.Parse("""{ "families": [], "full_required": true }"""));

        var (exit, _, stderr) = _m.Merge();

        Assert.True(exit == 0, stderr);
    }
}

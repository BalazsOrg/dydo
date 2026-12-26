namespace DynaDocs.Tests.Merge;

using System.Text.Json.Nodes;
using DynaDocs.Services.Merge;
using static MergeScenario;

/// <summary>
/// A PR on real commits whose project's DYTEST profile lists <see cref="Listed"/>, and a scripted <c>dytest</c>.
/// </summary>
public abstract class DytestCase : IDisposable
{
    protected const string Listed = "Source/Widget.cs";
    protected const string Sources = """[{ "pattern": "Source/*.cs", "owners": ["app.widget"] }]""";
    private const string AllStand = "; the review and the hosted checks stand alone";

    private protected readonly RealMerge _m = new();

    public void Dispose()
    {
        _m.Dispose();
        GC.SuppressFinalize(this);
    }

    protected static string Excluding(string pattern) => $$"""[{ "pattern": "{{pattern}}", "kind": "generated", "reason": "a tool writes it" }]""";

    protected static string Profile(string sources = Sources, string enabled = "true", string exclusions = "[]") => $$"""
        {
          "routes": [{ "test_roots": ["Tests"] }],
          "registry": [{ "id": "app", "parent": null }, { "id": "app.widget", "parent": "app" }],
          "gate": { "enabled": {{enabled}}, "sources": {{sources}}, "exclusions": {{exclusions}} }
        }
        """;

    protected void OnTarget(string? profile, params (string Path, string Text)[] files) =>
        SyncTicket(_m.CommitOn(Target, "target work", [(Listed, "one\n"), .. files, .. profile == null ? Array.Empty<(string, string)>() : [("dytest.profile.json", profile)]]));

    protected void SyncTicket(string tip)
    {
        _m.Run("switch", "ticket");
        _m.Run("merge", "--ff-only", tip);
    }

    protected void OnTicket(params (string Path, string Text)[] files) => _m.CommitOn("ticket", "ticket work", files);

    /// <summary>dytest answers like 0.2.0 for the tree and target it is asked about; a case changes the one thing it is about.</summary>
    private protected void Dytest(string status, Action<JsonObject>? change = null, int? exit = null) => _m.Scenario.Dytest = arguments =>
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

    protected static string After(IReadOnlyList<string> arguments, string option) => arguments.SkipWhile(argument => argument != option).ElementAt(1);

    protected string AssertStops(int exit, string stderr)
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

    protected void AssertMergesNotCovered(string why)
    {
        var (exit, _, stderr) = _m.Merge();

        Assert.True(exit == 0, stderr);
        Assert.Equal($"note: not covered by DYTEST: {why}{AllStand}", _m.Scenario.DytestNote);
        Assert.Empty(_m.Scenario.DytestCalls);
    }
}

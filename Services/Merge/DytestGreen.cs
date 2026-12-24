namespace DynaDocs.Services.Merge;

using System.Text.Json;
using System.Text.Json.Nodes;
using static CommitSha;
using static GitHubJson;

/// <summary>
/// DYTEST's word on the combined tree (4.0.0 spec R23). A PR that changes source its profile lists needs a green for the
/// tree that lands, on the pinned target; any other PR is said to be not covered, never green. dydo only asks: the gate
/// runs beforehand, in the checkout <c>dydo merge</c> runs in, since DYTEST's evidence holds for one folder and one tree.
/// </summary>
internal sealed class DytestGreen(ICommitGraph commits, Func<IReadOnlyList<string>, DytestReply?> dytest, string pin, string sha, string tree)
{
    private const string NotCovered = "not covered by DYTEST";
    private const int Named = 5;
    private const string TestsFailed = "selected native tests failed";

    // dytest.gate-receipt/v1's answers, each with the one exit code DYTEST gives it.
    private static readonly Dictionary<string, int> Exits = new() { ["green"] = 0, ["red"] = 1, ["missing"] = 2, ["error"] = 4 };

    /// <summary>What to tell the caller: that DYTEST is green, or that it does not cover the PR.</summary>
    /// <exception cref="MergeStop">The PR changes covered source and DYTEST has no green for it.</exception>
    public string Check()
    {
        var scope = DytestScope.Of(commits.Merged(pin, sha), commits.File(pin, DytestCoverage.ProfileName));
        var gone = scope.Gone.Count == 0 ? "" : $"; DYTEST no longer checks {DytestScope.List(scope.Gone)}, which the PR takes away";
        if (scope.Covered.Count == 0)
            return $"{NotCovered}: {scope.Coverage.Nothing ?? $"the PR changes no source that {DytestCoverage.ProfileName} has it check"}{gone}; the review and the hosted checks stand alone";

        var (run, tests) = RequireGreen(DytestScope.List(scope.Covered), scope);
        return $"DYTEST is green for the combined tree {Short(tree)} (run {run}, {tests} tests), covering {DytestScope.List(scope.Covered)}{gone}"
            + (scope.Others == 0 ? "" : $"; {NotCovered}: the PR's other changed files ({scope.Others})");
    }

    /// <returns>The DYTEST run the green comes from, and how many tests it ran: DYTEST 0.2.0 leaves out one that names no feature, unsaid.</returns>
    private (string Run, int Tests) RequireGreen(string covered, DytestScope scope)
    {
        var features = scope.Coverage.OwnersOf(scope.Covered);
        List<string> arguments = ["gate", "--receipt-only", "--tree", tree, "--profile", DytestCoverage.ProfileName, "--base", pin, "--json"];
        arguments.AddRange(features.SelectMany(feature => new[] { "--feature", feature }));
        var what = $"the PR changes source DYTEST covers ({covered})";
        var reply = dytest(arguments) ?? throw MergeStop.Refused($"{what}, and DYTEST could not be asked: {DytestInstall.Missing}", Steps(features));
        if (reply.ExitCode == DytestReply.NoAnswer)
            throw MergeStop.ToolError($"{what}, and DYTEST could not be asked; nothing merged: {reply.Error}");
        var answer = Answer(reply) ?? throw MergeStop.ToolError($"{what}, and DYTEST could not be asked; nothing merged: dytest exited {reply.ExitCode} without an answer dydo can read"
            + $"{(FirstLine(reply.Error) is { Length: > 0 } said ? $": {said}" : "")}; check that dytest --version says 0.2.0");
        var reason = Text(answer, "reason") ?? "it gave no reason";
        switch (Text(answer, "status"))
        {
            case "green":
                return GreenRun(answer, features, scope);
            case "red":
                throw MergeStop.Refused($"{what}, and DYTEST is red for the combined tree {Short(tree)}; fix it on the ticket branch, and the new head needs a new Review", Failures(answer));
            case "missing":
                throw MergeStop.Refused($"{what}, and DYTEST holds no green for the combined tree {Short(tree)} in this checkout: {reason}", Steps(features));
            default:
                throw MergeStop.ToolError($"{what}, and DYTEST could not answer for the combined tree {Short(tree)}; nothing merged: {reason}");
        }
    }

    // The answer must be the one asked for: its status and exit code agree, and it names the tree.
    private JsonNode? Answer(DytestReply reply)
    {
        try
        {
            var answer = JsonNode.Parse(reply.Output, documentOptions: DytestCoverage.Strict);
            return Text(answer, "schema") == "dytest.gate-receipt/v1" && Text(answer, "tree") == tree
                && Text(answer, "status") is { } status && Exits.TryGetValue(status, out var exit) && exit == reply.ExitCode
                ? answer
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // A branch DYTEST ran on before keeps its own features, and they win over the ones asked for.
    private (string Run, int Tests) GreenRun(JsonNode answer, IReadOnlyList<string> features, DytestScope scope)
    {
        if (Text(answer, "gate", "status") != "passed" || Text(answer, "gate", "pinned", "target") != pin || Text(answer, "receipt", "run_id") is not { Length: > 0 } run
            || At(answer, "gate", "reused", "count") is not JsonValue count || !count.TryGetValue<int>(out var tests) || tests < 1)
            throw MergeStop.ToolError($"DYTEST's green for the combined tree {Short(tree)} does not name a passed gate with tests on {Short(pin)}; nothing merged. Check that tests name {string.Join(", ", features)}, and run the gate again");
        if (Items(answer, "gate", "exclusions").Select(row => Text(row, "path") ?? "").Intersect(scope.Covered).ToList() is { Count: > 0 } skipped)
            throw MergeStop.ToolError($"DYTEST's green for the combined tree {Short(tree)} leaves out {DytestScope.List(skipped)}, which dydo reads the profile to cover; nothing merged");
        var ran = Items(answer, "selection", "families").Select(family => Text(family)).ToHashSet();
        var missed = features.Select(scope.Coverage.Family).Where(family => !ran.Contains(family)).Distinct().ToList();
        return missed.Count == 0 || Flag(answer, "selection", "full_required")
            ? (run, tests)
            : throw MergeStop.Refused($"DYTEST's green for the combined tree {Short(tree)} leaves out {string.Join(", ", missed)}, which owns source the PR changes", Steps(features));
    }

    private IEnumerable<string> Steps(IEnumerable<string> features) =>
    [
        "To get a green, in a clean checkout of this project, run these, and then dydo merge again in the same folder:",
        $"  git switch --detach {pin}",
        $"  git merge --no-ff --no-edit {sha}",
        "  (build the project, if its tests need a build)",
        $"  dydo test gate --base {pin}{string.Concat(features.Select(feature => $" --feature {feature}"))}",
        "A gate that does not pass names what to fix first. A green holds for this folder and this tree only: when the target or the head moves, run them again."
    ];

    private static List<string> Failures(JsonNode answer)
    {
        var failures = Items(answer, "gate", "failures").Select(failure => FirstLine(Text(failure) ?? "")).Where(line => line.Length > 0).ToList();
        var lines = failures.Take(Named).Select(failure => $"  {failure}").ToList();
        if (failures.Count > Named)
            lines.Add($"  and {failures.Count - Named} more");
        if (failures.Count == 0 || failures.Contains(TestsFailed))
            lines.Add("DYTEST does not name a test that failed: run the project's own test command in this checkout to see it.");
        return lines;
    }

    private static string FirstLine(string text) => text.Split('\n').Select(line => line.Trim()).FirstOrDefault(line => line.Length > 0) ?? "";
}

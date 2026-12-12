namespace DynaDocs.Tests.Merge;

using DynaDocs.Commands;
using DynaDocs.Tests.Integration;

[Collection("Integration")]
[Trait("Job", "contract: DYD-2536 opening before independent review")]
public sealed class PrOpeningTests : IDisposable
{
    private const string Pending = "Pending independent review.";
    private const string Body = """
        **Door:** two-way

        Add a frame for [DYD-2536](https://linear.app/example/issue/DYD-2536).

        <details>
        <summary>For agents: summary, evidence, review</summary>

        ## Summary

        ```diff
        + frame
        ```

        ## Evidence

        - **Before:** no frame
          **After:** frame visible

        ## Blast Radius

        Layout

        ## Independent review

        Pending independent review.

        </details>
        """;

    private readonly MergeScenario _merge = new();
    private readonly string _tree;
    private readonly string _file;

    public PrOpeningTests()
    {
        _tree = Path.Combine(_merge.Root, "tree");
        PushedRepository.Create(_tree, Path.Combine(_merge.Root, "origin.git"));
        var workspace = Directory.CreateDirectory(Path.Combine(_tree, "dydo", "agents", "workspace"));
        _file = Path.Combine(workspace.FullName, "pr-body-DYD-2536.md");
    }

    public void Dispose() => _merge.Dispose();

    private Task<(int Exit, string Stdout, string Stderr)> Check(params string[] args) =>
        ConsoleCapture.AllAsync(() => PrReadyCommand.Create().Parse([_tree, .. args]).InvokeAsync());

    [Fact]
    public async Task Opening_RequiresABodyFile()
    {
        var result = await Check("--opening");
        Assert.True(result.Exit == 1, $"expected refusal, got {result}");
        Assert.Contains("--opening requires --body", result.Stderr);
    }

    [Theory]
    [InlineData("DYD-2536", "the ticket")]
    [InlineData("**Door:** two-way", "")]
    [InlineData("<details>", "")]
    [InlineData("<details>", "<details>\n<details>")]
    [InlineData("</details>", "")]
    [InlineData("</details>", "</details>\n\n## Notes")]
    [InlineData("</summary>", "")]
    [InlineData("## Summary", "## Evidence")]
    [InlineData("## Evidence", "")]
    [InlineData("## Blast Radius", "### Blast Radius")]
    [InlineData("Layout", "")]
    [InlineData("## Independent review", "## Independent review\n\n## Independent review")]
    [InlineData("## Independent review", "## Independent review ###")]
    [InlineData("+ frame", "## INDEPENDENT REVIEW")]
    [InlineData("Layout", "Layout\n\nFAIL — rubric/type: code; candidate abcdef0")]
    [InlineData(Pending, "")]
    [InlineData(Pending, "Pending independent review")]
    [InlineData(Pending, Pending + "\n" + Pending)]
    [InlineData(Pending, "    " + Pending)]
    [InlineData(Pending, "```\n" + Pending + "\n```")]
    [InlineData(Pending, Pending + "\nPASS - rubric/type: code; candidate abcdef0")]
    [InlineData(Pending, "PASS - rubric/type: code; candidate abcdef0")]
    public async Task Opening_RejectsAmbiguousOrIncompleteBodies(string original, string replacement)
    {
        File.WriteAllText(_file, Body.ReplaceLineEndings("\n").Replace(original, replacement));
        var result = await Check("--opening", "--body", _file);
        Assert.True(result.Exit == 1, $"expected refusal, got {result}");
        Assert.Contains("not ready:", result.Stderr);
    }

    [Fact]
    public async Task Opening_StillChecksTheTree()
    {
        File.WriteAllText(_file, Body);
        File.WriteAllText(Path.Combine(_tree, "new.txt"), "untracked");
        var result = await Check("--opening", "--body", _file);
        Assert.True(result.Exit == 1, $"expected refusal, got {result}");
        Assert.Contains("untracked files: new.txt", result.Stderr);
    }

    [Fact]
    public async Task Pending_AllowsOnlyOpening_UntilReviewerReplacesTheLine()
    {
        var body = Body.ReplaceLineEndings("\r\n") + "\r\n";
        File.WriteAllText(_file, body);
        var opening = await Check("--opening", "--body", _file);
        Assert.True(opening.Exit == 0, $"expected opening, got {opening}");
        Assert.Contains("pending", opening.Stdout, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("PASS", opening.Stdout);

        var ready = await Check("--body", _file);
        Assert.True(ready.Exit == 1, $"expected refusal, got {ready}");
        Assert.Contains("no reviewer 'PASS", ready.Stderr);
        _merge.PullJson["body"] = body;
        var refused = _merge.Merge();
        Assert.True(refused.Exit == 1, $"expected merge refusal, got {refused}");
        Assert.Contains("no PASS for candidate", refused.Stderr);
        Assert.Empty(_merge.GitHub.Writes);

        var reviewed = body.Replace(Pending, $"PASS - rubric/type: code; candidate {MergeScenario.Sha}; "
            + $"base {MergeScenario.ReviewBase}; review https://linear.app/example/issue/DYD-2537");
        File.WriteAllText(_file, reviewed);
        var reviewedReady = await Check("--body", _file);
        Assert.True(reviewedReady.Exit == 0, $"expected ready, got {reviewedReady}");
        using var passed = new MergeScenario();
        passed.PullJson["body"] = reviewed;
        var merged = passed.Merge();
        Assert.True(merged.Exit == 0, $"expected reviewed merge, got {merged}");
        Assert.Single(passed.GitHub.Writes);
    }
}

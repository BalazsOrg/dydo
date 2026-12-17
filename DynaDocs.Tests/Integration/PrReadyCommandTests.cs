namespace DynaDocs.Tests.Integration;

using DynaDocs.Commands;
using DynaDocs.Services;
using static DynaDocs.Tests.Integration.PushedRepository;

/// <summary>
/// <c>dydo pr-ready</c> on a real temp repository pushed to a bare origin (DYD-374).
/// </summary>
[Collection("Integration")]
[Trait("Job", "contract: DYD-374; DYD-391")]
public sealed class PrReadyCommandTests : IDisposable
{
    private const string GoodBody = """
        Closes DYD-374.

        ## Independent review

        ```text
        PASS - rubric/type: code; contract DYD-374 description; candidate abcdef0; base def0123; reviewer/model: r. Checks: ok.
        ```
        """;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "dydo-pr-ready-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly string _tree;

    public PrReadyCommandTests()
    {
        _tree = Path.Combine(_root, "tree");
        Create(_tree, Path.Combine(_root, "origin.git"));
        AddTarget(_tree);
    }

    public void Dispose() => LinkSafeDelete.DeleteTree(_root);

    [Fact]
    public async Task CleanAndPushed_IsReady()
    {
        var (exit, stdout, stderr) = await PrReady(_tree);

        Assert.Equal(0, exit);
        Assert.Contains("ready: ", stdout);
        Assert.Empty(stderr);
    }

    [Fact]
    public async Task CleanAndPushedWithAGoodBody_IsReady()
    {
        var (exit, stdout, _) = await PrReady(_tree, "--body", BodyFile(GoodBody));

        Assert.Equal(0, exit);
        Assert.Contains("PASS review", stdout);
    }

    // DYD-391: LC's PR bodies (bodnarbalazs/LC#473) write the review line with an em dash.
    [Theory]
    [InlineData("PASS — rubric/type: code; contract LC-1111 description as of 2026-10-26T20:51:09.455Z; candidate 2148f550; base f65e5647; reviewer/model: reviewer/claude-opus-5-5 (requested identity, requested effort high; fresh round-3 code review); applicable tests 83/83.")]
    [InlineData("PASS – rubric/type: code; contract DYD-374 description; candidate abcdef0; base def0123; reviewer/model: r.")]
    [InlineData("PASS—rubric/type: code; contract DYD-374 description; candidate abcdef0; base def0123; reviewer/model: r.")]
    public async Task ReviewLineWithAnEnOrEmDash_IsReady(string passLine)
    {
        var body = $"Closes LC-1111.\n\n## Independent review\n\n{passLine}\n\nChecks: I read the whole candidate.\n";

        var (exit, stdout, stderr) = await PrReady(_tree, "--body", BodyFile(body));

        Assert.True(exit == 0, stderr);
        Assert.Contains("PASS review", stdout);
    }

    [Theory]
    [InlineData("PASS - rubric/type: code, fix-hop re-review.")]
    [InlineData("PASS - rubric/type: code")]
    [InlineData("PASS - rubric/type: code; base def0123")]
    [InlineData("PASS - rubric/type: spec; candidate abcdef0; base def0123")]
    [InlineData("PASS - rubric/type: code; candidate abc; base def0123")]
    [InlineData("PASS - rubric/type: code; candidate abcdef0g; base def0123")]
    [InlineData("PASS - rubric/type: code; candidate abcdef0123456789abcdef0123456789abcdef01234; base def0123")]
    [InlineData("PASS - rubric/type: code; Checks: candidate abcdef0; base def0123")]
    [InlineData("FAIL - rubric/type: code; candidate abcdef0; base def0123")]
    public async Task UnusablePass_IsNotReady(string line)
    {
        var body = $"Closes DYD-618.\n\n## Independent review\n{line}\n";

        var (exit, _, stderr) = await PrReady(_tree, "--body", BodyFile(body));

        Assert.Equal(1, exit);
        Assert.Contains("candidate <SHA>; base <SHA>", stderr);
        Assert.Contains("code, docs or merge", stderr);
    }

    [Theory]
    [InlineData("code", " ", " ")]
    [InlineData("docs", ": ", " ")]
    [InlineData("merge", " ", ": ")]
    [InlineData("Code", ": ", ": ")]
    public async Task CanonicalAndColonFields_AreReadyWithoutResolvingCommits(string rubric, string candidateSeparator, string baseSeparator)
    {
        var body = $"Closes DYD-624.\n\n## INDEPENDENT REVIEW\r\n```text\r\n  PASS—rubric/type: {rubric}; candidate{candidateSeparator}`ABCDEF0`; base{baseSeparator}`DEF0123`.\r\n```\r\n";

        var (exit, _, stderr) = await PrReady(_tree, "--body", BodyFile(body));

        Assert.True(exit == 0, stderr);
    }

    [Fact]
    public async Task DirtyTree_ListsStagedUnstagedAndUntrackedEachOnItsOwnLine()
    {
        File.WriteAllText(Path.Combine(_tree, "staged.txt"), "s\n");
        Git(_tree, "add", "staged.txt");
        File.WriteAllText(Path.Combine(_tree, "readme.md"), "changed\n");
        File.WriteAllText(Path.Combine(_tree, "new.txt"), "n\n");

        var (exit, _, stderr) = await PrReady(_tree);

        Assert.Equal(1, exit);
        var lines = stderr.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Contains("not ready: staged changes: staged.txt", lines);
        Assert.Contains("not ready: unstaged changes: readme.md", lines);
        Assert.Contains("not ready: untracked files: new.txt", lines);
    }

    [Fact]
    public async Task StagedRename_NamesOnlyTheNewPath()
    {
        Git(_tree, "mv", "readme.md", "renamed.md");

        var (exit, _, stderr) = await PrReady(_tree);

        Assert.Equal(1, exit);
        var lines = stderr.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal(["not ready: staged changes: renamed.md"], lines);
        Assert.DoesNotContain("dme.md", stderr.Replace("renamed.md", ""));
    }

    [Fact]
    public async Task IgnoredFile_DoesNotCount()
    {
        Directory.CreateDirectory(Path.Combine(_tree, "dydo", "agents"));
        File.WriteAllText(Path.Combine(_tree, "dydo", "agents", "evidence.md"), "e\n");

        var (exit, _, _) = await PrReady(_tree);

        Assert.Equal(0, exit);
    }

    [Fact]
    public async Task UnpushedCommit_NamesTheUpstream()
    {
        File.WriteAllText(Path.Combine(_tree, "more.txt"), "m\n");
        Commit(_tree, "more");

        var (exit, _, stderr) = await PrReady(_tree);

        Assert.Equal(1, exit);
        Assert.Contains("not ready: HEAD differs from its upstream origin/feature (1 ahead, 0 behind)", stderr);
    }

    [Fact]
    public async Task NoUpstream_IsNotReady()
    {
        Git(_tree, "switch", "-c", "local-only");

        var (exit, _, stderr) = await PrReady(_tree);

        Assert.Equal(1, exit);
        Assert.Contains("not ready: HEAD has no upstream", stderr);
    }

    [Fact]
    public async Task NotAGitTree_IsNotReady()
    {
        var plain = Path.Combine(_root, "plain");
        Directory.CreateDirectory(plain);

        var (exit, _, stderr) = await PrReady(plain);

        Assert.Equal(1, exit);
        Assert.Contains($"not ready: {plain} is not inside a git work tree", stderr);
    }

    [Fact]
    public async Task BodyWithoutTicketKey_IsNotReady()
    {
        var (exit, _, stderr) = await PrReady(_tree, "--body", BodyFile(GoodBody.Replace("DYD-374", "the ticket")));

        Assert.Equal(1, exit);
        Assert.Contains("not ready: the body names no ticket key", stderr);
        Assert.DoesNotContain("Independent review", stderr);
    }

    [Fact]
    public async Task BodyWithoutReviewSection_IsNotReady()
    {
        var (exit, _, stderr) = await PrReady(_tree, "--body", BodyFile("Closes DYD-374.\n\nPASS - rubric/type: code\n"));

        Assert.Equal(1, exit);
        Assert.Contains("not ready: the body has no '## Independent review' section", stderr);
    }

    [Fact]
    public async Task ReviewSectionWithoutPassBlock_IsNotReady()
    {
        var body = "Closes DYD-374.\n\n## Independent review\n\nlooks fine\n\n## Notes\n\nPASS - rubric/type: code\n";

        var (exit, _, stderr) = await PrReady(_tree, "--body", BodyFile(body));

        Assert.Equal(1, exit);
        Assert.Contains("not ready: the '## Independent review' section holds no reviewer 'PASS - rubric/type: ...' block", stderr);
    }

    // Committed and pushed, so only the config stands between the tree and ready. With the docs
    // under manual/ and a leftover dydo/ without an index, reading the config as absent finds the
    // fallback dydo/ for the changelog check and no docs folder for the warning scan.
    [Theory]
    [Trait("Job", "trap: DYD-1743 a malformed dydo.json read as absent let pr-ready call the tree ready")]
    [InlineData("dydo")]
    [InlineData("manual")]
    public async Task MalformedConfig_IsNotReady(string root)
    {
        Directory.CreateDirectory(Path.Combine(_tree, root));
        File.WriteAllText(Path.Combine(_tree, root, "index.md"), "# Index\n");
        Directory.CreateDirectory(Path.Combine(_tree, "dydo"));
        File.WriteAllText(Path.Combine(_tree, "dydo", "notes.md"), "# Notes\n");
        File.WriteAllText(Path.Combine(_tree, "dydo.json"), $$"""{"structure": {"root": "{{root}}"},""");
        Commit(_tree, "malformed config");
        Git(_tree, "push");

        var (exit, _, stderr) = await PrReady(_tree);

        Assert.True(exit == 1, $"exit {exit}: {stderr}");
        Assert.Contains("not ready: dydo.json has Invalid JSON", stderr);
    }

    [Fact]
    public async Task EveryProblemIsListed()
    {
        File.WriteAllText(Path.Combine(_tree, "new.txt"), "n\n");

        var (exit, _, stderr) = await PrReady(_tree, "--body", BodyFile("nothing here\n"));

        Assert.Equal(1, exit);
        Assert.Contains("untracked files: new.txt", stderr);
        Assert.Contains("no ticket key", stderr);
        Assert.Contains("no '## Independent review' section", stderr);
    }

    private string BodyFile(string body)
    {
        var path = Path.Combine(_root, "body.md");
        File.WriteAllText(path, body);
        return path;
    }

    private static async Task<(int Exit, string Stdout, string Stderr)> PrReady(params string[] args) =>
        await ConsoleCapture.AllAsync(() => PrReadyCommand.Create().Parse(args).InvokeAsync());
}

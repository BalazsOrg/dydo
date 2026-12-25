namespace DynaDocs.Tests.Integration.Archive;

using DynaDocs.Tests.Machine.Clean;
using static DynaDocs.Tests.Machine.Clean.CleanCase;

/// <summary>What Git says of a worktree that <c>dydo archive restore</c> brought back: what it says of the same files in a fresh checkout.</summary>
[Collection("Integration")]
public sealed class ArchiveRestoredStatusTests : IDisposable
{
    private readonly CleanCase _case = new();

    public void Dispose() => _case.Dispose();

    // Git looks again at a file written in the same second as the index, so a file whose checkout takes one comes after crlf.txt.
    [Theory]
    [InlineData("*.txt text\n", " M crlf.txt\n?? .gitattributes\n")]
    [InlineData("*.md text\n", "?? .gitattributes\n")]
    [Trait("Job", "trap: DYD-3961, a restore refreshed the index before the untracked .gitattributes came back, so git add -A left out a file the entry lists as changed; twin: an attribute that changes nothing lists nothing")]
    public void AnUntrackedGitattributes_CountsAfterTheRestore(string attributes, string expected)
    {
        Write(_case.Main, "crlf.txt", "one\r\ntwo\r\n");
        CommitFile(_case.Main, "later.slow", "slow\n");
        File.AppendAllText(Path.Combine(_case.Main, ".git", "info", "attributes"), "*.slow filter=slow\n");
        Git(_case.Main, "config", "filter.slow.smudge", "sleep 1; cat");
        Git(_case.Main, "push", "-q", "origin", "master");
        var tree = _case.AddWorktree("feature");
        Write(tree, ".gitattributes", attributes);
        var cleaned = _case.Clean(tree);
        Assert.True(cleaned.Code == 0, cleaned.Stdout);

        var (code, output) = DydoCli.RunCombined("archive", "restore", Path.GetFileName(Assert.Single(_case.ArchiveEntries())));

        Assert.True(code == 0, output);
        Assert.Equal(expected, Git(tree, "status", "--porcelain").Text);
    }
}

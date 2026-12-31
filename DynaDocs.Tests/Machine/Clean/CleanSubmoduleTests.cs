namespace DynaDocs.Tests.Machine.Clean;

using Dytest.TestTags;
using static CleanCase;

[Collection("Integration")]
public sealed class CleanSubmoduleTests : IDisposable
{
    private readonly CleanCase _case = new();

    public void Dispose() => _case.Dispose();

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("submodule work was lost with its tree; staged, unstaged or untracked changes, or a commit on HEAD, a branch, a tag or the stash that no remote ref reaches, skip the tree with a reason naming the submodule")]
    [InlineData("untracked", "has uncommitted or untracked changes")]
    [InlineData("unstaged", "has uncommitted or untracked changes")]
    [InlineData("staged", "has uncommitted or untracked changes")]
    [InlineData("a commit on HEAD", "has commits on no remote ref")]
    [InlineData("a commit on a branch", "has commits on no remote ref")]
    [InlineData("a commit on a tag", "has commits on no remote ref")]
    [InlineData("the stash", "has commits on no remote ref")]
    [Trait("Job", "trap: DYD-362 submodule work was lost with its tree; staged, unstaged or untracked changes, or a commit on HEAD, a branch, a tag or the stash that no remote ref reaches, skip the tree with a reason naming the submodule")]
    public void ASubmoduleHoldingWork_KeepsTheTree_NamingTheSubmodule(string work, string problem)
    {
        var tree = _case.AddWorktree("feature");
        var submodule = _case.AddSubmodule(tree);
        switch (work)
        {
            case "untracked":
                Write(submodule, "draft.txt", "only here\n");
                break;
            case "unstaged":
                Write(submodule, "lib.txt", "changed\n");
                break;
            case "staged":
                Write(submodule, "lib.txt", "changed\n");
                Git(submodule, "add", "lib.txt");
                break;
            case "a commit on HEAD":
                CommitFile(submodule, "lib.txt", "local only\n");
                break;
            case "the stash":
                Write(submodule, "lib.txt", "side work\n");
                Git(submodule, "stash", "-q");
                break;
            default:
                Git(submodule, "checkout", "-q", "-b", "side");
                CommitFile(submodule, "lib.txt", "side work\n");
                if (work == "a commit on a tag")
                    Git(submodule, "tag", "side-tag");
                Git(submodule, "checkout", "-q", "master");
                if (work == "a commit on a tag")
                    Git(submodule, "branch", "-q", "-D", "side");
                break;
        }

        var (code, stdout, _) = _case.Clean("feature");

        Assert.Equal(2, code);
        Assert.True(Directory.Exists(submodule));
        Assert.True(_case.HasBranch("feature"));
        Assert.Empty(_case.ArchiveEntries());
        var line = LineFor(stdout, tree);
        Assert.StartsWith($"skipped {tree}: submodule lib {problem}", line);
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-archive-clean.md dydo archive clean, a worktree whose submodules are clean and pushed is removed as usual")]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean, a worktree whose submodules are clean and pushed is removed as usual")]
    public void ATreeWithACleanPushedSubmodule_IsRemoved()
    {
        var tree = _case.AddWorktree("feature");
        _case.AddSubmodule(tree);

        var (code, stdout, stderr) = _case.Clean("feature");

        Assert.True(code == 0, stdout + stderr);
        Assert.False(Directory.Exists(tree));
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a worktree whose pushed submodule stands at another commit than the index says, as after a pull, was removed with an entry no restore accepted, then refused; it goes, and restore says where the submodule stood")]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Job", "trap: DYD-3807 blocker 4 and DYD-3913, a worktree whose pushed submodule stands at another commit than the index says, as after a pull, was removed with an entry no restore accepted, then refused; it goes, and restore says where the submodule stood")]
    public void ASubmoduleAtAnotherPushedCommit_DoesNotStopTheClean_AndRestoreNamesTheCommit(bool staged)
    {
        var tree = _case.AddWorktree("feature");
        var submodule = _case.AddSubmodule(tree);
        CommitFile(submodule, "second.txt", "second\n");
        Git(submodule, "push", "-q", "origin", "HEAD:refs/heads/second");
        Git(submodule, "fetch", "-q", "origin");
        if (staged)
            Git(tree, "add", "lib");
        var moved = Git(submodule, "rev-parse", "HEAD").Text.Trim();

        var (code, stdout, _) = _case.Clean("feature");

        Assert.True(code == 0, stdout);
        Assert.False(Directory.Exists(submodule));
        var (restored, output) = DydoCli.RunCombined("archive", "restore", Path.GetFileName(Assert.Single(_case.ArchiveEntries())));
        Assert.True(restored == 0, output);
        Assert.Equal(staged, Git(tree, "ls-files", "--stage", "lib").Text.Contains(moved, StringComparison.Ordinal));
        Assert.Equal(!staged, output.Contains($"submodule lib stood at {moved}", StringComparison.Ordinal));
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a dry run refreshed the index; dydo runs git with optional locks off, so a dry run leaves the tree's and its submodule's index as they were")]
    [Trait("Job", "trap: DYD-362 a dry run refreshed the index; dydo runs git with optional locks off, so a dry run leaves the tree's and its submodule's index as they were")]
    public void ADryRun_LeavesTheIndexOfTheTreeAndItsSubmoduleUnchanged()
    {
        var tree = _case.AddWorktree("feature");
        var submodule = _case.AddSubmodule(tree);
        var indexes = new[] { tree, submodule }
            .Select(repository => Git(repository, "rev-parse", "--path-format=absolute", "--git-path", "index").Text.Trim())
            .ToList();
        var stale = DateTime.UtcNow.AddHours(-1);
        foreach (var index in indexes)
            File.SetLastWriteTimeUtc(index, stale.AddMinutes(-10));
        File.SetLastWriteTimeUtc(Path.Combine(tree, "readme.md"), stale);
        File.SetLastWriteTimeUtc(Path.Combine(submodule, "lib.txt"), stale);
        var before = indexes.Select(index => (File.ReadAllBytes(index), File.GetLastWriteTimeUtc(index))).ToList();

        var (code, stdout, stderr) = _case.Clean("feature", "--dry-run");

        Assert.True(code == 0, stdout + stderr);
        for (var i = 0; i < indexes.Count; i++)
        {
            Assert.Equal(before[i].Item1, File.ReadAllBytes(indexes[i]));
            Assert.Equal(before[i].Item2, File.GetLastWriteTimeUtc(indexes[i]));
        }
    }
}

namespace DynaDocs.Tests.Machine.Clean;

using Dytest.TestTags;
using static CleanCase;

[Collection("Integration")]
public sealed class CleanCommitTests : IDisposable
{
    private readonly CleanCase _case = new();
    private readonly List<string> _commits = [];

    private string Tree => Path.Combine(_case.Root, "feature-tree");

    public void Dispose() => _case.Dispose();

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("dydo archive clean deleted a branch with no changes left to merge and kept none of its commits, because the branch counted as holding them until it was gone")]
    [InlineData("a commit and its revert, never pushed", false)]
    [InlineData("a commit and its revert, never pushed", true)]
    [InlineData("squash-merged, its branch gone from origin", false)]
    [InlineData("squash-merged, its branch gone from origin after the run", false)]
    [InlineData("a commit and its revert, pushed, its branch gone from origin after the run", false)]
    [InlineData("two branches at one commit, both going", true)]
    [InlineData("a repository without reflogs", false)]
    [InlineData("another name for the branch that goes", false)]
    [Trait("Job", "trap: DYD-4376 dydo archive clean deleted a branch with no changes left to merge and kept none of its commits, because the branch counted as holding them until it was gone")]
    public void ABranchThatGoes_ComesBackWithEveryCommit(string state, bool all)
    {
        AddBranch(state);
        var tip = _case.Tip("feature");

        var target = all ? "--all" : Tree;
        var dry = _case.Clean("--dry-run", target);
        var (code, stdout, stderr) = _case.Clean(target);

        Assert.True(code == 0 && dry.Code == 0, dry.Stdout + stdout);
        Assert.Contains("branch feature deleted (no changes left to merge", stdout);
        Assert.Contains($"archived and removed {Tree}", stdout);
        Assert.Contains($"would archive and remove {Tree}", dry.Stdout);
        Assert.Contains($"commit     {tip} and its history", stderr);
        if (state.EndsWith("after the run", StringComparison.Ordinal))
            Git(_case.Origin, "update-ref", "-d", "refs/heads/feature");
        AssertAllComeBack();
        Assert.Equal(tip, _case.Tip("feature"));
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a detached worktree went without a copy of a commit that something else held only for now, or that only git's garbage collection still knew of")]
    [InlineData("its commit is held only by a branch the same run deletes later")]
    [InlineData("its commit is held only by a pushed branch that origin deletes later")]
    [InlineData("only the first side of a line in its log names the commit")]
    [InlineData("only the log of its private ref names the commit")]
    [Trait("Job", "trap: DYD-4376 a detached worktree went without a copy of a commit that something else held only for now, or that only git's garbage collection still knew of")]
    public void ADetachedWorktree_ComesBackWithEveryCommit(string state)
    {
        var loose = Path.Combine(_case.Root, "a-loose");
        switch (state)
        {
            case "its commit is held only by a branch the same run deletes later":
                AddBranch("a commit and its revert, never pushed");
                Git(_case.Main, "worktree", "add", "-q", "--detach", loose, _commits[0]);
                break;
            case "its commit is held only by a pushed branch that origin deletes later":
                Git(_case.Main, "worktree", "add", "-q", "--detach", loose);
                Add(loose, "only.txt");
                Git(loose, "push", "-q", "origin", "HEAD:refs/heads/pr");
                Git(_case.Main, "fetch", "-q", "origin");
                break;
            case "only the first side of a line in its log names the commit":
                Git(_case.Main, "worktree", "add", "-q", "--detach", loose);
                Add(loose, "only.txt");
                Git(loose, "checkout", "-q", "master^{commit}");
                KeepLastLine(Git(loose, "rev-parse", "--path-format=absolute", "--git-path", "logs/HEAD").Text.Trim());
                break;
            default:
                Git(_case.Main, "worktree", "add", "-q", "--detach", loose);
                Git(loose, "config", "core.logAllRefUpdates", "always");
                _commits.Add(Orphan());
                Git(loose, "update-ref", "refs/worktree/mine", _commits[0]);
                Git(loose, "update-ref", "refs/worktree/mine", "master");
                break;
        }

        var (code, stdout, _) = _case.Clean("--all");

        Assert.True(code == 0, stdout);
        Assert.Contains($"archived and removed {loose}", stdout);
        if (state.Contains("origin deletes later", StringComparison.Ordinal))
            Git(_case.Origin, "update-ref", "-d", "refs/heads/pr");
        AssertAllComeBack();
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("only the first side of a line in the log of a merged branch names a commit reset away; it went with the branch")]
    [Trait("Job", "trap: DYD-4376 only the first side of a line in the log of a merged branch names a commit reset away; it went with the branch")]
    public void WhatAMergedBranchsLogStillNames_ComesBack()
    {
        Git(_case.Main, "worktree", "add", "-q", "-b", "feature", Tree);
        Add(Tree, "only.txt");
        Git(Tree, "reset", "-q", "--hard", "master");
        KeepLastLine(Git(Tree, "rev-parse", "--path-format=absolute", "--git-path", "logs/HEAD").Text.Trim());
        KeepLastLine(Git(Tree, "rev-parse", "--path-format=absolute", "--git-path", "logs/refs/heads/feature").Text.Trim());

        var (code, stdout, _) = _case.Clean(Tree);

        Assert.True(code == 0, stdout);
        Assert.Contains("branch feature deleted (merged into origin/master)", stdout);
        AssertAllComeBack();
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-archive-clean.md What is archived, a commit that a tag, a branch that stays or origin's default branch holds is not archived")]
    [InlineData("merged")]
    [InlineData("a tag")]
    [InlineData("a branch that stays")]
    [Trait("Job", "contract: dydo-commands-archive-clean.md What is archived, a commit that a tag, a branch that stays or origin's default branch holds is not archived")]
    public void ACommitThatStaysHeld_NeedsNoEntry(string holder)
    {
        AddBranch("a commit and its revert, never pushed");
        if (holder == "merged")
            Git(Tree, "push", "-q", "origin", "feature:master");
        else
            Git(_case.Main, holder == "a tag" ? "tag" : "branch", "kept", "feature");

        var (code, stdout, stderr) = _case.Clean(Tree);

        Assert.True(code == 0, stdout);
        Assert.StartsWith($"removed {Tree}; branch feature deleted", LineFor(stdout, Tree));
        Assert.Empty(stderr);
        Assert.Empty(_case.ArchiveEntries());
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("the fetch of dydo archive clean pruned the copy of a branch origin had dropped, which could be the last thing that named its commit")]
    [Trait("Job", "trap: DYD-4376 the fetch of dydo archive clean pruned the copy of a branch origin had dropped, which could be the last thing that named its commit")]
    public void ACopyOfABranchOriginDropped_Stays()
    {
        var commit = Orphan();
        Git(_case.Main, "push", "-q", "origin", $"{commit}:refs/heads/gone");
        Git(_case.Main, "fetch", "-q", "origin");
        Git(_case.Origin, "update-ref", "-d", "refs/heads/gone");
        Git(_case.Main, "config", "fetch.prune", "true");

        var (code, stdout, _) = _case.Clean(_case.AddWorktree("other"));

        Assert.True(code == 0, stdout);
        Assert.Equal(commit, _case.Tip("refs/remotes/origin/gone"));
    }

    private void AddBranch(string state)
    {
        if (state == "a repository without reflogs")
            Git(_case.Main, "config", "core.logAllRefUpdates", "false");
        Git(_case.Main, "worktree", "add", "-q", "-b", "feature", Tree);
        Add(Tree, "one.txt");
        if (state.StartsWith("squash-merged", StringComparison.Ordinal))
        {
            Add(Tree, "two.txt");
            Add(Tree, "three.txt");
            Git(Tree, "push", "-q", "origin", "feature");
            _case.SquashIntoOriginMaster("feature");
        }
        else
        {
            Git(Tree, "revert", "--no-edit", "HEAD");
            _commits.Add(_case.Tip("feature"));
        }
        if (state.Contains("pushed, its branch", StringComparison.Ordinal))
            Git(Tree, "push", "-q", "origin", "feature");
        if (state == "squash-merged, its branch gone from origin")
            Git(_case.Origin, "update-ref", "-d", "refs/heads/feature");
        if (state == "two branches at one commit, both going")
            Git(_case.Main, "worktree", "add", "-q", "-b", "second", Path.Combine(_case.Root, "second-tree"), "feature");
        if (state == "another name for the branch that goes")
            Git(_case.Main, "symbolic-ref", "refs/heads/alias", "refs/heads/feature");
    }

    private void Add(string tree, string file)
    {
        CommitFile(tree, file, $"only in {file}\n");
        _commits.Add(Git(tree, "rev-parse", "HEAD").Text.Trim());
    }

    private string Orphan() => Git(_case.Main, "commit-tree", "-m", "only here", "master^{tree}").Text.Trim();

    private static void KeepLastLine(string log) => File.WriteAllLines(log, File.ReadAllLines(log)[^1..]);

    private void AssertAllComeBack()
    {
        Git(_case.Main, "fetch", "-q", "--prune", "origin");
        Git(_case.Main, "reflog", "expire", "--expire=now", "--expire-unreachable=now", "--all");
        Git(_case.Main, "gc", "-q", "--prune=now");
        foreach (var entry in _case.ArchiveEntries())
        {
            var (code, output) = DydoCli.RunCombined("archive", "restore", Path.GetFileName(entry));
            Assert.True(code == 0, output);
        }
        Assert.NotEmpty(_commits);
        Assert.All(_commits, commit => Assert.Contains(Git(_case.Main, "for-each-ref", "--format=%(refname)", "--contains", commit).Text.Split('\n')
                .Concat(Git(_case.Main, "worktree", "list", "--porcelain").Text.Split('\n').Where(line => line == "HEAD " + commit)),
            name => name.StartsWith("refs/heads/", StringComparison.Ordinal) || name.StartsWith("refs/dydo-restored/", StringComparison.Ordinal) || name.StartsWith("HEAD ", StringComparison.Ordinal)));
    }
}

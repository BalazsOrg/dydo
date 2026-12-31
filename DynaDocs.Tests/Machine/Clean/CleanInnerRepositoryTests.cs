namespace DynaDocs.Tests.Machine.Clean;

using Dytest.TestTags;
using static CleanCase;

[Collection("Integration")]
public sealed class CleanInnerRepositoryTests : IDisposable
{
    private const string Changes = "submodule lib has uncommitted or untracked changes";
    private const string Lost = "has commits its remotes no longer hold";
    private const string Stored = "git still keeps a submodule that is not checked out, in ";
    private const string Clone = "it contains another Git repository, lib/bin/tool/, which ";

    private readonly CleanCase _case = new();

    private string Library => Path.Combine(_case.Root, "lib-origin");

    public void Dispose() => _case.Dispose();

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("work in a submodule that its own git status and remote-tracking refs do not show went with the worktree without a word")]
    [InlineData("an edit hidden by assume-unchanged", Changes)]
    [InlineData("a new file while it is marked inactive", Changes)]
    [InlineData("a pushed branch that is gone from the remote", "submodule lib " + Lost)]
    [InlineData("a branch gone from the remote that a killed run had fetched", "submodule lib " + Lost)]
    [InlineData("a commit only refs/original names", "submodule lib " + Lost)]
    [InlineData("a commit only a remote in the same tree has", "submodule lib has commits on no remote ref, not counting a remote inside this worktree")]
    [InlineData("a file in its folder while it is not set up", "submodule lib is not set up, but its folder holds files")]
    [InlineData("a commit, and it is deinitialized", Stored)]
    [InlineData("a commit, and the worktree's folder is gone", Stored)]
    [InlineData("a branch gone from the remote, and it is deinitialized", Stored)]
    [InlineData("staged work in a linked worktree of its own elsewhere", "submodule lib has a linked worktree outside this one, ")]
    [InlineData("a clone in its build output with a commit never pushed", Clone + "has commits on no remote ref")]
    [InlineData("a clone in its build output with a file never committed", Clone + "has uncommitted or untracked changes")]
    [InlineData("a clone in its build output whose branch is gone from the remote", Clone + Lost)]
    [InlineData("a commit, and it reads another clone's refs", "submodule lib is set to read another place")]
    [InlineData("a commit, and it is deinitialized and reads another clone's refs", Stored)]
    [InlineData("a commit in a repository begun in a tracked folder", "it contains another Git repository, docs/, which has commits on no remote ref")]
    [Trait("Job", "trap: DYD-4001 blocker 1, DYD-4014 and DYD-4873, work in a submodule that its own git status and remote-tracking refs do not show went with the worktree without a word")]
    public void WorkASubmoduleHolds_KeepsTheWorktree(string work, string reason)
    {
        var tree = _case.AddWorktree("feature");
        var submodule = _case.AddSubmodule(tree);
        Arrange(work, tree, submodule);

        var (code, stdout, _) = _case.Clean(tree);

        Assert.True(code == 2, stdout);
        Assert.StartsWith($"skipped {tree}: {reason}", LineFor(stdout, tree));
        Assert.Contains("feature", Git(_case.Main, "worktree", "list", "--porcelain").Text);
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a clone inside that was set to read its files from another place counted as clean, and a file in it went with the worktree without a word")]
    [InlineData("core.worktree")]
    [InlineData("core.bare")]
    [InlineData("commondir")]
    [InlineData("core.worktree of a submodule")]
    [Trait("Job", "trap: DYD-4873 a clone inside that was set to read its files from another place counted as clean, and a file in it went with the worktree without a word")]
    public void ACloneThatGitReadsElsewhere_KeepsTheWorktree(string by)
    {
        var tree = _case.AddWorktree("feature");
        var other = Path.Combine(_case.Root, "other");
        Git(_case.Root, "clone", "-q", _case.Origin, other);
        var inside = Path.Combine(tree, "inside");
        if (by.EndsWith("submodule", StringComparison.Ordinal))
            inside = _case.AddSubmodule(tree);
        else
            Git(_case.Root, "clone", "-q", _case.Origin, inside);
        if (by == "commondir")
            Write(inside, ".git/commondir", Path.Combine(other, ".git") + "\n");
        else
            Git(inside, "config", by.Split(' ')[0], by == "core.bare" ? "true" : other);
        Write(inside, "important.txt", "only here\n");

        var dry = _case.Clean("--dry-run", tree);
        var real = _case.Clean(tree);

        Assert.All(new[] { dry, real }, run => Assert.True(run.Code == 2 && LineFor(run.Stdout, tree).Contains("is set to read another place", StringComparison.Ordinal), $"exit {run.Code}\n{run.Stdout}"));
        Assert.Equal("only here\n", File.ReadAllText(Path.Combine(inside, "important.txt")));
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("refs that are copies of what a remote holds counted as work, so a run that was killed refused the worktree from then on")]
    [InlineData("a run killed while it asked left what it had fetched")]
    [InlineData("git maintenance fetched ahead")]
    [InlineData("only a tag of the remote reaches its branch")]
    [InlineData("it is deinitialized and all is pushed")]
    [Trait("Job", "trap: DYD-4014, refs that are copies of what a remote holds counted as work, so a run that was killed refused the worktree from then on")]
    public void ASubmoduleWhoseWorkIsAllOnItsRemote_Goes(string state)
    {
        var tree = _case.AddWorktree("feature");
        var submodule = _case.AddSubmodule(tree);
        var ahead = Git(submodule, "commit-tree", "-p", "HEAD", "-m", "ahead", "HEAD^{tree}").Text.Trim();
        switch (state)
        {
            case "a run killed while it asked left what it had fetched":
                Git(submodule, "update-ref", "refs/dydo-asked/0/heads/next", ahead);
                break;
            case "git maintenance fetched ahead":
                Git(submodule, "update-ref", "refs/prefetch/remotes/origin/next", ahead);
                break;
            case "only a tag of the remote reaches its branch":
                PushTopic(submodule);
                Git(submodule, "push", "-q", "origin", $"{Git(submodule, "commit-tree", "-p", "topic", "-m", "next", "topic^{tree}").Text.Trim()}:refs/tags/v1");
                Git(Library, "update-ref", "-d", "refs/heads/topic");
                break;
            default:
                Git(tree, "submodule", "-q", "deinit", "-f", "lib");
                break;
        }

        var dry = _case.Clean("--dry-run", tree);
        var (code, stdout, _) = _case.Clean(tree);

        Assert.True(dry.Code == 0 && code == 0, dry.Stdout + stdout);
        Assert.False(Directory.Exists(tree));
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a submodule's own .env and ignored folders went with the worktree and no line named them")]
    [Trait("Job", "trap: DYD-4001 blocker 1, a submodule's own .env and ignored folders went with the worktree and no line named them")]
    public void WhatASubmoduleIgnores_IsNamedAsNotKept()
    {
        var tree = _case.AddWorktree("feature");
        var submodule = _case.AddSubmodule(tree);
        Write(submodule, ".gitignore", ".env\nkeep/\nbin/\n");
        Commit(submodule, "ignore");
        Git(submodule, "push", "-q", "origin", "HEAD:refs/heads/ignore");
        Git(submodule, "fetch", "-q", "origin");
        Commit(tree, "move the library");
        Write(submodule, ".env", "SECRET=1\n");
        Write(submodule, "keep/notes.md", "my notes\n");
        Write(submodule, "bin/out.dll", "regenerable\n");

        var dry = _case.Clean("--dry-run", tree);
        var real = _case.Clean(tree);

        Assert.Equal((0, 0), (dry.Code, real.Code));
        Assert.All(new[] { dry.Stderr, real.Stderr }, warning =>
        {
            Assert.Contains("NOT KEPT   lib/.env", warning);
            Assert.Contains("NOT KEPT   lib/keep/", warning);
            Assert.Contains("copy it out first", warning);
            Assert.DoesNotContain("lib/bin", warning);
        });
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("the line about a silent remote told to remove a git directory outside the worktree, which would have kept the commits")]
    [Trait("Job", "trap: DYD-3837, the line about a silent remote told to remove a git directory outside the worktree, which would have kept the commits")]
    public void AGitDirectoryThatStays_IsNotNamedForRemoval()
    {
        var tree = _case.AddWorktree("feature");
        var outside = Path.Combine(_case.Root, "kept-git");
        var remote = Path.Combine(_case.Root, "tool.git");
        Git(_case.Root, "clone", "-q", "--bare", _case.Origin, remote);
        Git(_case.Main, "clone", "-q", $"--separate-git-dir={outside}", remote, Path.Combine(tree, "bin", "tool"));
        Directory.Move(remote, remote + ".away");

        var (code, stdout, _) = _case.Clean(tree);

        Assert.True(code == 2, stdout);
        Assert.Contains($"or remove {Path.Combine(tree, "bin", "tool")}", stdout);
        Assert.DoesNotContain(outside, stdout);
    }

    private void Arrange(string work, string tree, string submodule)
    {
        switch (work)
        {
            case "an edit hidden by assume-unchanged":
                Git(submodule, "update-index", "--assume-unchanged", "lib.txt");
                Write(submodule, "lib.txt", "hidden\n");
                break;
            case "a new file while it is marked inactive":
                Git(tree, "config", "submodule.lib.active", "false");
                Write(submodule, "draft.txt", "only here\n");
                break;
            case "a pushed branch that is gone from the remote":
                PushTopic(submodule);
                Git(Library, "update-ref", "-d", "refs/heads/topic");
                break;
            case "a branch gone from the remote that a killed run had fetched":
                PushTopic(submodule);
                Git(Library, "update-ref", "-d", "refs/heads/topic");
                Git(submodule, "update-ref", "refs/dydo-asked/0/heads/topic", "topic");
                break;
            case "a commit only refs/original names":
                PushTopic(submodule);
                Git(Library, "update-ref", "-d", "refs/heads/topic");
                Git(submodule, "update-ref", "refs/original/refs/heads/topic", "topic");
                Git(submodule, "branch", "-q", "-D", "topic");
                break;
            case "a commit only a remote in the same tree has":
                Git(tree, "init", "-q", "--bare", "bin/hub.git");
                Git(submodule, "remote", "add", "hub", Path.Combine(tree, "bin", "hub.git"));
                PushTopic(submodule, "hub");
                break;
            case "a commit in a repository begun in a tracked folder":
                CommitFile(tree, "docs/a.md", "a\n");
                Git(tree, "init", "-q", "docs");
                Git(Path.Combine(tree, "docs"), "config", "user.name", "Test");
                Git(Path.Combine(tree, "docs"), "config", "user.email", "test@example.com");
                Commit(Path.Combine(tree, "docs"), "only here");
                break;
            case "a file in its folder while it is not set up":
                Git(tree, "submodule", "-q", "deinit", "-f", "lib");
                Write(submodule, "mine.txt", "only here\n");
                break;
            case "a commit, and it is deinitialized":
                CommitFile(submodule, "lib.txt", "local only\n");
                Git(tree, "submodule", "-q", "deinit", "-f", "lib");
                break;
            case "a commit, and it reads another clone's refs" or "a commit, and it is deinitialized and reads another clone's refs":
                var repository = Git(submodule, "rev-parse", "--absolute-git-dir").Text.Trim();
                Git(_case.Root, "clone", "-q", Library, "clone");
                CommitFile(submodule, "lib.txt", "local only\n");
                Git(submodule, "branch", "mine");
                Git(submodule, "checkout", "-q", "HEAD~1");
                if (work.Contains("deinitialized", StringComparison.Ordinal))
                    Git(tree, "submodule", "-q", "deinit", "-f", "lib");
                File.WriteAllText(Path.Combine(repository, "commondir"), Path.Combine(_case.Root, "clone", ".git") + "\n");
                break;
            case "a branch gone from the remote, and it is deinitialized":
                PushTopic(submodule);
                Git(Library, "update-ref", "-d", "refs/heads/topic");
                Git(tree, "submodule", "-q", "deinit", "-f", "lib");
                break;
            case "staged work in a linked worktree of its own elsewhere":
                var linked = Path.Combine(_case.Root, "linked");
                Git(submodule, "worktree", "add", "-q", "--detach", linked);
                Write(linked, "staged.txt", "only here\n");
                Git(linked, "add", "staged.txt");
                break;
            case "a commit, and the worktree's folder is gone":
                CommitFile(submodule, "lib.txt", "local only\n");
                DynaDocs.Services.LinkSafeDelete.DeleteTree(tree);
                break;
            default:
                Write(submodule, ".gitignore", "bin/\n");
                Commit(submodule, "ignore");
                Git(submodule, "push", "-q", "origin", "HEAD:refs/heads/ignore");
                Git(submodule, "fetch", "-q", "origin");
                AddTool(work, Path.Combine(submodule, "bin", "tool"));
                break;
        }
    }

    private void AddTool(string work, string tool)
    {
        var remote = Path.Combine(_case.Root, "tool.git");
        Git(_case.Root, "clone", "-q", "--bare", _case.Origin, remote);
        Git(_case.Main, "clone", "-q", remote, tool);
        Git(tool, "config", "user.name", "Test");
        Git(tool, "config", "user.email", "test@example.com");
        if (work.EndsWith("never committed", StringComparison.Ordinal))
        {
            Write(tool, "draft.txt", "only here\n");
            return;
        }
        Git(tool, "switch", "-q", "-c", "topic");
        CommitFile(tool, "tool.txt", "only here\n");
        if (work.EndsWith("never pushed", StringComparison.Ordinal))
            return;
        Git(tool, "push", "-q", "origin", "topic");
        Git(remote, "update-ref", "-d", "refs/heads/topic");
    }

    private static void PushTopic(string submodule, string remote = "origin")
    {
        var topic = Git(submodule, "commit-tree", "-p", "HEAD", "-m", "topic", "HEAD^{tree}").Text.Trim();
        Git(submodule, "branch", "-q", "topic", topic);
        Git(submodule, "push", "-q", remote, "topic");
    }
}

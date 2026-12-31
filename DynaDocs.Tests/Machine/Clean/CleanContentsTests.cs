namespace DynaDocs.Tests.Machine.Clean;

using Dytest.TestTags;
using static CleanCase;

[Collection("Integration")]
public sealed class CleanContentsTests : IDisposable
{
    private readonly CleanCase _case = new();

    public void Dispose() => _case.Dispose();

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a repository with work of its own in an ignored folder or in build output and a registered worktree inside the target were destroyed with their work; the target is kept and what it contains is named, in a dry run too")]
    [InlineData("ignored repository", "keep/nested/")]
    [InlineData("repository in build output", "bin/tool/")]
    [InlineData("untracked repository", "mine/")]
    [InlineData("registered worktree", "inner")]
    [Trait("Job", "trap: DYD-3807 blockers 1 and 2 and DYD-3912, a repository with work of its own in an ignored folder or in build output and a registered worktree inside the target were destroyed with their work; the target is kept and what it contains is named, in a dry run too")]
    public void ATreeThatContainsAnotherRepositoryOrWorktree_IsKept(string kind, string named)
    {
        var tree = _case.AddWorktree("feature");
        Write(tree, ".gitignore", "keep/\nbin/\n");
        Commit(tree, "ignore keep");
        var inner = Path.Combine(tree, kind switch { "ignored repository" => "keep/nested", "repository in build output" => "bin/tool", "untracked repository" => "mine", _ => "keep/inner" });
        if (kind == "registered worktree")
            Git(_case.Main, "worktree", "add", "-q", "--detach", inner);
        else
            Git(_case.Main, "clone", "-q", _case.Origin, inner);
        Write(inner, "draft.txt", "only here\n");

        foreach (var args in new[] { new[] { "--dry-run", "feature" }, ["feature"] })
        {
            var (code, stdout, _) = _case.Clean(args);

            Assert.Equal(2, code);
            Assert.StartsWith($"skipped {tree}: it contains another ", LineFor(stdout, tree));
            Assert.Contains(named, LineFor(stdout, tree));
        }
        Assert.Equal("only here\n", File.ReadAllText(Path.Combine(inner, "draft.txt")));
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a pushed, unchanged clone in an ignored folder, as Terraform, SwiftPM or pip make, refused the whole worktree; it can be fetched again, so it goes, named unless it is build output")]
    [InlineData("keep/modules/vpc", true)]
    [InlineData("bin/fetched", false)]
    [Trait("Job", "trap: DYD-3912 a pushed, unchanged clone in an ignored folder, as Terraform, SwiftPM or pip make, refused the whole worktree; it can be fetched again, so it goes, named unless it is build output")]
    public void APushedCloneInAnIgnoredFolder_DoesNotStopTheClean(string folder, bool named)
    {
        var tree = _case.AddWorktree("feature");
        Write(tree, ".gitignore", "keep/\nbin/\n");
        Commit(tree, "ignore keep");
        Git(_case.Main, "clone", "-q", _case.Origin, Path.Combine(tree, folder));

        var (code, stdout, stderr) = _case.Clean("feature");

        Assert.True(code == 0, stdout + stderr);
        Assert.False(Directory.Exists(tree));
        Assert.Equal(named, stderr.Contains($"NOT KEPT   {folder.Split('/')[0]}/", StringComparison.Ordinal));
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a repository inside the worktree went though its commit was only in its own stale remote-tracking ref; its remotes are asked, and its own refs stay as they were")]
    [InlineData("bin/tool", "its branch is gone from the remote", false)]
    [InlineData("keep/tool", "its branch is gone from the remote", false)]
    [InlineData("keep/tool", "the remote cannot be reached", false)]
    [InlineData("keep/tool", "the remote moved on from it", true)]
    [InlineData("keep/tool", "a tag of the remote names it", true)]
    [Trait("Job", "trap: DYD-3951 blocker 2, a repository inside the worktree went though its commit was only in its own stale remote-tracking ref; its remotes are asked, and its own refs stay as they were")]
    public void AnInnerRepositorysCommits_GoOnlyWhenItsRemoteHoldsThem(string folder, string state, bool goes)
    {
        var tree = _case.AddWorktree("feature");
        Write(tree, ".gitignore", "keep/\nbin/\n");
        Commit(tree, "ignore keep");
        var remote = Path.Combine(_case.Root, "tool.git");
        Git(_case.Root, "clone", "-q", "--bare", _case.Origin, remote);
        var inner = Path.Combine(tree, folder);
        Git(_case.Main, "clone", "-q", remote, inner);
        Git(inner, "config", "user.name", "Test");
        Git(inner, "config", "user.email", "test@example.com");
        Git(inner, "switch", "-q", "-c", "topic");
        CommitFile(inner, "tool.txt", "only here\n");
        Git(inner, "push", "-q", "origin", "topic");
        switch (state)
        {
            case "its branch is gone from the remote":
                Git(remote, "update-ref", "-d", "refs/heads/topic");
                break;
            case "the remote cannot be reached":
                Directory.Move(remote, remote + ".away");
                break;
            case "the remote moved on from it":
                var next = Git(inner, "commit-tree", "-p", "topic", "-m", "next", "topic^{tree}").Text.Trim();
                Git(inner, "push", "-q", remote, $"{next}:refs/heads/topic");
                Git(inner, "gc", "-q", "--prune=now");
                break;
            default:
                Git(remote, "tag", "v1", "topic");
                Git(remote, "update-ref", "-d", "refs/heads/topic");
                break;
        }
        var refs = Git(inner, "for-each-ref").Text;

        var (code, stdout, _) = _case.Clean("feature");

        Assert.Equal(goes ? 0 : 2, code);
        Assert.Equal(!goes, Directory.Exists(inner));
        if (goes)
            return;
        Assert.StartsWith($"skipped {tree}: it contains another Git repository, {folder}/", LineFor(stdout, tree));
        Assert.Equal(refs, Git(inner, "for-each-ref").Text);
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("ignored files went with no copy and no word; an ignored folder is named as not kept, in a dry run too, and build output is not")]
    [Trait("Job", "trap: DYD-3807 blocker 1, ignored files went with no copy and no word; an ignored folder is named as not kept, in a dry run too, and build output is not")]
    public void AnIgnoredFolder_IsNamedAsNotKept()
    {
        var tree = _case.AddWorktree("feature");
        Write(tree, ".gitignore", "keep/\nbin/\n");
        Commit(tree, "ignore keep");
        Write(tree, "keep/notes.md", "my notes\n");
        Write(tree, "bin/out.dll", "regenerable\n");

        var dry = _case.Clean("--dry-run", "feature");
        var real = _case.Clean("feature");

        Assert.Equal((0, 0), (dry.Code, real.Code));
        Assert.All(new[] { dry.Stderr, real.Stderr }, warning =>
        {
            Assert.Contains("NOT KEPT   keep/", warning);
            Assert.Contains("copy it out first", warning);
            Assert.Contains("30 days", warning);
            Assert.Contains("delete the branch on the remote", warning);
            Assert.DoesNotContain("dydo archive worktree", warning);
            Assert.DoesNotContain("bin/", warning);
        });
        Assert.Empty(_case.ArchiveEntries());
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a commit held only by a stale remote-tracking ref, by the worktree's HEAD log or by refs/worktree went with the worktree; the entry keeps it and restore gives it a ref")]
    [InlineData("a stale remote-tracking ref")]
    [InlineData("the worktree's own log")]
    [InlineData("the worktree's private ref")]
    [Trait("Job", "trap: DYD-3807 blocker 3 and DYD-3832, a commit held only by a stale remote-tracking ref, by the worktree's HEAD log or by refs/worktree went with the worktree; the entry keeps it and restore gives it a ref")]
    public void ACommitOnlyTheWorktreeKnows_ComesBack(string holder)
    {
        var tree = Path.Combine(_case.Root, "loose");
        Git(_case.Main, "worktree", "add", "-q", "--detach", tree);
        CommitFile(tree, "only.txt", "only here\n");
        var commit = Git(tree, "rev-parse", "HEAD").Text.Trim();
        if (holder == "a stale remote-tracking ref")
        {
            Git(tree, "push", "-q", "origin", "HEAD:refs/heads/abandoned");
            Git(_case.Main, "fetch", "-q", "origin");
            Git(_case.Origin, "update-ref", "-d", "refs/heads/abandoned");
            Assert.Contains("origin/abandoned", Git(_case.Main, "branch", "-r", "--contains", commit).Text);
        }
        else
        {
            if (holder == "the worktree's private ref")
                Git(tree, "update-ref", "refs/worktree/mine", commit);
            Git(tree, "checkout", "-q", "master^{commit}");
            if (holder == "the worktree's private ref")
                Git(tree, "reflog", "expire", "--expire=now", "--expire-unreachable=now", "HEAD");
        }

        var (code, output, _) = _case.Clean(tree);

        Assert.True(code == 0, output);
        Git(_case.Main, "fetch", "-q", "--prune", "origin");
        Git(_case.Main, "reflog", "expire", "--expire=now", "--all");
        Git(_case.Main, "gc", "-q", "--prune=now");
        Restore(Assert.Single(_case.ArchiveEntries()));
        Assert.Equal("only here", Git(_case.Main, "show", $"{commit}:only.txt").Text.Trim());
        if (holder != "a stale remote-tracking ref")
            Assert.Equal(commit, Git(_case.Main, "for-each-ref", "--format=%(objectname)", "refs/dydo-restored").Text.Trim());
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a read-only folder, as Go's module cache makes, stopped the clean half-way through the removal, with files gone and the worktree unregistered")]
    [Trait("Job", "trap: DYD-1261 a read-only folder, as Go's module cache makes, stopped the clean half-way through the removal, with files gone and the worktree unregistered")]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void AReadOnlyFolder_DoesNotStopTheRemoval()
    {
        var tree = _case.AddWorktree("feature");
        Write(tree, "module/f.go", "only here\n");
        const UnixFileMode readOnly = UnixFileMode.UserRead | UnixFileMode.UserExecute;
        var outside = _case.Machine.Folder("outside");
        Write(outside, "kept.txt", "outside\n");
        Directory.CreateSymbolicLink(Path.Combine(tree, "module", "link"), outside);
        File.SetUnixFileMode(outside, readOnly);
        File.SetUnixFileMode(Path.Combine(tree, "module"), readOnly);

        var (code, stdout, stderr) = _case.Clean("feature");

        Assert.True(code == 0, stdout + stderr);
        Assert.False(Directory.Exists(tree));
        Assert.Equal(readOnly, File.GetUnixFileMode(outside));
        File.SetUnixFileMode(outside, readOnly | UnixFileMode.UserWrite);
        Assert.Equal("outside\n", File.ReadAllText(Path.Combine(outside, "kept.txt")));
        Restore(Assert.Single(_case.ArchiveEntries()));
        Assert.Equal("only here\n", File.ReadAllText(Path.Combine(tree, "module", "f.go")));
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a commit only the log of a missing worktree, or of a branch the run deletes, names went without a word, and staged work with the missing worktree; both come back")]
    [InlineData("folder missing")]
    [InlineData("reset away on a branch that is merged and goes")]
    [Trait("Job", "trap: DYD-3832 a commit only the log of a missing worktree, or of a branch the run deletes, names went without a word, and staged work with the missing worktree; both come back")]
    public void WorkOnlyGitsRecordsName_ComesBack(string state)
    {
        var tree = _case.AddWorktree("feature");
        CommitFile(tree, "only.txt", "only here\n");
        var commit = Git(tree, "rev-parse", "HEAD").Text.Trim();
        Git(tree, "reset", "-q", "--hard", "HEAD~1");
        if (state == "folder missing")
        {
            Git(_case.Main, "reflog", "expire", "--expire=now", "--expire-unreachable=now", "refs/heads/feature");
            Write(tree, "staged.txt", "staged only\n");
            Git(tree, "add", "staged.txt");
            Directory.Delete(tree, recursive: true);
        }

        var (code, stdout, stderr) = _case.Clean("feature");

        Assert.True(code == 0, stdout + stderr);
        Assert.Contains($"commit     {commit}", stderr);
        Git(_case.Main, "reflog", "expire", "--expire=now", "--all");
        Git(_case.Main, "gc", "-q", "--prune=now");
        Restore(Assert.Single(_case.ArchiveEntries()));
        Assert.Equal(commit, Git(_case.Main, "for-each-ref", "--format=%(objectname)", "refs/dydo-restored").Text.Trim());
        if (state == "folder missing")
            Assert.Equal("staged only\n", Git(tree, "show", ":staged.txt").Text);
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("on a volume that tells letter case apart, a name that differs from the registered worktree's only in case is refused, naming both, and nothing is archived")]
    [Trait("Job", "contract: DYD-1821 on a volume that tells letter case apart, a name that differs from the registered worktree's only in case is refused, naming both, and nothing is archived")]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void ANameThatDiffersOnlyInCase_IsRefused_NamingBoth()
    {
        var tree = _case.AddWorktree("feature", Path.Combine(_case.Root, "Tree"));
        var typed = Path.Combine(_case.Root, "tree");
        foreach (var exists in new[] { false, true })
        {
            if (exists)
                Directory.CreateDirectory(typed);
            foreach (var subcommand in new[] { "clean", "worktree" })
            {
                var (code, output) = DydoCli.RunCombined("archive", subcommand, typed);

                Assert.True(code == 2 && output.Contains(typed, StringComparison.Ordinal) && output.Contains(tree, StringComparison.Ordinal), output);
            }
        }
        Assert.True(Directory.Exists(tree));
        Assert.Empty(_case.ArchiveEntries());
    }

    private static void Restore(string entry)
    {
        var (code, output) = DydoCli.RunCombined("archive", "restore", Path.GetFileName(entry));
        Assert.True(code == 0, output);
    }
}

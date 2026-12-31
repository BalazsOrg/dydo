namespace DynaDocs.Tests.Machine.Clean;

using Dytest.TestTags;
using static CleanCase;

[Collection("Integration")]
public sealed class RestoreIdentityTests : IDisposable
{
    private readonly CleanCase _case = new();

    public void Dispose() => _case.Dispose();

    [Theory]
    [Feature("dydo.archive.clean"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Trap("a refused dydo archive restore deleted the worktree it had made by its path, with what others had put there or inside meanwhile, and then its branch")]
    [InlineData("clean", "locked")]
    [InlineData("clean", "replaced by a clone")]
    [InlineData("clean", "replaced by another worktree on its branch")]
    [InlineData("clean", "removed and added again")]
    [InlineData("clean", "given a worktree inside")]
    [InlineData("clean", "given a clone inside")]
    [InlineData("clean", "given a file")]
    [InlineData("worktree", "locked")]
    [InlineData("worktree", "replaced by another worktree on its branch")]
    [InlineData("worktree", "removed and added again")]
    [InlineData("worktree", "given a file")]
    [Trait("Job", "trap: DYD-4847, DYD-4848, DYD-4863, DYD-4866, DYD-4874 a refused dydo archive restore deleted the worktree it had made by its path, with what others had put there or inside meanwhile, and then its branch")]
    public void AWorktreeSomebodyTookUp_Stays(string archivedBy, string change)
    {
        var tree = Path.Combine(_case.Root, "topic");
        var id = Archived(archivedBy, tree);
        var state = "";

        var (code, output) = _case.RunAt("before-reconstruct", ["restore", id], () =>
        {
            _case.Change(tree, change);
            state = _case.State(tree);
            throw new IOException("No space left on device");
        });

        Assert.True(code == 2, output);
        Assert.Contains($"could not be removed again: worktree {tree}, refs/heads/topic", output);
        Assert.Equal(state, _case.State(tree));
    }

    [Theory]
    [Feature("dydo.archive.clean"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Trap("a restore that stopped in the middle deleted a file somebody else had put in its way; and the twin: files the restore itself had written, the last one cut short, do not keep the worktree")]
    [InlineData("clean", true)]
    [InlineData("clean", false)]
    [InlineData("worktree", true)]
    [InlineData("worktree", false)]
    [Trait("Job", "trap: DYD-4874 a restore that stopped in the middle deleted a file somebody else had put in its way; and the twin: files the restore itself had written, the last one cut short, do not keep the worktree")]
    public void AfterARestoreThatStopsInTheMiddle_OnlyItsOwnFilesGo(string archivedBy, bool somebodyElses)
    {
        var tree = Path.Combine(_case.Root, "topic");
        var id = Archived(archivedBy, tree);

        var (code, output) = _case.RunAt("before-reconstruct", ["restore", id], () =>
        {
            Write(tree, "draft.txt", "work in");
            if (somebodyElses)
                Write(tree, "notes/important.txt", "only here\n");
            throw new IOException("No space left on device");
        });

        Assert.True(code == 2, output);
        Assert.Equal(somebodyElses, File.Exists(Path.Combine(tree, "notes", "important.txt")));
        Assert.Equal(somebodyElses, Directory.Exists(tree));
        Assert.Contains(somebodyElses ? $"could not be removed again: worktree {tree}, refs/heads/topic" : "everything it had created was removed again", output);
        Assert.Equal(somebodyElses, _case.HasBranch("topic"));
    }

    [Theory]
    [Feature("dydo.archive.clean"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Trap("a refused dydo archive restore deleted the branch it had made although another worktree had it checked out by then, which left that one with a zero HEAD")]
    [InlineData("clean")]
    [InlineData("worktree")]
    [Trait("Job", "trap: DYD-4867 a refused dydo archive restore deleted the branch it had made although another worktree had it checked out by then, which left that one with a zero HEAD")]
    public void ABranchSomebodyCheckedOut_Stays(string archivedBy)
    {
        var tree = Path.Combine(_case.Root, "topic");
        var other = Path.Combine(_case.Root, "other");
        var id = Archived(archivedBy, tree);

        var (code, output) = _case.RunAt("before-reconstruct", ["restore", id], () =>
        {
            Git(_case.Main, "worktree", "add", "-q", "--force", other, "topic");
            throw new IOException("No space left on device");
        });

        Assert.True(code == 2, output);
        Assert.Contains("could not be removed again: refs/heads/topic", output);
        Assert.False(Directory.Exists(tree));
        Assert.Equal(_case.Tip("refs/heads/topic"), Git(other, "rev-parse", "HEAD").Text.Trim());
    }

    [SkippableFact]
    [Feature("dydo.archive.clean"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Trap("a refused dydo archive restore deleted a worktree that took the place of its own while it compared the files in it; which one it is gets asked again after that")]
    [Trait("Job", "trap: DYD-4863 a refused dydo archive restore deleted a worktree that took the place of its own while it compared the files in it; which one it is gets asked again after that")]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void AWorktreeSwappedWhileTheUndoingCompares_Stays()
    {
        Skip.If(OperatingSystem.IsWindows(), "The git that stands in is a Unix shell script.");
        var tree = Path.Combine(_case.Root, "topic");
        var id = Archived("clean", tree);

        var (code, output) = _case.RunAt("before-reconstruct", ["restore", id], () =>
        {
            _case.WhenGitRuns("*' ls-files --modified -z '*", $"cd '{_case.Main}'; \"$real\" worktree move '{tree}' '{tree}-moved'; \"$real\" worktree add -q -b other '{tree}'; echo mine > '{tree}/important.txt'; cd '{tree}'");
            throw new IOException("No space left on device");
        });

        Assert.True(code == 2, output);
        Assert.Contains($"could not be removed again: worktree {tree}, refs/heads/topic", output);
        Assert.Equal("mine\n", File.ReadAllText(Path.Combine(tree, "important.txt")));
        Assert.Equal("refs/heads/other", Git(tree, "symbolic-ref", "HEAD").Text.Trim());
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a refused dydo archive restore did not know a tracked file it had written as a symlink for its own, and left its worktree and branch in the way of the next try")]
    [Trait("Job", "trap: DYD-4887 a refused dydo archive restore did not know a tracked file it had written as a symlink for its own, and left its worktree and branch in the way of the next try")]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void ARestoredSymlink_DoesNotKeepTheWorktree()
    {
        Git(_case.Main, "remote", "remove", "origin");
        var tree = _case.AddWorktree("topic", Path.Combine(_case.Root, "topic"));
        Git(tree, "switch", "-q", "--detach");
        Git(tree, "commit", "-q", "--allow-empty", "-m", "only the log names this");
        Git(tree, "switch", "-q", "topic");
        File.Delete(Path.Combine(tree, "readme.md"));
        File.CreateSymbolicLink(Path.Combine(tree, "readme.md"), "logo.bin");
        Assert.Equal(0, _case.Clean("topic").Code);
        Git(_case.Main, "branch", "-q", "-D", "topic");
        var id = Path.GetFileName(Assert.Single(_case.ArchiveEntries()));
        Git(_case.Main, "update-ref", $"refs/dydo-restored/{id}", "HEAD");

        var (code, output) = DydoCli.RunCombined("archive", "restore", id);

        Assert.True(code == 2, output);
        Assert.Contains("everything it had created was removed again", output);
        Assert.False(Directory.Exists(tree));
        Assert.False(_case.HasBranch("topic"));
    }

    private string Archived(string by, string tree)
    {
        Git(_case.Main, "remote", "remove", "origin");
        _case.AddWorktree("topic", tree);
        CommitFile(tree, "topic.txt", "unmerged\n");
        Write(tree, "draft.txt", "work in progress\n");
        var (code, output) = DydoCli.RunCombined("archive", by, tree);
        Assert.True(code == 0, output);
        if (by == "clean")
        {
            Git(_case.Main, "branch", "-q", "-D", "topic");
            return Path.GetFileName(Assert.Single(_case.ArchiveEntries()));
        }
        return Assert.Single(Directory.GetDirectories(Path.GetDirectoryName(_case.ArchiveRoot)!).Select(path => Path.GetFileName(path)!), name => !name.StartsWith('.'));
    }
}

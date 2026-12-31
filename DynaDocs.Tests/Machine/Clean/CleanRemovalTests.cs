namespace DynaDocs.Tests.Machine.Clean;

using Dytest.TestTags;
using static CleanCase;

[Collection("Integration")]
public sealed class CleanRemovalTests : IDisposable
{
    private readonly CleanCase _case = new();

    public void Dispose() => _case.Dispose();

    [SkippableFact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("archive clean deleted the folder itself after git worktree remove refused; a refusal keeps the folder, links in it included, the registration and the branch")]
    [Trait("Job", "trap: DYD-4848 archive clean deleted the folder itself after git worktree remove refused; a refusal keeps the folder, links in it included, the registration and the branch")]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void WhenGitRefusesTheRemoval_NothingGoes()
    {
        Skip.If(OperatingSystem.IsWindows(), "The git that stands in is a Unix shell script.");
        var tree = _case.AddWorktree("topic");
        Write(tree, "draft.txt", "work in progress\n");
        File.CreateSymbolicLink(Path.Combine(tree, "link"), "/nowhere");
        _case.WhenGitRuns("*' worktree remove '*", $"\"$real\" worktree lock --reason editing '{tree}'");

        var (code, stdout, _) = _case.Clean("topic");

        Assert.True(code == 2, stdout);
        var line = LineFor(stdout, tree);
        Assert.StartsWith($"failed {tree}: git did not remove it: ", line);
        Assert.Contains("editing", line);
        Assert.EndsWith("branch topic kept (worktree not removed, or only in part)", line);
        Assert.Equal("work in progress\n", File.ReadAllText(Path.Combine(tree, "draft.txt")));
        Assert.Equal("/nowhere", new FileInfo(Path.Combine(tree, "link")).LinkTarget);
        Assert.Equal("refs/heads/topic", Git(tree, "symbolic-ref", "HEAD").Text.Trim());
        Assert.True(_case.HasBranch("topic"));
    }

    [SkippableTheory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("once git had dropped the registration, archive clean deleted whatever folder was at the path, a new one too")]
    [InlineData("git removed the worktree", 0)]
    [InlineData("somebody else removed the worktree", 2)]
    [InlineData("git could not finish", 2)]
    [Trait("Job", "trap: DYD-4847, DYD-4862 once git had dropped the registration, archive clean deleted whatever folder was at the path, a new one too")]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void AFolderMadeAtThePathMeanwhile_IsKept(string after, int expected)
    {
        Skip.If(OperatingSystem.IsWindows() || Environment.UserName == "root", "The git that stands in is a Unix shell script, and a read-only folder does not stop root.");
        var trees = _case.Machine.Folder("trees");
        var tree = _case.AddWorktree("topic", Path.Combine(trees, "topic"));
        var anew = $"mkdir '{tree}'; echo mine > '{tree}/new.txt'";
        _case.WhenGitRuns("*' worktree remove '*", after switch
        {
            "git removed the worktree" => $"\"$real\" \"$@\"; {anew}; exit 0",
            "somebody else removed the worktree" => $"\"$real\" \"$@\"; {anew}",
            _ => $"chmod 555 '{trees}'; \"$real\" \"$@\"; code=$?; chmod 755 '{trees}'; mv '{tree}' '{trees}/rest'; {anew}; exit $code",
        });

        var (code, stdout, stderr) = _case.Clean("topic");

        Assert.True(code == expected, $"exit {code}, expected {expected}\n{stdout}{stderr}");
        Assert.Equal("mine\n", File.ReadAllText(Path.Combine(tree, "new.txt")));
        Assert.Equal(expected != 0, _case.HasBranch("topic"));
    }

    [SkippableFact]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-archive-clean.md dydo archive clean, a removal that git began and could not finish is failed, says so, and keeps the branch")]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean, a removal that git began and could not finish is failed, says so, and keeps the branch")]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void ARemovalThatCannotBeFinished_IsFailed_AndKeepsTheBranch()
    {
        Skip.If(OperatingSystem.IsWindows() || Environment.UserName == "root", "Neither Windows nor root is stopped by a read-only folder.");
        var trees = _case.Machine.Folder("trees");
        var tree = _case.AddWorktree("topic", Path.Combine(trees, "topic"));
        Write(tree, "draft.txt", "work in progress\n");
        File.SetUnixFileMode(trees, UnixFileMode.UserRead | UnixFileMode.UserExecute);

        var (code, stdout, _) = _case.Clean("topic");
        File.SetUnixFileMode(trees, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        Assert.True(code == 2, stdout);
        Assert.StartsWith($"failed {tree}: it could not be removed completely: ", LineFor(stdout, tree));
        Assert.EndsWith($"; all its work is archived in {Assert.Single(_case.ArchiveEntries())}; branch topic kept (worktree not removed, or only in part)", LineFor(stdout, tree));
        Assert.True(_case.HasBranch("topic"));
    }

    [SkippableTheory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("archive clean deleted a branch git had just refused to delete because another worktree had it checked out, which left that one with a zero HEAD, and one that no longer pointed at the commit judged on origin")]
    [InlineData("checked out in another worktree", "another worktree has it checked out")]
    [InlineData("moved to a commit origin lacks", "it moved after it was judged")]
    [Trait("Job", "trap: DYD-4867, DYD-4868 archive clean deleted a branch git had just refused to delete because another worktree had it checked out, which left that one with a zero HEAD, and one that no longer pointed at the commit judged on origin")]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void ABranchThatIsTakenUpMeanwhile_IsKept(string change, string reason)
    {
        Skip.If(OperatingSystem.IsWindows(), "The git that stands in is a Unix shell script.");
        var tree = _case.AddWorktree("topic");
        var other = Path.Combine(_case.Root, "other");
        var elsewhere = change.StartsWith("checked", StringComparison.Ordinal);
        if (!elsewhere)
            CommitFile(_case.Main, "local.txt", "not pushed\n");
        _case.WhenGitRuns("*' branch -d topic '*|*' update-ref '*' refs/heads/topic '*", elsewhere ? $"\"$real\" worktree add -q '{other}' topic" : "\"$real\" branch -f topic master");

        var (code, stdout, stderr) = _case.Clean("topic");

        Assert.True(code == 0, stdout + stderr);
        Assert.False(Directory.Exists(tree));
        Assert.Contains($"branch topic kept ({reason}", LineFor(stdout, tree));
        Assert.Equal(_case.Tip("master"), _case.Tip("refs/heads/topic"));
        if (elsewhere)
            Assert.Equal(_case.Tip("master"), Git(other, "rev-parse", "HEAD").Text.Trim());
    }
}

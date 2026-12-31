namespace DynaDocs.Tests.Machine.Clean;

using Dytest.TestTags;
using static CleanCase;

[Collection("Integration")]
public sealed class CleanReplacedHistoryTests : IDisposable
{
    private readonly CleanCase _case = new();

    public void Dispose() => _case.Dispose();

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a replacement that makes origin's default seem to contain a commit never pushed let dydo archive clean drop the last thing that named it, without a word")]
    [InlineData("replace", "a branch")]
    [InlineData("graft", "a branch")]
    [InlineData("replace", "a detached worktree")]
    [InlineData("graft", "a detached worktree")]
    [Trait("Job", "trap: DYD-4718, a replacement that makes origin's default seem to contain a commit never pushed let dydo archive clean drop the last thing that named it, without a word")]
    public void ACommitThatOnlySeemsMerged_IsNotLost(string means, string holder)
    {
        var tree = _case.AddWorktree("feature");
        CommitFile(tree, "one.txt", "never pushed\n");
        var commit = _case.Tip("feature");
        if (holder == "a detached worktree")
        {
            Git(tree, "switch", "-q", "--detach");
            Git(_case.Main, "branch", "-q", "-D", "feature");
        }
        SetParent(_case.Main, means, _case.Tip("origin/master"), commit);
        Git(_case.Main, "merge-base", "--is-ancestor", commit, "origin/master");

        var (code, stdout, stderr) = _case.Clean(tree);
        Drop(_case.Main, means);

        Assert.True(code == 0 && !Directory.Exists(tree), stdout + stderr);
        Assert.True(Git(_case.Main, "for-each-ref", "--contains", commit).Text.Length > 0, $"nothing names {commit} any more:\n{stdout}");
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("twin, a branch that origin did merge goes, also where a replacement hides that")]
    [InlineData("replace")]
    [InlineData("graft")]
    [Trait("Job", "trap: DYD-4718 twin, a branch that origin did merge goes, also where a replacement hides that")]
    public void ABranchThatOnlySeemsUnmerged_Goes(string means)
    {
        var first = _case.Tip("master");
        var tree = _case.AddWorktree("feature");
        CommitFile(tree, "one.txt", "first\n");
        CommitFile(tree, "two.txt", "second\n");
        Git(tree, "push", "-q", "origin", "feature:master");
        CommitFile(tree, "three.txt", "third\n");
        Git(tree, "push", "-q", "origin", "feature:master");
        Git(tree, "reset", "-q", "--hard", "HEAD~1");
        SetParent(_case.Main, means, _case.Tip("origin/master"), first);

        var (code, stdout, stderr) = _case.Clean(tree);

        Assert.True(code == 0, stdout + stderr);
        Assert.Contains("; branch feature deleted (merged into origin/master)", LineFor(stdout, tree));
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("info/grafts of a clone inside the worktree made a commit never pushed look pushed, and dydo archive clean took the clone with it")]
    [InlineData("replace")]
    [InlineData("graft")]
    [Trait("Job", "trap: DYD-4722, info/grafts of a clone inside the worktree made a commit never pushed look pushed, and dydo archive clean took the clone with it")]
    public void ACommitThatACloneInsideNeverPushed_KeepsTheWorktree(string means)
    {
        var tree = _case.AddWorktree("feature");
        var clone = Path.Combine(tree, "dependency");
        Git(_case.Root, "clone", "-q", _case.Origin, clone);
        var pushed = Git(clone, "rev-parse", "HEAD").Text.Trim();
        Git(clone, "config", "user.name", "Test");
        Git(clone, "config", "user.email", "test@example.com");
        CommitFile(clone, "mine.txt", "never pushed\n");
        SetParent(clone, means, pushed, Git(clone, "rev-parse", "HEAD").Text.Trim());
        Git(clone, "merge-base", "--is-ancestor", "HEAD", "origin/master");

        var (code, stdout, _) = _case.Clean(tree);

        Assert.True(code == 2, stdout);
        Assert.StartsWith($"skipped {tree}: it contains another Git repository, dependency/, which has commits on no remote ref", LineFor(stdout, tree));
        Assert.True(File.Exists(Path.Combine(clone, "mine.txt")));
    }

    internal static void SetParent(string checkout, string means, string commit, string parent)
    {
        if (means == "replace")
            Git(checkout, "replace", "--graft", commit, parent);
        else
            Write(checkout, ".git/info/grafts", $"{commit} {parent}\n");
    }

    private static void Drop(string checkout, string means)
    {
        if (means == "replace")
            Git(checkout, "replace", "-d", Git(checkout, "replace", "-l").Text.Trim());
        else
            File.Delete(Path.Combine(checkout, ".git", "info", "grafts"));
    }
}

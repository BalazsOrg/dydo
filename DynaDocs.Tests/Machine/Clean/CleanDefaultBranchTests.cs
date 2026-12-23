namespace DynaDocs.Tests.Machine.Clean;

using static CleanCase;

/// <summary>
/// The default branch stays, whatever tells which one it is (dydo-commands-worktrees.md, dydo archive; DYD-3951 blocker 1).
/// It is merged into itself on origin, so the merged check alone would let it go. The main checkout stands on another
/// branch in every row.
/// </summary>
[Collection("Integration")]
public sealed class CleanDefaultBranchTests : IDisposable
{
    private readonly CleanCase _case = new();

    public void Dispose() => _case.Dispose();

    [Theory]
    [InlineData("named master")]
    [InlineData("origin/HEAD unset")]
    [InlineData("origin/HEAD stale")]
    [InlineData("origin/HEAD dangling")]
    [InlineData("another remote's HEAD names another branch")]
    [InlineData("the repository's own setting names another branch")]
    [Trait("Job", "trap: DYD-3951 blocker 1, dydo archive clean deleted the local default branch unless a local origin/HEAD or the name main or master gave it away; origin's own answer counts too")]
    public void AWorktreeOnTheDefaultBranch_GoesAndKeepsItsBranch(string state)
    {
        var name = state == "named master" ? "master" : "trunk";
        if (name == "trunk")
        {
            Git(_case.Main, "branch", "trunk");
            Git(_case.Main, "push", "-q", "origin", "trunk");
            Git(_case.Origin, "symbolic-ref", "HEAD", "refs/heads/trunk");
            Git(_case.Main, "config", "remote.origin.followRemoteHEAD", "never");
        }
        switch (state)
        {
            case "origin/HEAD unset":
                Git(_case.Main, "remote", "set-head", "origin", "--delete");
                break;
            case "origin/HEAD dangling":
                Git(_case.Main, "symbolic-ref", "refs/remotes/origin/HEAD", "refs/remotes/origin/gone");
                break;
            case "another remote's HEAD names another branch":
                Git(_case.Main, "remote", "set-head", "origin", "--delete");
                Git(_case.Main, "remote", "add", "upstream", _case.Origin);
                Git(_case.Main, "fetch", "-q", "upstream");
                Git(_case.Main, "symbolic-ref", "refs/remotes/upstream/HEAD", "refs/remotes/upstream/master");
                break;
            case "the repository's own setting names another branch":
                Git(_case.Main, "remote", "set-head", "origin", "--delete");
                Git(_case.Main, "branch", "develop");
                Git(_case.Main, "config", "init.defaultBranch", "develop");
                break;
        }
        Git(_case.Main, "switch", "-q", "-c", "work");
        var tree = Path.Combine(_case.Root, "on-default");
        Git(_case.Main, "worktree", "add", "-q", tree, name);

        var dry = _case.Clean("--dry-run", tree);
        var (code, stdout, _) = _case.Clean(tree);

        Assert.True(code == 0 && dry.Code == 0, dry.Stdout + stdout);
        Assert.False(Directory.Exists(tree));
        Assert.Contains($"branch {name} would be kept (it is or may be the default branch)", dry.Stdout);
        Assert.Contains($"branch {name} kept (it is or may be the default branch)", stdout);
        Assert.True(_case.HasBranch(name));
    }

    [Fact]
    [Trait("Job", "trap: DYD-3951, the fallback that deletes a merged branch by its ref would take one another worktree has checked out, which git branch -d refuses")]
    public void ABranchAnotherWorktreeHasCheckedOut_IsKept()
    {
        var tree = _case.AddWorktree("feature");
        Git(_case.Main, "worktree", "add", "-q", "--force", Path.Combine(_case.Root, "second"), "feature");

        var (code, stdout, _) = _case.Clean(tree);

        Assert.True(code == 0, stdout);
        Assert.Contains("branch feature kept (another worktree has it checked out)", LineFor(stdout, tree));
        Assert.True(_case.HasBranch("feature"));
    }

    // A bare repository's HEAD is its default. Nothing else here says so, and a main branch stands beside it.
    [Theory]
    [InlineData("branch")]
    [InlineData("worktree")]
    [InlineData("clean")]
    [Trait("Job", "trap: DYD-3951 blocker 1, the branch a bare repository's HEAD names was archived and deleted, which left the HEAD naming nothing")]
    public void ABareRepositorysHead_IsNotDeleted(string subcommand)
    {
        var bare = Path.Combine(_case.Root, "bare.git");
        Git(_case.Root, "clone", "-q", "--bare", _case.Origin, bare);
        Git(bare, "branch", "develop", "master");
        Git(bare, "branch", "main", "master");
        Git(bare, "symbolic-ref", "HEAD", "refs/heads/develop");
        var tree = Path.Combine(_case.Root, "on-develop");
        if (subcommand == "clean")
        {
            // Merged into origin's default, so only the rule keeps it.
            Git(bare, "config", "remote.origin.fetch", "+refs/heads/*:refs/remotes/origin/*");
        }
        else
        {
            Git(bare, "remote", "remove", "origin");
        }
        if (subcommand != "branch")
            Git(bare, "worktree", "add", "-q", tree, "develop");
        Environment.CurrentDirectory = bare;

        var (code, output) = DydoCli.RunCombined("archive", subcommand, subcommand == "branch" ? "develop" : tree);

        Assert.True(code == (subcommand == "clean" ? 0 : 2), output);
        Assert.Contains("may be the default", output);
        Assert.True(GitRunnerOk(bare, "rev-parse", "--verify", "HEAD"), "the bare repository's HEAD names nothing");
    }

    private static bool GitRunnerOk(string directory, params string[] args) => DynaDocs.Services.GitRunner.Run(directory, args).Ok;
}

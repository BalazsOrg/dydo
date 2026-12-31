namespace DynaDocs.Tests.Machine.Clean;

using Dytest.TestTags;
using static CleanCase;

[Collection("Integration")]
public sealed class CleanDefaultBranchTests : IDisposable
{
    private readonly CleanCase _case = new();

    public void Dispose() => _case.Dispose();

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("dydo archive clean deleted the local default branch unless a local origin/HEAD or the name main or master gave it away; origin's own answer counts too")]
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

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("dydo archive clean deleted the default branch of another remote than origin, which archive worktree refuses")]
    [InlineData("its HEAD here is unset", "it is the default branch of upstream")]
    [InlineData("its HEAD here is out of date", "it is the default branch of upstream")]
    [InlineData("it was never fetched", "it is the default branch of upstream")]
    [InlineData("it does not answer", "it may be the default branch of upstream, which did not answer")]
    [InlineData("it does not answer, and a fetch takes only its master", "it may be the default branch of upstream, which did not answer")]
    [InlineData("it does not answer, and a fetch leaves trunk out", "it may be the default branch of upstream, which did not answer")]
    [InlineData("it does not answer, and only its master was fetched", "it may be the default branch of upstream, which did not answer")]
    [InlineData("it lost its address", "it may be the default branch of upstream, which did not answer")]
    [InlineData("it does not answer and never had the branch", null)]
    [Trait("Job", "trap: DYD-4013 and DYD-4044, dydo archive clean deleted the default branch of another remote than origin, which archive worktree refuses")]
    public void AnotherRemotesDefault_IsKept(string state, string? reason)
    {
        var upstream = Path.Combine(_case.Root, "up\u202estream.git");
        Git(_case.Root, "clone", "-q", "--bare", _case.Origin, upstream);
        Git(_case.Main, "remote", "add", "upstream", upstream);
        Git(_case.Main, "config", "remote.upstream.followRemoteHEAD", "never");
        var tree = _case.AddWorktree("trunk");
        if (!state.EndsWith("never had the branch", StringComparison.Ordinal))
            Git(tree, "push", "-q", upstream, "trunk");
        if (state.EndsWith("only its master", StringComparison.Ordinal))
            Git(_case.Main, "config", "remote.upstream.fetch", "+refs/heads/master:refs/remotes/upstream/master");
        if (state.EndsWith("leaves trunk out", StringComparison.Ordinal))
            Git(_case.Main, "config", "--add", "remote.upstream.fetch", "^refs/heads/trunk");
        if (state.EndsWith("master was fetched", StringComparison.Ordinal))
            Git(_case.Main, "fetch", "-q", "upstream", "master");
        else if (!state.EndsWith("never fetched", StringComparison.Ordinal))
            Git(_case.Main, "fetch", "-q", "upstream");
        if (state.EndsWith("out of date", StringComparison.Ordinal) || state.EndsWith("leaves trunk out", StringComparison.Ordinal) || state.EndsWith("never had the branch", StringComparison.Ordinal))
            Git(_case.Main, "symbolic-ref", "refs/remotes/upstream/HEAD", "refs/remotes/upstream/master");
        Git(upstream, "symbolic-ref", "HEAD", "refs/heads/trunk");
        if (state.EndsWith("lost its address", StringComparison.Ordinal))
            Git(_case.Main, "config", "--unset", "remote.upstream.url");
        if (state.StartsWith("it does not answer", StringComparison.Ordinal))
            Directory.Move(upstream, upstream + ".away");

        var dry = _case.Clean("--dry-run", tree);
        var real = _case.Clean(tree);

        Assert.True(real.Code == 0 && dry.Code == 0, dry.Stdout + real.Stdout);
        Assert.Contains(reason == null ? "branch trunk would be deleted (" : $"branch trunk would be kept ({reason}", dry.Stdout);
        Assert.Contains(reason == null ? "branch trunk deleted (" : $"branch trunk kept ({reason}", real.Stdout);
        Assert.Equal(reason != null, _case.HasBranch("trunk"));
        Assert.DoesNotContain('\u202e', dry.Stdout + real.Stdout);
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("dydo archive clean deleted origin's default when origin answered the fetch only, because an old origin/HEAD stood in for its answer")]
    [Trait("Job", "trap: DYD-4044, dydo archive clean deleted origin's default when origin answered the fetch only, because an old origin/HEAD stood in for its answer")]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void OriginAnsweringOnlyTheFetch_KeepsItsDefault()
    {
        var tree = _case.AddWorktree("trunk");
        Git(tree, "push", "-q", "origin", "trunk");
        Git(_case.Origin, "symbolic-ref", "HEAD", "refs/heads/trunk");
        Git(_case.Main, "config", "remote.origin.followRemoteHEAD", "never");
        var once = Path.Combine(_case.Root, "once.sh");
        File.WriteAllText(once, $"#!/bin/sh\nmkdir '{once}.asked' 2>/dev/null && exit 1\nmkdir '{once}.fetched' 2>/dev/null || exit 1\nexec git-upload-pack \"$@\"\n");
        File.SetUnixFileMode(once, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        Git(_case.Main, "config", "remote.origin.uploadpack", once);

        var (code, stdout, _) = _case.Clean(tree);

        Assert.True(code == 0, stdout);
        Assert.Contains("branch trunk kept (it may be the default branch of origin, which did not answer", stdout);
        Assert.True(_case.HasBranch("trunk"));
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a setting such as remote.a-fork.prune in the user's config lists a remote everywhere; asked in vain, it kept every branch, and every worktree with a submodule")]
    [Trait("Job", "trap: DYD-4043 and DYD-4104, a setting such as remote.a-fork.prune in the user's config lists a remote everywhere; asked in vain, it kept every branch, and every worktree with a submodule")]
    public void ARemoteWithoutAnAddress_IsNotAsked()
    {
        foreach (var config in new[] { _case.Machine.GlobalConfig, Path.Combine(_case.Machine.Home, ".gitconfig") })
            File.AppendAllText(config, "[remote \"a-fork\"]\n\tprune = true\n");
        Assert.StartsWith("a-fork", Git(_case.Main, "remote").Text);
        var plain = _case.AddWorktree("plain");
        var holder = _case.AddWorktree("holder");
        var submodule = _case.AddSubmodule(holder);
        Git(submodule, "switch", "-q", "-c", "topic");
        CommitFile(submodule, "topic.txt", "pushed\n");
        Git(submodule, "push", "-q", "origin", "topic");
        Git(_case.Main, "update-ref", "refs/remotes/a-fork/plain", "plain");
        Git(submodule, "update-ref", "refs/remotes/a-fork/topic", "topic");

        var (code, stdout, _) = _case.Clean(plain, holder);

        Assert.True(code == 0, stdout);
        Assert.False(_case.HasBranch("plain"));
        Assert.False(Directory.Exists(holder));
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a dry run kept a branch named main and the real run deleted it, because its fetch had set origin/HEAD")]
    [Trait("Job", "trap: DYD-4013, a dry run kept a branch named main and the real run deleted it, because its fetch had set origin/HEAD")]
    public void ADryRunAndARealOne_KeepTheSameBranch()
    {
        var tree = _case.AddWorktree("main");
        Git(_case.Main, "remote", "set-head", "origin", "--delete");

        var dry = _case.Clean("--dry-run", tree);
        var real = _case.Clean(tree);

        Assert.Contains("branch main would be kept (it is or may be the default branch)", dry.Stdout);
        Assert.Contains("branch main kept (it is or may be the default branch)", real.Stdout);
        Assert.True(_case.HasBranch("main"));
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("the fallback that deletes a merged branch by its ref would take one another worktree has checked out, which git branch -d refuses")]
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

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("the branch a bare repository's HEAD names was archived and deleted, which left the HEAD naming nothing")]
    [InlineData("branch")]
    [InlineData("worktree")]
    [InlineData("clean")]
    [Trait("Job", "trap: DYD-3951 blocker 1, the branch a bare repository's HEAD names was archived and deleted, which left the HEAD naming nothing")]
    public void ABareRepositorysHead_IsNotDeleted(string subcommand)
    {
        var bare = Path.Combine(_case.Root, "o'brien.git");
        Git(_case.Root, "clone", "-q", "--bare", _case.Origin, bare);
        Git(bare, "branch", "develop", "master");
        Git(bare, "branch", "main", "master");
        Git(bare, "symbolic-ref", "HEAD", "refs/heads/develop");
        var tree = Path.Combine(_case.Root, "on-develop");
        if (subcommand == "clean")
        {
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
        Assert.Equal(subcommand != "clean", output.Contains($"git --git-dir='{bare.Replace("'", "'\\''", StringComparison.Ordinal)}' symbolic-ref HEAD refs/heads/<name>", StringComparison.Ordinal));
        Assert.True(GitRunnerOk(bare, "rev-parse", "--verify", "HEAD"), "the bare repository's HEAD names nothing");
    }

    private static bool GitRunnerOk(string directory, params string[] args) => DynaDocs.Services.GitRunner.Run(directory, args).Ok;
}

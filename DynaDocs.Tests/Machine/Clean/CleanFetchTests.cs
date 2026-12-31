namespace DynaDocs.Tests.Machine.Clean;

using Dytest.TestTags;
using static CleanCase;

[Collection("Integration")]
public sealed class CleanFetchTests : IDisposable
{
    private readonly CleanCase _case = new();

    public void Dispose() => _case.Dispose();

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("dydo archive clean fetched with --prune by the user's own setting, so in a mirror it deleted every branch never pushed, and elsewhere tags and notes")]
    [InlineData("a mirror", "refs/heads/mine")]
    [InlineData("a mirror whose branch went another way than origin's", "refs/heads/topic")]
    [InlineData("a bare clone that fetches branches onto its own", "refs/heads/mine")]
    [InlineData("fetch.pruneTags", "refs/tags/mine")]
    [InlineData("a fetch setting for notes", "refs/notes/mine")]
    [Trait("Job", "trap: DYD-4060, dydo archive clean fetched with --prune by the user's own setting, so in a mirror it deleted every branch never pushed, and elsewhere tags and notes")]
    public void WhatWasNeverPushed_OutlivesTheFetch(string setting, string reference)
    {
        Git(_case.Main, "push", "-q", "origin", "master:refs/heads/topic");
        var repository = Path.Combine(_case.Root, "own.git");
        Git(_case.Root, ["clone", "-q", .. setting.StartsWith("a mirror", StringComparison.Ordinal) ? new[] { "--mirror" } : ["--bare"], _case.Origin, repository]);
        if (!setting.StartsWith("a mirror", StringComparison.Ordinal))
            Git(repository, "config", "remote.origin.fetch", setting.StartsWith("a bare", StringComparison.Ordinal) ? "+refs/heads/*:refs/heads/*" : "+refs/heads/*:refs/remotes/origin/*");
        if (setting == "fetch.pruneTags")
            Git(repository, "config", "fetch.pruneTags", "true");
        if (setting == "a fetch setting for notes")
            Git(repository, "config", "--add", "remote.origin.fetch", "+refs/notes/*:refs/notes/*");
        var commit = Git(_case.Main, "commit-tree", "-p", "master", "-m", "mine", "master^{tree}").Text.Trim();
        Git(repository, "fetch", "-q", "--no-write-fetch-head", _case.Main, commit);
        Git(repository, "update-ref", reference, commit);
        var tree = Path.Combine(_case.Root, "done");
        Git(repository, "worktree", "add", "-q", "--detach", tree, "master");
        Environment.CurrentDirectory = repository;

        var (code, stdout, _) = _case.Clean(tree);

        Assert.True(code == 0, stdout);
        Assert.False(Directory.Exists(tree));
        Assert.Equal(commit, DynaDocs.Services.GitRunner.Run(repository, "rev-parse", "--verify", "--quiet", reference).Text.Trim());
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("the same loss one step further in: the fetch reached into the main checkout's submodules")]
    [Trait("Job", "trap: DYD-4092, the same loss one step further in: the fetch reached into the main checkout's submodules")]
    public void ASubmoduleOfTheMainCheckout_IsLeftAlone()
    {
        File.AppendAllText(_case.Machine.GlobalConfig, "[protocol \"file\"]\n\tallow = always\n[fetch]\n\trecurseSubmodules = true\n");
        var submodule = _case.AddSubmodule(_case.Main);
        Git(submodule, "tag", "mine", Git(submodule, "commit-tree", "-m", "mine", "HEAD^{tree}").Text.Trim());
        Git(submodule, "config", "remote.origin.fetch", "+refs/tags/*:refs/tags/*");

        var (code, stdout, _) = _case.Clean(_case.AddWorktree("feature"));

        Assert.True(code == 0, stdout);
        Assert.True(DynaDocs.Services.GitRunner.Run(submodule, "rev-parse", "--verify", "--quiet", "refs/tags/mine").Ok, "the submodule's tag is gone");
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-archive-clean.md Branches, a repository that keeps no copy of origin's branches keeps its own, in a dry run too")]
    [Trait("Job", "contract: dydo-commands-archive-clean.md Branches, a repository that keeps no copy of origin's branches keeps its own, in a dry run too")]
    public void AMirrorsBranch_IsKept_WithTheReason()
    {
        var mirror = Path.Combine(_case.Root, "own.git");
        Git(_case.Root, "clone", "-q", "--mirror", _case.Origin, mirror);
        var tree = Path.Combine(_case.Root, "done");
        Git(mirror, "worktree", "add", "-q", "-b", "feature", tree, "master");
        Environment.CurrentDirectory = mirror;

        var dry = _case.Clean("--dry-run", tree);
        var real = _case.Clean(tree);

        Assert.True(dry.Code == 0 && real.Code == 0, dry.Stdout + real.Stdout);
        const string reason = "(origin's fetch setting keeps no copy of its branches in refs/remotes/origin/; delete the branch yourself once origin has its commits)";
        Assert.Contains("branch feature would be kept " + reason, dry.Stdout);
        Assert.Contains("branch feature kept " + reason, real.Stdout);
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("dydo archive clean judged a branch merged by a copy of origin's default that its fetch setting no longer takes, and took that copy for a holder of commits; twin: a setting that takes the default still tells, also beside a ^ line that Git matches with no full name and so ignores")]
    [InlineData("+refs/heads/topic:refs/remotes/origin/topic", null, false)]
    [InlineData("+refs/heads/*:refs/remotes/origin/*", "^refs/heads/master", false)]
    [InlineData("+refs/heads/master:refs/remotes/origin/copy", null, false)]
    [InlineData("++refs/heads/*:refs/remotes/origin/*", null, false)]
    [InlineData("+refs/heads/master:refs/remotes/origin/master", null, true)]
    [InlineData("+refs/heads/*:refs/remotes/origin/*", "^master", true)]
    [InlineData("+refs/heads/mas*:refs/remotes/origin/mas*", null, true)]
    [Trait("Job", "trap: DYD-4092 and DYD-4658, dydo archive clean judged a branch merged by a copy of origin's default that its fetch setting no longer takes, and took that copy for a holder of commits; twin: a setting that takes the default still tells, also beside a ^ line that Git matches with no full name and so ignores (DYD-4713)")]
    public void ADefaultThatIsNoLongerFetched_ProvesNothing(string setting, string? except, bool taken)
    {
        var tree = _case.AddWorktree("feature");
        CommitFile(tree, "one.txt", "first\n");
        var detached = Path.Combine(_case.Root, "detached");
        Git(_case.Main, "worktree", "add", "-q", "--detach", detached, "feature");
        Git(tree, "push", "-q", "origin", "feature:master", "master:topic");
        var dropped = _case.Tip("feature");
        Git(_case.Main, "config", "remote.origin.fetch", setting);
        if (except != null)
            Git(_case.Main, "config", "--add", "remote.origin.fetch", except);
        if (!taken)
            Git(_case.Origin, "update-ref", "refs/heads/master", "refs/heads/topic");

        var dry = _case.Clean("--dry-run", tree);
        var (code, stdout, _) = _case.Clean(tree);

        Assert.True(code == 0, stdout);
        Assert.Equal(!taken, _case.HasBranch("feature"));
        Assert.Contains($"branch feature {(taken ? "would be deleted (merged into origin/master" : "would be kept (origin's fetch setting does not take its default branch, so origin/master here may be out of date")}", dry.Stdout);
        if (taken)
            return;
        Git(_case.Main, "branch", "-D", "feature");
        var last = _case.Clean(detached);
        Assert.True(last.Code == 0 && _case.ArchiveEntries().Count == 1, last.Stdout);
        Assert.NotEmpty(Git(_case.Main, "for-each-ref", "--contains", dropped, "refs/dydo-archive/").Text);
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a remote.origin setting in the user's own config made a repository without origin say that git cannot read origin's settings")]
    [InlineData("prune = true")]
    [InlineData("tagOpt = --no-tags")]
    [InlineData("fetch = +refs/heads/*:refs/remotes/origin/*")]
    [Trait("Job", "trap: DYD-4724, a remote.origin setting in the user's own config made a repository without origin say that git cannot read origin's settings")]
    public void ARepositoryWithoutOrigin_SaysSo_WhateverTheUsersConfigSets(string setting)
    {
        var tree = _case.AddWorktree("feature");
        Git(_case.Main, "remote", "remove", "origin");
        File.AppendAllText(_case.Machine.GlobalConfig, $"[remote \"origin\"]\n\t{setting}\n");

        var (code, stdout, _) = _case.Clean("--dry-run", tree);

        Assert.True(code == 0, stdout);
        Assert.Contains("branch feature would be kept (no origin remote)", LineFor(stdout, tree));
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Edge("a ^ line that Git refuses keeps the branch, and the reason is Git's own")]
    [InlineData("^refs/heads/master:refs/remotes/origin/master")]
    [InlineData("^refs/heads/no..name")]
    [Trait("Job", "edge: DYD-4713, a ^ line that Git refuses keeps the branch, and the reason is Git's own")]
    public void ALineThatGitRefuses_KeepsTheBranch(string except)
    {
        var tree = _case.AddWorktree("feature");
        Git(_case.Main, "config", "--add", "remote.origin.fetch", except);

        var dry = _case.Clean("--dry-run", tree);
        var real = _case.Clean(tree);

        Assert.True(dry.Code == 0 && real.Code == 0, dry.Stdout + real.Stdout);
        Assert.Matches("branch feature would be kept \\(git cannot read origin's settings: .*invalid refspec", dry.Stdout);
        Assert.Matches("branch feature kept \\(git cannot read origin's settings: .*invalid refspec", real.Stdout);
        Assert.True(_case.HasBranch("feature"));
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("after git remote set-branches origin topic the old copy of a rewritten default counted as holding a commit, and dydo archive clean dropped the last thing that named it")]
    [InlineData("an ordinary branch")]
    [InlineData("a detached worktree")]
    [InlineData("a detached worktree's reflog")]
    [InlineData("a branch's reflog")]
    [Trait("Job", "trap: DYD-4658, after git remote set-branches origin topic the old copy of a rewritten default counted as holding a commit, and dydo archive clean dropped the last thing that named it")]
    public void ACommitThatOnlyAnOldCopyOfTheDefaultHolds_IsNotLost(string holder)
    {
        var tree = _case.AddWorktree("feature");
        CommitFile(tree, "one.txt", "first\n");
        var commit = _case.Tip("feature");
        Git(tree, "push", "-q", "origin", "feature:master", "master:topic");
        if (holder.StartsWith("a detached", StringComparison.Ordinal))
        {
            Git(tree, "switch", "-q", "--detach");
            Git(_case.Main, "branch", "-q", "-D", "feature");
        }
        if (holder == "a detached worktree's reflog")
            Git(tree, "switch", "-q", "--detach", "HEAD~1");
        if (holder == "a branch's reflog")
            Git(tree, "switch", "-q", "-C", "feature", "HEAD~1");
        Git(_case.Main, "remote", "set-branches", "origin", "topic");
        Git(_case.Origin, "update-ref", "refs/heads/master", "refs/heads/topic");

        var (code, stdout, _) = _case.Clean(tree);
        Git(_case.Main, "remote", "set-branches", "origin", "*");
        Git(_case.Main, "fetch", "-q", "origin");

        Assert.True(code == 0 && !Directory.Exists(tree), stdout);
        var refs = Git(_case.Main, "for-each-ref", "--contains", commit).Text;
        var log = _case.HasBranch("feature") ? Git(_case.Main, "log", "-g", "--format=%H", "feature").Text : "";
        Assert.True(refs.Length > 0 || log.Contains(commit, StringComparison.Ordinal), $"nothing names {commit} any more:\n{stdout}");
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("twin, the check of origin's fetch setting must not keep a merged branch where that setting takes the default")]
    [InlineData("merged since the last fetch")]
    [InlineData("a single-branch clone")]
    [InlineData("a shallow clone")]
    [Trait("Job", "trap: DYD-4658 twin, the check of origin's fetch setting must not keep a merged branch where that setting takes the default")]
    public void AMergedBranch_StillGoes_WhereTheDefaultIsFetched(string repository)
    {
        string[]? clone = repository switch { "a single-branch clone" => ["--single-branch"], "a shallow clone" => ["--depth=1"], _ => null };
        var main = clone == null ? _case.Main : Path.Combine(_case.Root, "own");
        if (clone != null)
            Git(_case.Root, ["clone", "-q", .. clone, "file://" + _case.Origin, main]);
        Environment.CurrentDirectory = main;
        var tree = Path.Combine(_case.Root, "on-feature");
        Git(main, "worktree", "add", "-q", "-b", "feature", tree);
        foreach (var (key, value) in new[] { ("user.name", "Test"), ("user.email", "test@example.com"), ("commit.gpgsign", "false") })
            Git(main, "config", key, value);
        CommitFile(tree, "one.txt", "first\n");
        Git(tree, "push", "-q", _case.Origin, "feature:master");

        var (code, stdout, _) = _case.Clean(tree);

        Assert.True(code == 0, stdout);
        Assert.Contains("branch feature deleted (merged into origin/master)", LineFor(stdout, tree));
    }
}

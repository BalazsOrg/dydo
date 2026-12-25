namespace DynaDocs.Tests.Machine.Clean;

using static CleanCase;

/// <summary>
/// The one fetch of <c>dydo archive clean</c> writes only the copies of origin's branches, whatever the user's fetch
/// settings say (dydo-commands-archive-clean.md, Branches).
/// </summary>
[Collection("Integration")]
public sealed class CleanFetchTests : IDisposable
{
    private readonly CleanCase _case = new();

    public void Dispose() => _case.Dispose();

    [Theory]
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

    // git fetch goes into submodules by their own settings when the user has set it to.
    [Fact]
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

    // origin rewound master after the last fetch that took it, so the copy here still holds what origin dropped.
    [Theory]
    [InlineData("+refs/heads/topic:refs/remotes/origin/topic", null, false)]
    [InlineData("+refs/heads/*:refs/remotes/origin/*", "^refs/heads/master", false)]
    [InlineData("+refs/heads/master:refs/remotes/origin/copy", null, false)]
    [InlineData("+refs/heads/master:refs/remotes/origin/master", null, true)]
    [InlineData("+refs/heads/mas*:refs/remotes/origin/mas*", null, true)]
    [Trait("Job", "trap: DYD-4092, dydo archive clean judged a branch merged by a copy of origin's default that its fetch setting no longer takes, and took that copy for a holder of commits; twin: a setting that takes only the default still tells")]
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
}

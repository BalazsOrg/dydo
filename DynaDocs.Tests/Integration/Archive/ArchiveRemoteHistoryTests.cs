namespace DynaDocs.Tests.Integration.Archive;

using Dytest.TestTags;

[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ArchiveRemoteHistoryTests : LiveGitHubCaseBase
{
    [SkippableFact]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md dydo archive (remote history is fetched into a temporary ref before a real archive; the archive holds it, and no fetched ref is left)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (remote history is fetched into a temporary ref before a real archive; the archive holds it, and no fetched ref is left)")]
    public async Task RemoteAheadOfTheCheckout_IsFetchedIntoTheArchive_AndNoFetchedRefIsLeft()
    {
        var (tip, _) = LiveTopic();
        var ahead = RemoteOnlyCommit(tip, "pushed from elsewhere");
        PushElsewhere(ahead);
        var before = Git("for-each-ref", "--format=%(refname)").Split('\n')
            .Where(name => name is not ("refs/heads/topic" or "refs/remotes/origin/topic")).ToList();

        var result = await DydoAsync("archive", "branch", "topic");

        result.AssertSuccess();
        Assert.Equal(before, Git("for-each-ref", "--format=%(refname)").Split('\n').ToList());
        Assert.Null(RemoteTopic());
        var id = Assert.Single(ArchiveIds());
        CollectGarbage();
        Assert.False(Holds(ahead), "the remote's commit outlived the garbage collection");
        (await DydoAsync("archive", "restore", id)).AssertSuccess();
        Assert.Contains($" {ahead}", Git("for-each-ref", "--format=%(refname) %(objectname)", $"refs/dydo-restored/{id}/"));
        Assert.Equal(tip, Ref("refs/heads/topic"));
    }

    [SkippableFact]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("recovery (a local tip diverged from its remote, a reflog-only commit and the remote's own tip all come back after both refs are deleted)")]
    [Trait("Job", "contract: DYD-1029 recovery (a local tip diverged from its remote, a reflog-only commit and the remote's own tip all come back after both refs are deleted)")]
    public async Task DivergedRemoteAndReflogOnlyWork_AllComeBack()
    {
        var (pushed, _) = LiveTopic();
        var remote = RemoteOnlyCommit(pushed, "pushed from elsewhere");
        PushElsewhere(remote);
        Git("switch", "-q", "topic");
        var reflogOnly = Commit("dropped.txt", "dropped\n", "kept only by the reflog");
        Git("reset", "-q", "--hard", pushed);
        var local = Commit("local.txt", "local\n", "local work the remote never saw");
        Git("switch", "-q", "main");

        (await DydoAsync("archive", "branch", "topic")).AssertSuccess();
        Assert.Null(RemoteTopic());
        Assert.Null(Ref("refs/heads/topic"));
        var id = Assert.Single(ArchiveIds());
        CollectGarbage();
        Assert.All(new[] { remote, reflogOnly, local }, tip => Assert.False(Holds(tip), $"{tip} outlived the garbage collection"));
        (await DydoAsync("archive", "restore", id)).AssertSuccess();

        var recovered = Git("for-each-ref", "--format=%(objectname)", $"refs/dydo-restored/{id}/").Split('\n');
        Assert.All(new[] { remote, reflogOnly, local }, tip => Assert.Contains(tip, recovered));
        Assert.Equal(local, Ref("refs/heads/topic"));
    }

    [SkippableFact]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md dydo archive (the OID is rechecked before each destructive step: a ref moved while it is fetched keeps every target)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (the OID is rechecked before each destructive step: a ref moved while it is fetched keeps every target)")]
    public async Task RemoteMovedAsItIsFetched_KeepsEveryTarget()
    {
        var (tip, _) = LiveTopic();
        var moved = RemoteOnlyCommit(tip, "pushed while fetching");
        File.Delete(Host.SshLog);

        var result = await RunAsync("before-fetch", () => PushElsewhere(moved), Target(null));

        Assert.True(result.ExitCode == 2, $"exit {result.ExitCode}\n{result.Stdout}");
        Assert.Contains("before-fetch", Reached);
        Assert.Equal(moved, RemoteTopic());
        Assert.False(Pushed(), "the run pushed");
        AssertLocalKept(tip, null);
    }

    [SkippableFact]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Trap("the old UnfetchedRemote journey (a branch only on the remote is archived from the remote tip and restored at it)")]
    [Trait("Job", "trap: the old UnfetchedRemote journey (a branch only on the remote is archived from the remote tip and restored at it)")]
    public async Task BranchOnlyOnTheRemote_IsArchived_AndRestoredAtTheRemoteTip()
    {
        var remoteTip = LiveRemoteOnlyTopic();
        Assert.False(Holds(remoteTip), "the checkout already held the remote's commit");

        var result = await DydoAsync("archive", "branch", "topic");

        result.AssertSuccess();
        Assert.Null(RemoteTopic());
        var id = Assert.Single(ArchiveIds());
        CollectGarbage();
        (await DydoAsync("archive", "restore", id)).AssertSuccess();
        Assert.Equal(remoteTip, Ref("refs/heads/topic"));
        Assert.Null(RemoteTopic());
    }

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md archive restore --remote (republishes the original same-name remote tip even when it diverged from the local tip; --branch renames only the primary branch)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md archive restore --remote (republishes the original same-name remote tip even when it diverged from the local tip; --branch renames only the primary branch)")]
    [InlineData(null)]
    [InlineData("renamed")]
    public async Task RemoteRestore_RepublishesTheOriginalRemoteTip_EvenWhenItDiverged(string? branch)
    {
        var (tip, _) = LiveTopic();
        var remoteTip = RemoteOnlyCommit(tip, "remote side");
        PushElsewhere(remoteTip);
        Git("switch", "-q", "topic");
        var localTip = Commit("local.txt", "local side\n", "local side");
        Git("switch", "-q", "main");
        (await DydoAsync("archive", "branch", "topic")).AssertSuccess();
        var id = Assert.Single(ArchiveIds());
        CollectGarbage();

        var restore = await DydoAsync(["archive", "restore", id, "--remote", .. branch == null ? Array.Empty<string>() : ["--branch", branch]]);

        restore.AssertSuccess();
        Assert.Equal(localTip, Ref("refs/heads/" + (branch ?? "topic")));
        Assert.Equal(remoteTip, RemoteTopic());
        if (branch != null)
            Assert.Null(Ref("refs/heads/topic"));
        Assert.Equal([id], ArchiveIds());
    }

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md archive restore --remote (an existing remote ref refuses, even one at the archived tip; nothing is overwritten and the archive remains)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md archive restore --remote (an existing remote ref refuses, even one at the archived tip; nothing is overwritten and the archive remains)")]
    [InlineData("at another commit")]
    [InlineData("at the archived remote tip")]
    public async Task RemoteRestore_WhenTheRemoteRefExists_Refuses(string existing)
    {
        var (tip, _) = LiveTopic();
        (await DydoAsync("archive", "branch", "topic")).AssertSuccess();
        var id = Assert.Single(ArchiveIds());
        var present = existing == "at the archived remote tip" ? tip : Git("rev-parse", "main");
        PushElsewhere(present);
        var before = Targets();

        var restore = await DydoAsync("archive", "restore", id, "--remote");

        Assert.True(restore.ExitCode == 2, $"{existing}: exit {restore.ExitCode}\n{restore.Stdout}");
        Assert.Equal(present, RemoteTopic());
        Assert.Equal(before, Targets());
        Assert.Equal([id], ArchiveIds());
    }

    [SkippableFact]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md archive restore --remote (a create-only lease: a ref another push created after the check is kept)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md archive restore --remote (a create-only lease: a ref another push created after the check is kept)")]
    public async Task RemoteRestore_RefCreatedJustBeforeThePush_TheLeaseKeepsIt()
    {
        LiveTopic();
        (await DydoAsync("archive", "branch", "topic")).AssertSuccess();
        var id = Assert.Single(ArchiveIds());
        var rival = Git("rev-parse", "main");
        File.WriteAllText(Host.RivalPush, $"refs/heads/topic {rival}\n");

        var restore = await DydoAsync("archive", "restore", id, "--remote");

        Assert.True(restore.ExitCode == 2, $"exit {restore.ExitCode}\n{restore.Stdout}");
        Assert.True(File.Exists(Host.RivalPush + ".done"), "the restore never pushed, so no rival push could land first");
        Assert.Equal(rival, RemoteTopic());
        Assert.Equal([id], ArchiveIds());
    }

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md archive restore --remote (only the original same-name remote ref: an archive with no remote tip, or a remote that now leads elsewhere, refuses and pushes nothing)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md archive restore --remote (only the original same-name remote ref: an archive with no remote tip, or a remote that now leads elsewhere, refuses and pushes nothing)")]
    [InlineData("the archive has no remote tip")]
    [InlineData("origin now leads to another repository")]
    public async Task RemoteRestore_WithoutTheOriginalRemote_Refuses(string row)
    {
        if (row == "the archive has no remote tip")
            LiveLocalTopic();
        else
            LiveTopic();
        (await DydoAsync("archive", "branch", "topic")).AssertSuccess();
        var id = Assert.Single(ArchiveIds());
        var other = GitHubRemote("other", "owner/other");
        if (row == "origin now leads to another repository")
            Git("remote", "set-url", "origin", "git@github.com:owner/other.git");
        var before = Targets();
        File.Delete(Host.SshLog);

        var restore = await DydoAsync("archive", "restore", id, "--remote");

        Assert.True(restore.ExitCode == 2, $"{row}: exit {restore.ExitCode}\n{restore.Stdout}");
        Assert.False(Pushed(), $"{row}: the restore pushed");
        Assert.Null(RemoteTopic());
        Assert.Empty(GitIn(other, "for-each-ref", "refs/heads/topic"));
        Assert.Equal(before, Targets());
    }
}

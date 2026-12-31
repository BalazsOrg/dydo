namespace DynaDocs.Tests.Integration.Archive;

using Dytest.TestTags;

[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ArchiveLeasedDeleteTests : LiveGitHubCaseBase
{
    public static TheoryData<bool, string, bool, int> EligibleTargets => new()
    {
        { false, "public", false, 0 },
        { true, "public", false, 0 },
        { false, "public", true, 12 },
        { true, "private", false, 0 },
    };

    public static TheoryData<string> ChangesBeforeThePush =>
    [
        "the repository's id changed", "the repository became private", "the repository gained a fork",
        "the repository became a fork", "an open PR now uses topic as its head", "an open PR is now based on topic",
        "the remote ref moved", "GitHub's lookup fails",
    ];

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md dydo archive (deletion order: the leased remote delete, then the worktree, then the local branch; the archive restores what was deleted); trap: the old PublicFork_LeasedOwnDeletionAuthorizesRemainingLocalSteps (a public fork with forks completes after its own deletion)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (deletion order: the leased remote delete, then the worktree, then the local branch; the archive restores what was deleted); trap: the old PublicFork_LeasedOwnDeletionAuthorizesRemainingLocalSteps (a public fork with forks completes after its own deletion)")]
    [MemberData(nameof(EligibleTargets))]
    public async Task EligibleRemoteTarget_IsDeletedOnTheRemoteFirst_ThenTheWorktree_ThenLocally(bool worktree, string visibility, bool fork, int forks)
    {
        var (tip, tree) = LiveTopic(worktree, visibility, fork, forks);
        var seen = new List<string>();
        File.Delete(Host.SshLog);

        var result = await WatchAsync(name =>
        {
            if (name is "before-worktree-delete" or "before-local-delete")
                seen.Add($"{name}: remote {RemoteTopic() != null}, worktree {tree != null && Directory.Exists(tree)}, local {Ref("refs/heads/topic") != null}");
        }, Target(tree));

        result.AssertSuccess();
        var expected = new List<string>();
        if (tree != null)
            expected.Add("before-worktree-delete: remote False, worktree True, local True");
        expected.Add("before-local-delete: remote False, worktree False, local True");
        Assert.Equal(expected, seen);
        Assert.Null(RemoteTopic());
        Assert.Null(Ref("refs/heads/topic"));
        Assert.Single(File.ReadAllLines(Host.SshLog), line => line.StartsWith("git-receive-pack", StringComparison.Ordinal));
        var id = Assert.Single(ArchiveIds());
        (await DydoAsync("archive", "restore", id)).AssertSuccess();
        Assert.Equal(tip, Ref("refs/heads/topic"));
        Assert.Null(RemoteTopic());
    }

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md dydo archive (an expected-OID remote lease: a ref another push moved after the last check is kept, and so is every local target)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (an expected-OID remote lease: a ref another push moved after the last check is kept, and so is every local target)")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RemoteMovedJustBeforeThePush_TheLeaseKeepsIt(bool worktree)
    {
        var (tip, tree) = LiveTopic(worktree);
        var moved = Git("rev-parse", "main");
        File.WriteAllText(Host.RivalPush, $"refs/heads/topic {moved}\n");

        var result = await RunAsync("before-remote-delete", () => { }, Target(tree));

        AssertStoppedWithTheArchive(result, "before-remote-delete", "a rival push before ours");
        Assert.True(File.Exists(Host.RivalPush + ".done"), "the run never pushed, so no rival push could land first");
        Assert.Equal(moved, RemoteTopic());
        AssertLocalKept(tip, tree);
    }

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md dydo archive (identity, visibility/fork metadata, OID and PR eligibility are rechecked before the leased push; a change or a failed lookup keeps every target)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (identity, visibility/fork metadata, OID and PR eligibility are rechecked before the leased push; a change or a failed lookup keeps every target)")]
    [MemberData(nameof(ChangesBeforeThePush))]
    public async Task ChangeSeenBeforeThePush_KeepsEveryTarget(string change)
    {
        var (tip, _) = LiveTopic();
        var main = Git("rev-parse", "main");
        File.Delete(Host.SshLog);

        var result = await RunAsync("before-remote-delete", () =>
        {
            switch (change)
            {
                case "the repository's id changed": Metadata(id: "R_replaced"); break;
                case "the repository became private": Metadata("private"); break;
                case "the repository gained a fork": Metadata(forks: 1); break;
                case "the repository became a fork": Metadata(fork: true); break;
                case "an open PR now uses topic as its head":
                    LiveHeads([Pull("PR_1", "topic", "main")]);
                    LiveOwn([Pull("PR_1", "topic", "main")]);
                    break;
                case "an open PR is now based on topic": LiveOwn([Pull("PR_1", "work", "topic")]); break;
                case "the remote ref moved": PushElsewhere(main); break;
                case "GitHub's lookup fails": GitHub.AnswerBytes("own", "first", "{}"u8.ToArray(), exit: 1); break;
            }
        }, Target(null));

        AssertStoppedWithTheArchive(result, "before-remote-delete", change);
        Assert.Equal(change == "the remote ref moved" ? main : tip, RemoteTopic());
        Assert.False(Pushed(), $"{change}: the run pushed");
        AssertLocalKept(tip, null);
    }

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md dydo archive (metadata is reread after pagination, immediately before the leased push: fork metadata that changes while the listings are read keeps every target)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (metadata is reread after pagination, immediately before the leased push: fork metadata that changes while the listings are read keeps every target)")]
    [InlineData(1, false)]
    [InlineData(0, true)]
    public async Task ForkMetadataChangesWhileTheListingsAreRead_KeepsEveryTarget(int forks, bool fork)
    {
        var (tip, tree) = LiveTopic(worktree: true);
        var reads = 0;
        File.Delete(Host.SshLog);

        var result = await RunAsync("before-remote-delete", () =>
        {
            reads = GitHub.Served("metadata", "first") + 2;
            GitHub.AnswerFrom("metadata", "first", reads, Repository(fork, forks));
        }, Target(tree));

        AssertStoppedWithTheArchive(result, "before-remote-delete", "a fork during the listings");
        Assert.True(GitHub.Served("metadata", "first") >= reads, "GitHub's metadata was not read again after the listings");
        Assert.Equal(tip, RemoteTopic());
        Assert.False(Pushed(), "the run pushed");
        AssertLocalKept(tip, tree);
    }

    private static System.Text.Json.Nodes.JsonObject Repository(bool fork, int forks) => new()
    {
        ["node_id"] = RepoId, ["full_name"] = Slug, ["visibility"] = "public",
        ["private"] = false, ["fork"] = fork, ["forks_count"] = forks,
    };
}

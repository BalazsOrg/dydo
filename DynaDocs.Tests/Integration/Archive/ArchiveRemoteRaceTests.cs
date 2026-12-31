namespace DynaDocs.Tests.Integration.Archive;

using System.Text.Json.Nodes;
using Dytest.TestTags;

[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ArchiveRemoteRaceTests : LiveGitHubCaseBase
{
    private const string WorktreeStep = "before-worktree-delete";
    private const string LocalStep = "before-local-delete";

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md dydo archive (after its own remote deletion, a worktree file or the local ref changed alone stops the remaining steps and keeps the complete archive; trap: the old AfterOwnDeletion file and local ref changes)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (after its own remote deletion, a worktree file or the local ref changed alone stops the remaining steps and keeps the complete archive; trap: the old AfterOwnDeletion file and local ref changes)")]
    [InlineData("a worktree file changed", WorktreeStep, true)]
    [InlineData("topic moved", WorktreeStep, true)]
    [InlineData("topic moved", LocalStep, true)]
    [InlineData("topic moved", LocalStep, false)]
    public async Task ALocalChangeAfterItsOwnRemoteDeletion_StopsTheRemainingSteps(string change, string step, bool worktree)
    {
        var (tip, tree) = LiveTopic(worktree);
        var kept = tip;

        var result = await RunAsync(step, () =>
        {
            Assert.Null(RemoteTopic());
            if (change == "a worktree file changed")
                File.WriteAllText(Path.Combine(tree!, "topic.txt"), "late bytes\n");
            else
                Git("update-ref", "refs/heads/topic", kept = Git("commit-tree", Git("rev-parse", "topic^{tree}"), "-p", tip, "-m", "late"));
        }, Target(tree));

        AssertStoppedWithTheArchive(result, step, change);
        var outcome = worktree && step == LocalStep
            ? "remote step complete; worktree removed; local branch retained"
            : "remote deleted; worktree/local branch retained";
        Assert.Contains($"Partial/refused deletion: {outcome}", result.Stdout);
        Assert.Null(RemoteTopic());
        Assert.Equal(kept, Ref("refs/heads/topic"));
        if (tree != null)
            Assert.Equal(step == WorktreeStep, Directory.Exists(tree));
    }

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md dydo archive (an initially absent ref: GitHub alone showing the ref while git still lacks it refuses at a later step; nothing is pushed; trap: the old InitiallyAbsent API ref row)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (an initially absent ref: GitHub alone showing the ref while git still lacks it refuses at a later step; nothing is pushed; trap: the old InitiallyAbsent API ref row)")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InitiallyAbsentRef_GitHubAloneShowsItAtALaterStep_KeepsTheLocalTargets(bool worktree)
    {
        var (tip, tree) = LiveLocalTopic(worktree);
        File.Delete(Host.SshLog);

        var result = await RunAsync(worktree ? WorktreeStep : LocalStep, () =>
        {
            foreach (var kind in new[] { "heads", "own" })
                GitHub.AnswerAbsent(kind, "first", FakeGitHub.Listing(RepoId, Slug, "topic", tip, kind == "heads", FakeGitHub.Page([], 0, null, hasNext: false)));
        }, Target(tree));

        AssertStoppedWithTheArchive(result, worktree ? WorktreeStep : LocalStep, "GitHub alone shows the ref");
        Assert.Null(RemoteTopic());
        Assert.False(Pushed(), "the run pushed");
        AssertLocalKept(tip, tree);
    }

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md dydo archive (an initially absent ref: a fork seen only on a later check's second metadata read refuses; trap: the old InitiallyAbsent_FinalMetadataRead row)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (an initially absent ref: a fork seen only on a later check's second metadata read refuses; trap: the old InitiallyAbsent_FinalMetadataRead row)")]
    [InlineData(false, true, 0)]
    [InlineData(false, false, 1)]
    [InlineData(true, true, 0)]
    [InlineData(true, false, 1)]
    public async Task InitiallyAbsentRef_ForkOnlyOnTheSecondMetadataRead_KeepsTheLocalTargets(bool worktree, bool fork, int forks)
    {
        var (tip, tree) = LiveLocalTopic(worktree);
        var step = worktree ? WorktreeStep : LocalStep;
        var second = 0;
        File.Delete(Host.SshLog);

        var result = await RunAsync(step, () =>
        {
            second = GitHub.Served("metadata", "first") + 2;
            GitHub.AnswerFrom("metadata", "first", second, new JsonObject
            {
                ["node_id"] = RepoId, ["full_name"] = Slug, ["visibility"] = "public",
                ["private"] = false, ["fork"] = fork, ["forks_count"] = forks,
            });
        }, Target(tree));

        AssertStoppedWithTheArchive(result, step, "a fork on the second metadata read");
        Assert.True(GitHub.Served("metadata", "first") >= second, "the check never read the metadata a second time");
        Assert.Null(RemoteTopic());
        Assert.False(Pushed(), "the run pushed");
        AssertLocalKept(tip, tree);
    }
}

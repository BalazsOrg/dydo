namespace DynaDocs.Tests.Integration.Archive;

using Dytest.TestTags;

[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ArchiveCommitTests : LiveGitHubCaseBase
{
    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("a commit and its revert, which leave no change behind, come back from archive branch and archive worktree, pushed or not")]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [Trait("Job", "contract: DYD-4376 a commit and its revert, which leave no change behind, come back from archive branch and archive worktree, pushed or not")]
    public async Task ACommitAndItsRevert_ComeBack(bool worktree, bool pushed)
    {
        var (idea, tree) = pushed ? LiveTopic(worktree) : LiveLocalTopic(worktree);
        var reverted = tree ?? Path.Combine(Host.Scratch, "elsewhere");
        if (tree == null)
            Git("worktree", "add", "-q", reverted, "topic");
        GitIn(reverted, "revert", "--no-edit", "HEAD");
        if (tree == null)
            Git("worktree", "remove", reverted);
        var tip = Ref("refs/heads/topic")!;

        await ArchiveAndRestoreAsync(tree, idea, tip);

        Assert.Equal(tip, Ref("refs/heads/topic"));
    }

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Trap("git push deletes the copy of the remote branch with it, and a commit only that copy or its log named was in no entry")]
    [InlineData("the copy is older than the branch")]
    [InlineData("the log of the copy")]
    [Trait("Job", "trap: DYD-4376 git push deletes the copy of the remote branch with it, and a commit only that copy or its log named was in no entry")]
    public async Task WhatOnlyTheCopyOfTheRemoteBranchNames_ComesBack(string state)
    {
        var (tip, _) = LiveTopic();
        var old = Git("commit-tree", "-p", tip, "-m", "only the copy knows this", "main^{tree}");
        Git("update-ref", "refs/remotes/origin/topic", old);
        if (state == "the log of the copy")
            Git("update-ref", "refs/remotes/origin/topic", tip);

        await ArchiveAndRestoreAsync(null, old);
    }

    [SkippableFact]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("a copy of the remote branch that moves while the archive is written stops the run before anything is deleted")]
    [Trait("Job", "contract: DYD-4376 a copy of the remote branch that moves while the archive is written stops the run before anything is deleted")]
    public async Task ACopyThatMovesMeanwhile_StopsTheRun()
    {
        var (tip, _) = LiveTopic();
        var moved = Git("commit-tree", "-p", tip, "-m", "fetched meanwhile", "main^{tree}");

        var result = await RunAsync("before-remote-delete", () => Git("update-ref", "refs/remotes/origin/topic", moved), Target(null));

        result.AssertExitCode(2);
        Assert.Contains("The copy of the remote branch changed", result.Stdout);
        Assert.Equal((tip, tip, moved), (RemoteTopic(), Ref("refs/heads/topic"), Ref("refs/remotes/origin/topic")));
    }

    [SkippableFact]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Trap("archive worktree left out what only the log of a private ref named")]
    [Trait("Job", "trap: DYD-4376 archive worktree left out what only the log of a private ref named")]
    public async Task WhatOnlyTheLogOfAPrivateRefNames_ComesBack()
    {
        var (tip, tree) = LiveLocalTopic(worktree: true);
        Git("config", "core.logAllRefUpdates", "always");
        var only = Git("commit-tree", "-p", tip, "-m", "only the log knows this", "main^{tree}");
        GitIn(tree!, "update-ref", "refs/worktree/mine", only);
        GitIn(tree!, "update-ref", "refs/worktree/mine", "main");

        await ArchiveAndRestoreAsync(tree, only);
    }

    private async Task ArchiveAndRestoreAsync(string? tree, params string[] commits)
    {
        (await DydoAsync(["archive", .. tree == null ? new[] { "branch", "topic" } : ["worktree", tree]])).AssertSuccess();
        Assert.Null(Ref("refs/heads/topic"));
        Assert.Null(RemoteTopic());
        var id = Assert.Single(ArchiveIds());
        CollectGarbage();
        Assert.All(commits, commit => Assert.False(Holds(commit), $"{commit} outlived the garbage collection"));

        (await DydoAsync("archive", "restore", id)).AssertSuccess();

        Assert.All(commits, commit => Assert.NotEmpty(Git("for-each-ref", "--contains", commit)));
    }
}

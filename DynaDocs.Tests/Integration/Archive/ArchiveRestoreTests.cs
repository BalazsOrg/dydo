namespace DynaDocs.Tests.Integration.Archive;

using Dytest.TestTags;

[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ArchiveRestoreTests : ArchiveCaseBase
{
    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md archive restore (never overwrites a branch, a path or a conflicting recovery ref; the archive remains)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md archive restore (never overwrites a branch, a path or a conflicting recovery ref; the archive remains)")]
    [InlineData("branch")]
    [InlineData("path")]
    [InlineData("recovery ref")]
    public async Task ExistingTarget_RefusesTheRestore_AndIsLeftAsItWas(string existing)
    {
        var tree = Worktree("topic");
        (await DydoAsync("archive", "worktree", tree)).AssertSuccess();
        var id = ArchiveIds().Single();
        switch (existing)
        {
            case "branch":
                Git("branch", "topic", "main");
                break;
            case "path":
                Directory.CreateDirectory(tree);
                File.WriteAllText(Path.Combine(tree, "mine.txt"), "made after the archive\n");
                break;
            default:
                var unrelated = Git("commit-tree", Git("rev-parse", "main^{tree}"), "-m", "not archived");
                Git("update-ref", $"refs/dydo-restored/{id}/tip-0000", unrelated);
                break;
        }
        var before = Targets();
        var files = Directory.Exists(tree) ? Files(tree) : null;

        var restore = await DydoAsync("archive", "restore", id);

        restore.AssertExitCode(2);
        if (existing == "branch")
            Assert.Contains("--branch <new-name>", restore.Stdout + restore.Stderr);
        Assert.Equal(before, Targets());
        if (files != null)
            Assert.Equal(files, Files(tree));
        Assert.Equal([id], ArchiveIds());
    }

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md archive restore (every captured tip under refs/dydo-restored/<id>/<tip-id>, listed; identical recovery refs accepted)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md archive restore (every captured tip under refs/dydo-restored/<id>/<tip-id>, listed; identical recovery refs accepted)")]
    public async Task EveryCapturedTip_IsRecoverable_AndARepeatRestoreAcceptsItsOwnRefs()
    {
        var first = Branch("topic");
        Git("switch", "-q", "topic");
        Git("commit", "-q", "--amend", "-m", "work on topic, amended");
        var tip = Git("rev-parse", "HEAD");
        Git("switch", "-q", "main");
        (await DydoAsync("archive", "branch", "topic")).AssertSuccess();
        var id = ArchiveIds().Single();
        CollectGarbage();
        Assert.False(DynaDocs.Services.GitRunner.Run(TestDir, "cat-file", "-e", first).Ok, "the amended-away commit outlived the garbage collection");

        var list = await DydoAsync("archive", "list");
        (await DydoAsync("archive", "restore", id)).AssertSuccess();

        var recovery = Git("for-each-ref", "--format=%(refname) %(objectname)", $"refs/dydo-restored/{id}/").Split('\n');
        Assert.All(recovery, line => Assert.Matches($"^refs/dydo-restored/{id}/[^/ ]+ [0-9a-f]{{40,64}}$", line));
        var oids = recovery.Select(line => line.Split(' ')[1]).ToList();
        Assert.Contains(tip, oids);
        Assert.Contains(first, oids);
        Assert.All(recovery, line => Assert.Contains(line.Split(' ')[0], list.Stdout));
        Assert.Equal(tip, Ref("refs/heads/topic"));

        Git("update-ref", "-d", "refs/heads/topic");
        (await DydoAsync("archive", "restore", id)).AssertSuccess();
        Assert.Equal(tip, Ref("refs/heads/topic"));
        Assert.Equal([id], ArchiveIds());
    }

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Trap("a restore refused after ignore rules changed must preserve the rules and refs and say where to find the work")]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Job", "trap: DYD-1133 and DYD-4454 a restore refused after ignore rules changed must preserve the rules and refs and say where to find the work")]
    public async Task ChangedIgnoreRules_RefuseTheRestore_BeforeAnyRef(bool global)
    {
        var exclude = global ? Path.Combine(Host.Home, ".config", "git", "ignore") : Path.Combine(TestDir, ".git", "info", "exclude");
        Directory.CreateDirectory(Path.GetDirectoryName(exclude)!);
        File.WriteAllText(exclude, "local-only.log\n");
        var tree = Worktree("topic");
        File.WriteAllText(Path.Combine(tree, "local-only.log"), "ignored by the repository's exclude\n");
        (await DydoAsync("archive", "worktree", tree)).AssertSuccess();
        File.WriteAllText(exclude, "something-else.log\n");
        var before = Targets();

        var id = ArchiveIds().Single();
        var restore = await DydoAsync("archive", "restore", id);

        restore.AssertExitCode(2);
        Assert.Contains(global ? "global Git ignore" : "info/exclude", restore.Stdout + restore.Stderr);
        Assert.Contains(Path.Combine(ArchiveRoot, id, "files"), restore.Stdout + restore.Stderr);
        Assert.Equal(before, Targets());
        Assert.Equal("something-else.log\n", File.ReadAllText(exclude));
        Assert.False(Directory.Exists(tree), "the refused restore rebuilt the worktree");

        File.WriteAllText(exclude, "local-only.log\n");
        (await DydoAsync("archive", "restore", id)).AssertSuccess();
        Assert.Equal("ignored by the repository's exclude\n", File.ReadAllText(Path.Combine(tree, "local-only.log")));
    }

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md archive restore --branch (renames only the primary branch)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md archive restore --branch (renames only the primary branch)")]
    public async Task BranchOption_RenamesOnlyThePrimaryBranch()
    {
        var tip = Branch("topic");
        (await DydoAsync("archive", "branch", "topic")).AssertSuccess();

        (await DydoAsync("archive", "restore", ArchiveIds().Single(), "--branch", "renamed")).AssertSuccess();

        Assert.Equal(tip, Ref("refs/heads/renamed"));
        Assert.Null(Ref("refs/heads/topic"));
    }

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md archive restore (an originally detached worktree stays detached unless --branch attaches it)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md archive restore (an originally detached worktree stays detached unless --branch attaches it)")]
    [InlineData(null)]
    [InlineData("attached")]
    public async Task DetachedWorktree_StaysDetached_UnlessBranchAttachesIt(string? branch)
    {
        var tree = Worktree("topic");
        GitIn(tree, "switch", "-q", "--detach");
        var head = GitIn(tree, "rev-parse", "HEAD");
        (await DydoAsync("archive", "worktree", tree)).AssertSuccess();

        (await DydoAsync(["archive", "restore", ArchiveIds().Single(), .. branch == null ? Array.Empty<string>() : new[] { "--branch", branch }])).AssertSuccess();

        Assert.Equal(head, GitIn(tree, "rev-parse", "HEAD"));
        var attached = DynaDocs.Services.GitRunner.Run(tree, "symbolic-ref", "-q", "--short", "HEAD");
        Assert.Equal(branch ?? "", attached.Ok ? attached.Text.Trim() : "");
    }

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md archive restore --path (reconstructs the worktree in a new location)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md archive restore --path (reconstructs the worktree in a new location)")]
    public async Task PathOption_RebuildsTheWorktreeElsewhere()
    {
        var tree = Worktree("topic");
        File.WriteAllText(Path.Combine(tree, "untracked.txt"), "not committed\n");
        var before = TreeState.Of(tree);
        (await DydoAsync("archive", "worktree", tree)).AssertSuccess();
        var elsewhere = Path.Combine(Host.Scratch, "elsewhere", "topic");

        (await DydoAsync("archive", "restore", ArchiveIds().Single(), "--path", elsewhere)).AssertSuccess();

        Assert.Equal(before, TreeState.Of(elsewhere));
        Assert.False(Directory.Exists(tree), "the restore also rebuilt the original path");
        Assert.Contains(elsewhere, Git("worktree", "list", "--porcelain"));
    }

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Trap("a restore refused part-way left its branch, recovery refs and worktree, so the retry collided")]
    [Trait("Job", "trap: DYD-3407 (a restore refused part-way left its branch, recovery refs and worktree, so the retry collided)")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ARestoreThatFailsPartWay_LeavesNothingBehind_AndTheRetrySucceeds(bool elsewhere)
    {
        var tree = Worktree("topic");
        File.WriteAllText(Path.Combine(tree, "untracked.txt"), "not committed\n");
        var files = TreeState.Of(tree);
        (await DydoAsync("archive", "worktree", tree)).AssertSuccess();
        var id = ArchiveIds().Single();
        var target = elsewhere ? Path.Combine(Host.Scratch, "new", "deep", "topic") : tree;
        string[] args = elsewhere ? ["restore", id, "--path", target] : ["restore", id];
        var before = State();
        var reached = false;

        var failed = await ArchiveWithAsync(new DynaDocs.Services.SafeDeleteDependencies
        {
            Checkpoint = step =>
            {
                if (step != "before-reconstruct")
                    return;
                reached = Ref("refs/heads/topic") != null && Directory.Exists(target);
                throw new IOException("No space left on device");
            },
        }, args);

        Assert.True(reached, failed.Stdout + failed.Stderr);
        failed.AssertExitCode(2);
        Assert.Equal(before, State());
        Assert.False(Directory.Exists(target), "the refused restore left a folder");
        Assert.False(Directory.Exists(Path.Combine(Host.Scratch, "new")), "the refused restore left a parent folder");
        (await DydoAsync(["archive", .. args])).AssertSuccess();
        Assert.Equal(files, TreeState.Of(target));
    }

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (entries live in the git common dir, shared by linked worktrees)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (entries live in the git common dir, shared by linked worktrees)")]
    public async Task ArchiveMadeInALinkedWorktree_IsListedAndRestoredFromAnother()
    {
        var tip = Branch("topic");
        var linked = Worktree("first");
        var other = Worktree("second");

        (await DydoInAsync(linked, "archive", "branch", "topic")).AssertSuccess();
        var id = Assert.Single(ArchiveIds());

        Assert.Contains(id, (await DydoInAsync(other, "archive", "list")).Stdout);
        (await DydoInAsync(other, "archive", "restore", id)).AssertSuccess();
        Assert.Equal(tip, Ref("refs/heads/topic"));
    }
}

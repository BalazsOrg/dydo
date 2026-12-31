namespace DynaDocs.Tests.Integration.Archive;

using DynaDocs.Commands;
using DynaDocs.Services;
using DynaDocs.Tests.Integration.GuardHook;
using Dytest.TestTags;

[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ArchiveLateInputTests : ArchiveCaseBase
{
    private string Exclude => Path.Combine(TestDir, ".git", "info", "exclude");

    private string Attributes => Path.Combine(TestDir, ".git", "info", "attributes");

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md dydo archive (a shared exclude or attributes change at a later step retains every target, even with the status unchanged; trap: ChangedCommonInput)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (a shared exclude or attributes change at a later step retains every target, even with the status unchanged; trap: DYD-1133 ChangedCommonInput)")]
    [InlineData("exclude", "before-copy", true)]
    [InlineData("attributes", "before-proof", true)]
    [InlineData("exclude", "before-delete", true)]
    [InlineData("attributes", "before-worktree-delete", true)]
    [InlineData("attributes", "before-worktree-delete", false)]
    public async Task ACommonInputChangedAtALaterStep_RetainsTheTargets(string input, string step, bool present)
    {
        var tree = Prepared(exclude: present || input != "exclude", attributes: present || input != "attributes");
        var status = GitIn(tree, "status", "--porcelain=v1", "--ignored");
        var file = input == "exclude" ? Exclude : Attributes;

        var result = await ArchiveWithAsync(At(step, () => File.AppendAllText(file, "# changed proof input\n")), "worktree", tree);

        Assert.True(result.ExitCode == 2, $"exit {result.ExitCode}\n{result.Stdout}{result.Stderr}");
        Assert.Contains("proof input", result.Stdout + result.Stderr);
        AssertTargetsKept(tree, status);
        Assert.EndsWith("# changed proof input\n", File.ReadAllText(file));
    }

    [SkippableFact]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Trap("the old StatCleanEntryStaleUnderRemovedAttributes row (a reconstruction the proof cannot reproduce refuses before anything is published)")]
    [Trait("Job", "trap: the old StatCleanEntryStaleUnderRemovedAttributes row (a reconstruction the proof cannot reproduce refuses before anything is published)")]
    public async Task AReconstructionThatDiffers_RefusesBeforePublishing()
    {
        var tree = Prepared();
        File.WriteAllText(Path.Combine(tree, "eol.txt"), "base\r\n");
        GitIn(tree, "add", "eol.txt");
        GitIn(tree, "commit", "-q", "-m", "eol.txt, stored as LF under the shared attributes");
        File.SetLastWriteTimeUtc(Path.Combine(tree, "eol.txt"), DateTime.UtcNow.AddHours(-1));
        GitIn(tree, "update-index", "-q", "--refresh");
        File.Delete(Attributes);
        var status = GitIn(tree, "status", "--porcelain=v1", "--ignored");
        Assert.DoesNotContain("eol.txt", status);

        var result = await ArchiveWithAsync(At("before-proof", () =>
        {
            var copy = Directory.GetFiles(Path.Combine(ArchiveRoot), "eol.txt", SearchOption.AllDirectories).Single();
            File.SetLastWriteTimeUtc(copy, DateTime.UtcNow.AddHours(-2));
        }), "worktree", tree);

        Assert.True(result.ExitCode == 2, $"exit {result.ExitCode}\n{result.Stdout}{result.Stderr}");
        Assert.Contains("Reconstructed file/index/status snapshot differs", result.Stdout + result.Stderr);
        Assert.DoesNotContain("Verified archive", result.Stdout);
        Assert.Empty(ArchiveIds());
        AssertTargetsKept(tree, status);
    }

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md dydo archive (proof must succeed before publication or deletion)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (proof must succeed before publication or deletion)")]
    [InlineData("git-inputs")]
    [InlineData("commits.bundle")]
    public async Task DamagedProof_LeavesTheSourceAndPublishesNothing(string payload)
    {
        var tree = Prepared();
        var before = Targets();
        var files = Files(tree);
        var damaged = false;

        var result = await ArchiveWithAsync(At("before-proof", () =>
        {
            var entry = Directory.EnumerateDirectories(ArchiveRoot).Single();
            if (payload == "commits.bundle")
                File.WriteAllBytes(Path.Combine(entry, payload), []);
            else
                File.AppendAllText(Path.Combine(entry, payload, "info", "attributes"), "# late change\n");
            damaged = true;
        }), "worktree", tree);

        Assert.True(damaged, result.Stdout + result.Stderr);
        Assert.Empty(ArchiveIds());
        Assert.Equal(before, Targets());
        Assert.Equal(files, Files(tree));
        result.AssertExitCode(2);
    }

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md dydo archive (damage after verification retains the published entry and every target)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (damage after verification retains the published entry and every target)")]
    [InlineData("git-inputs")]
    [InlineData("files")]
    [InlineData("commits.bundle")]
    public async Task ArchiveBytesDamagedAfterVerification_RetainTheTargets(string payload)
    {
        var tree = Prepared();
        var status = GitIn(tree, "status", "--porcelain=v1", "--ignored");

        string? published = null;
        var result = await ArchiveWithAsync(At("before-delete", () =>
        {
            published = ArchiveIds().Single();
            var entry = Path.Combine(ArchiveRoot, published);
            var target = Path.Combine(entry, payload);
            var file = File.Exists(target) ? target : Directory.EnumerateFiles(target, "*", SearchOption.AllDirectories).Order().First();
            File.AppendAllText(file, "# damaged after verification\n");
        }), "worktree", tree);

        Assert.True(result.ExitCode == 2, $"exit {result.ExitCode}\n{result.Stdout}{result.Stderr}");
        Assert.Equal(published, Assert.Single(ArchiveIds()));
        AssertTargetsKept(tree, status);
    }

    [SkippableFact]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Trap("FinalSnapshotRecheck (a change to the worktree root mode alone prevents its removal)")]
    [Trait("Job", "trap: FinalSnapshotRecheck (a change to the worktree root mode alone prevents its removal)")]
    public async Task RootModeChangedBeforeRemoval_KeepsTheWorktreeAndBranch()
    {
        var tree = Prepared();
        var before = Targets();
        var files = Files(tree);
        var status = GitIn(tree, "status", "--porcelain=v1", "--ignored");
        var changed = File.GetUnixFileMode(tree) ^ UnixFileMode.GroupRead;

        var result = await ArchiveWithAsync(At("before-worktree-delete", () =>
        {
            Assert.Equal(Path.Combine(Host.Scratch, "trees", "topic"), FixtureRoot.RealPath(tree));
            Assert.Equal(Path.Combine(TestDir, ".git"), FixtureRoot.RealPath(GitIn(tree, "rev-parse", "--path-format=absolute", "--git-common-dir")));
            File.SetUnixFileMode(tree, changed);
        }), "worktree", tree);

        Assert.Equal(before, Targets());
        Assert.Equal(changed, File.GetUnixFileMode(tree));
        Assert.Equal(files, Files(tree));
        AssertTargetsKept(tree, status);
        result.AssertExitCode(2);
    }

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Trap("FinalSnapshotRecheck (a new branch log entry with no new tip prevents the next deletion)")]
    [Trait("Job", "trap: FinalSnapshotRecheck (a new branch log entry with no new tip prevents the next deletion)")]
    [InlineData("before-worktree-delete")]
    [InlineData("before-local-delete")]
    public async Task ReflogBytesChangedWithoutMovingTheTip_StopTheNextDeletion(string step)
    {
        var tree = Prepared();
        var tip = Git("rev-parse", "topic");
        var log = Git("rev-parse", "--path-format=absolute", "--git-path", "logs/refs/heads/topic");
        var original = File.ReadAllText(log);
        var duplicate = File.ReadLines(log).Last() + "\n";

        var result = await ArchiveWithAsync(At(step, () => File.AppendAllText(log, duplicate)), "worktree", tree);

        Assert.Equal(tip, Ref("refs/heads/topic"));
        Assert.Equal(original + duplicate, File.ReadAllText(log));
        Assert.Equal(step == "before-worktree-delete", Directory.Exists(tree));
        Assert.Single(ArchiveIds());
        result.AssertExitCode(2);
    }

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md dydo archive (the index alone, or the per-worktree history alone, changed before deletion retains every target)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (the index alone, or the per-worktree history alone, changed before deletion retains every target)")]
    [InlineData("index version only")]
    [InlineData("a new per-worktree ref")]
    public async Task OneSourceRecordChangedBeforeDeletion_RetainsTheTargets(string change)
    {
        var tree = Prepared();
        var status = GitIn(tree, "status", "--porcelain=v1", "--ignored");

        var result = await ArchiveWithAsync(At("before-delete", () =>
        {
            if (change == "index version only")
                GitIn(tree, "update-index", "--index-version", "4");
            else
                GitIn(tree, "update-ref", "refs/worktree/late", GitIn(tree, "rev-parse", "HEAD"));
        }), "worktree", tree);

        Assert.True(result.ExitCode == 2, $"exit {result.ExitCode}\n{result.Stdout}{result.Stderr}");
        Assert.Contains(change == "index version only" ? "Source index changed" : "per-worktree history changed", result.Stdout + result.Stderr);
        AssertTargetsKept(tree, status);
    }

    [SkippableFact]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md dydo archive (a worktree that becomes busy before its removal is retained, with the branch)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (a worktree that becomes busy before its removal is retained, with the branch)")]
    public async Task AWorktreeThatBecomesBusy_IsRetained()
    {
        var tree = Prepared();
        var status = GitIn(tree, "status", "--porcelain=v1", "--ignored");
        var busy = false;
        var dependencies = At("before-worktree-delete", () => busy = true);
        dependencies.FindUse = _ => busy ? "a process that started using it" : null;

        var result = await ArchiveWithAsync(dependencies, "worktree", tree);

        Assert.True(busy, "the run never reached the worktree's removal");
        Assert.True(result.ExitCode == 2, $"exit {result.ExitCode}\n{result.Stdout}{result.Stderr}");
        AssertTargetsKept(tree, status);
    }

    [SkippableFact]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md dydo archive (a branch checked out before its deletion is retained)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (a branch checked out before its deletion is retained)")]
    public async Task ABranchCheckedOutBeforeItsDeletion_IsRetained()
    {
        var tip = Branch("topic");
        var elsewhere = Path.Combine(Host.Scratch, "trees", "late");

        var result = await ArchiveWithAsync(At("before-local-delete", () => Git("worktree", "add", "-q", elsewhere, "topic")), "branch", "topic");

        Assert.True(result.ExitCode == 2, $"exit {result.ExitCode}\n{result.Stdout}{result.Stderr}");
        Assert.Contains("checked out", result.Stdout + result.Stderr);
        Assert.Equal(tip, Ref("refs/heads/topic"));
        Assert.Single(ArchiveIds());
    }

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Trap("the old ChangedRestoreInputs row (a shared input changed after the restore's own checks refuses before any ref, and is not rewritten)")]
    [Trait("Job", "trap: DYD-1133, the old ChangedRestoreInputs row (a shared input changed after the restore's own checks refuses before any ref, and is not rewritten)")]
    [InlineData("exclude")]
    [InlineData("attributes")]
    public async Task ACommonInputChangedDuringTheRestore_RefusesBeforeAnyRef(string input)
    {
        var tree = Prepared();
        (await DydoAsync("archive", "worktree", tree)).AssertSuccess();
        var id = ArchiveIds().Single();
        var file = input == "exclude" ? Exclude : Attributes;

        var result = await ArchiveWithAsync(At("before-restore", () => File.AppendAllText(file, "# changed proof input\n")), "restore", id);

        Assert.True(result.ExitCode == 2, $"exit {result.ExitCode}\n{result.Stdout}{result.Stderr}");
        Assert.Contains("proof inputs changed", result.Stdout + result.Stderr);
        Assert.Null(Ref("refs/heads/topic"));
        Assert.False(Directory.Exists(tree), "the refused restore rebuilt the worktree");
        Assert.Equal("", Git("for-each-ref", $"refs/dydo-restored/{id}/"));
        Assert.EndsWith("# changed proof input\n", File.ReadAllText(file));
        Assert.Equal([id], ArchiveIds());
    }

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("a competing archive or restore in a different checkout sharing the same store must wait for the holder to finish")]
    [Trait("Job", "contract: DYD-1029 (a competing archive or restore in a different checkout sharing the same store must wait for the holder to finish)")]
    [InlineData("before-delete")]
    [InlineData("before-restore")]
    public async Task ACompetingOperation_WhileAnotherHoldsTheStore_ChangesNothing(string step)
    {
        Branch("topic");
        var other = Branch("other");
        var peer = Worktree("peer");
        Assert.Equal(Path.Combine(TestDir, ".git"), GitIn(peer, "rev-parse", "--path-format=absolute", "--git-common-dir"));
        string? id = null;
        if (step == "before-restore")
        {
            (await DydoAsync("archive", "branch", "topic")).AssertSuccess();
            id = ArchiveIds().Single();
        }
        int? competing = null;
        string? before = null, after = null;

        var result = await ArchiveWithAsync(At(step, () =>
        {
            before = State();
            competing = CliParsing.Parse(ArchiveCommand.Create(peer, new SafeDeleteDependencies(), new StringWriter()),
                id == null ? ["branch", "other"] : ["restore", id, "--branch", "second"]).Invoke();
            after = State();
        }), id == null ? ["branch", "topic"] : ["restore", id]);

        result.AssertSuccess();
        Assert.Equal(2, competing);
        Assert.Equal(before, after);
        Assert.Equal(other, Ref("refs/heads/other"));
        Assert.Single(ArchiveIds());

        if (id == null)
            (await DydoInAsync(peer, "archive", "branch", "other")).AssertSuccess();
        else
            (await DydoInAsync(peer, "archive", "restore", id, "--branch", "second")).AssertSuccess();
    }

    private string Prepared(bool exclude = true, bool attributes = true)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Exclude)!);
        if (exclude)
            File.WriteAllText(Exclude, "local-only.log\n");
        if (attributes)
            File.WriteAllText(Attributes, "*.txt text eol=lf\n");
        var tree = Worktree("topic");
        File.WriteAllText(Path.Combine(tree, "local-only.log"), "ignored by the shared exclude\n");
        return tree;
    }

    private static SafeDeleteDependencies At(string step, Action change)
    {
        var done = false;
        return new SafeDeleteDependencies
        {
            Checkpoint = name =>
            {
                if (name != step || done)
                    return;
                done = true;
                change();
            },
        };
    }

    private void AssertTargetsKept(string tree, string status)
    {
        Assert.NotNull(Ref("refs/heads/topic"));
        Assert.True(Directory.Exists(tree), "the worktree is gone");
        Assert.Equal(status, GitIn(tree, "status", "--porcelain=v1", "--ignored"));
    }
}

namespace DynaDocs.Tests.Integration.Archive;

using DynaDocs.Commands;
using DynaDocs.Services;

/// <summary>
/// Inputs that change after the run's first look (dydo archive in dydo/reference/dydo-commands-worktrees.md:
/// the independent proof before publishing or deleting, every target rechecked before each destructive step;
/// archive restore re-reading its repository inputs; DYD-1029's serialized operations on one common
/// repository). Each row changes one input at one named step, where only the rule it names can catch it:
/// the repository's shared exclude and attributes with the status unchanged, the archive's own payload after
/// it was verified, the index or the per-worktree history alone, a target that became busy or checked out.
/// </summary>
[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ArchiveLateInputTests : ArchiveCaseBase
{
    private string Exclude => Path.Combine(TestDir, ".git", "info", "exclude");

    private string Attributes => Path.Combine(TestDir, ".git", "info", "attributes");

    [Theory]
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

    [Fact]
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

    [Theory]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (the archive's own bytes damaged after it was verified, before deletion, retain every target)")]
    [InlineData("git-inputs", "before-proof")]
    [InlineData("git-inputs", "before-delete")]
    [InlineData("files", "before-delete")]
    [InlineData("commits.bundle", "before-delete")]
    public async Task ArchiveBytesDamagedAfterVerification_RetainTheTargets(string payload, string step)
    {
        var tree = Prepared();
        var status = GitIn(tree, "status", "--porcelain=v1", "--ignored");

        var result = await ArchiveWithAsync(At(step, () =>
        {
            var entry = Directory.EnumerateDirectories(ArchiveRoot).Single();
            var target = Path.Combine(entry, payload);
            var file = File.Exists(target) ? target : Directory.EnumerateFiles(target, "*", SearchOption.AllDirectories).Order().First();
            File.AppendAllText(file, "# damaged after verification\n");
        }), "worktree", tree);

        Assert.True(result.ExitCode == 2, $"exit {result.ExitCode}\n{result.Stdout}{result.Stderr}");
        AssertTargetsKept(tree, status);
    }

    [Theory]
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

    [Fact]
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

    [Fact]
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

    [Theory]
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

    [Theory]
    [Trait("Job", "contract: DYD-1029 (operations on one common repository are serialized: a competing archive or restore while another holds the store changes nothing)")]
    [InlineData("before-delete")]
    [InlineData("before-restore")]
    public async Task ACompetingOperation_WhileAnotherHoldsTheStore_ChangesNothing(string step)
    {
        Branch("topic");
        var other = Branch("other");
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
            before = Targets();
            competing = CliParsing.Parse(ArchiveCommand.Create(TestDir, new SafeDeleteDependencies(), new StringWriter()),
                id == null ? ["branch", "other"] : ["restore", id]).Invoke();
            after = Targets();
        }), id == null ? ["branch", "topic"] : ["restore", id]);

        result.AssertSuccess();
        Assert.Equal(2, competing);
        Assert.Equal(before, after);
        Assert.Equal(other, Ref("refs/heads/other"));
        Assert.Single(ArchiveIds());
    }

    // A worktree on topic with an ignored file the shared exclude names and a text file the shared attributes govern.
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

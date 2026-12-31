namespace DynaDocs.Tests.Machine.Clean;

using System.Diagnostics;
using System.Runtime.InteropServices;
using DynaDocs.Commands;
using DynaDocs.Services;
using Dytest.TestTags;
using Microsoft.Win32.SafeHandles;
using static CleanCase;

[Collection("Integration")]
public sealed class CleanRetentionTests : IDisposable
{
    private readonly CleanCase _case = new();

    public void Dispose() => _case.Dispose();

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive, every run prunes archive entries older than 90 days")]
    [InlineData(100, true, false)]
    [InlineData(91, true, false)]
    [InlineData(89, false, false)]
    [InlineData(10, false, false)]
    [InlineData(91, true, true)]
    [InlineData(89, false, true)]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive, every run prunes archive entries older than 90 days")]
    public void ARun_PrunesEntriesOlderThanNinetyDays(int daysOld, bool pruned, bool former)
    {
        var entry = _case.MakeArchiveEntry(DateTime.UtcNow.AddDays(-daysOld), "entry", 10, former);

        var (code, stdout, _) = _case.Clean("--all");

        Assert.Equal(0, code);
        Assert.Equal(!pruned, Directory.Exists(entry));
        Assert.Equal(pruned, stdout.Contains($"pruned archive entry {Path.GetFileName(entry)} ", StringComparison.Ordinal));
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive, no entry goes for its size, however far the archive is past clean.archiveSizeCapMb")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive, no entry goes for its size, however far the archive is past clean.archiveSizeCapMb; DYD-3831")]
    public void ARun_RemovesNoEntryForItsSize()
    {
        Cap(1);
        var entries = Enumerable.Range(1, 3).Select(days => _case.MakeArchiveEntry(DateTime.UtcNow.AddDays(-days), "e", 600_000)).Order(StringComparer.Ordinal).ToList();

        var (code, stdout, _) = _case.Clean("--all");

        Assert.Equal(0, code);
        Assert.Equal(entries, _case.ArchiveEntries());
        Assert.DoesNotContain("pruned", stdout);
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("configuration.md clean, the archive takes work until it holds clean.archiveSizeCapMb, default 1024 MB, to the byte")]
    [InlineData(1023, 0, false)]
    [InlineData(null, 0, true)]
    [InlineData(null, 1, false)]
    [InlineData(1025, 1, true)]
    [Trait("Job", "contract: configuration.md clean, the archive takes work until it holds clean.archiveSizeCapMb, default 1024 MB, to the byte")]
    public void TheDefaultArchiveCap_IsExactly1024MiB(int? capMb, int over, bool fits)
    {
        if (capMb.HasValue)
            Cap(capMb.Value);
        var entry = _case.MakeArchiveEntry(DateTime.UtcNow.AddDays(-1), "large", 0);
        using (var file = File.OpenWrite(Path.Combine(entry, "tracked.patch")))
        {
            const uint fsctlSetSparse = 0x900C4;
            if (OperatingSystem.IsWindows() && !DeviceIoControl(file.SafeFileHandle, fsctlSetSparse, 0, 0, 0, 0, out _, 0))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
            file.SetLength(1024L * 1024 * 1024 - 1 + over);
        }
        var tree = _case.AddWorktree("feature");
        Write(tree, "one-byte.txt", "x");

        var (code, stdout, _) = _case.Clean(tree);

        Assert.True(code == (fits ? 0 : 2), stdout);
        Assert.Equal(!fits, Directory.Exists(tree));
        Assert.True(Directory.Exists(entry));
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(SafeFileHandle file, uint code, nint input, uint inputSize,
        nint output, uint outputSize, out uint bytesReturned, nint overlapped);

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("one entry past the size cap pushed out every other copy and then went itself; the worktree stays instead, and its line says what is large and how to go on")]
    [Trait("Job", "trap: DYD-3831 one entry past the size cap pushed out every other copy and then went itself; the worktree stays instead, and its line says what is large and how to go on")]
    public void AWorktreeWhoseWorkWouldPassTheCap_Stays_AndTheRestOfTheRunGoesOn()
    {
        Cap(1);
        var old = _case.MakeArchiveEntry(DateTime.UtcNow.AddDays(-3), "old", 10);
        var big = _case.AddWorktree("big");
        WriteBytes(big, "weights.bin", new byte[2 * 1024 * 1024]);
        Write(big, "notes.txt", "only here\n");
        var small = _case.AddWorktree("small");
        Write(small, "notes.txt", "only here\n");
        var clean = _case.AddWorktree("clean");

        var dry = _case.Clean("--dry-run", big, small, clean);
        var real = _case.Clean(big, small, clean);

        Assert.Equal((2, 2), (dry.Code, real.Code));
        Assert.All(new[] { dry.Stdout, real.Stdout }, stdout =>
        {
            var line = LineFor(stdout, big);
            Assert.StartsWith($"skipped {big}: its uncommitted work takes 2.0 MB, and the archive already holds 0.0 MB of the 1.0 MB that clean.archiveSizeCapMb allows", line);
            Assert.Contains("weights.bin 2.0 MB", line);
            Assert.Contains("raise clean.archiveSizeCapMb in dydo.json", line);
            Assert.Contains("Commit or move", line);
            Assert.Contains("30 days", line);
            Assert.Contains("delete the branch on the remote", line);
            Assert.DoesNotContain("dydo archive worktree", line);
            Assert.EndsWith("branch big kept (worktree not removed)", line);
        });
        Assert.Equal((true, false, false), (Directory.Exists(big), Directory.Exists(small), Directory.Exists(clean)));
        Assert.True(Directory.Exists(old));
        Assert.Equal(2, _case.ArchiveEntries().Count);

        Cap(4);
        Assert.Equal(0, _case.Clean(big).Code);
        Assert.Equal(3, _case.ArchiveEntries().Count);
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("a dry run counts what the worktrees before this one would add, so it skips the same one as the real run")]
    [Trait("Job", "contract: DYD-3831 a dry run counts what the worktrees before this one would add, so it skips the same one as the real run")]
    public void ADryRun_CountsWhatItWouldHaveArchived()
    {
        Cap(1);
        var trees = new[] { "one", "two" }.Select(name => _case.AddWorktree(name)).ToList();
        foreach (var tree in trees)
            WriteBytes(tree, "half.bin", new byte[600 * 1024]);

        var dry = _case.Clean(["--dry-run", .. trees]);
        var real = _case.Clean([.. trees]);

        Assert.All(new[] { dry.Stdout, real.Stdout }, stdout => Assert.StartsWith("skipped", LineFor(stdout, trees[1])));
        Assert.Equal((false, true), (Directory.Exists(trees[0]), Directory.Exists(trees[1])));
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("the finished copy is measured too, before it becomes an entry; past the cap nothing is archived and nothing is removed")]
    [Trait("Job", "contract: DYD-3831 the finished copy is measured too, before it becomes an entry; past the cap nothing is archived and nothing is removed")]
    public void ACopyThatTurnsOutLarger_IsNotKept_AndTheWorktreeStays()
    {
        Cap(1);
        var tree = _case.AddWorktree("feature");
        var bytes = new byte[2 * 1024 * 1024];
        new Random(1).NextBytes(bytes);
        WriteBytes(tree, "large.bin", bytes);
        Commit(tree, "large");
        File.Delete(Path.Combine(tree, "large.bin"));

        var (code, stdout, stderr) = _case.Clean(tree);

        Assert.Equal(2, code);
        Assert.StartsWith($"failed {tree}: archiving its work failed, so nothing was removed: its uncommitted work takes 2.", LineFor(stdout, tree));
        Assert.DoesNotContain("Archive:", stderr);
        Assert.DoesNotContain("Restore:", stderr);
        Assert.True(Directory.Exists(tree));
        Assert.Empty(Directory.Exists(_case.ArchiveRoot) ? Directory.GetFileSystemEntries(_case.ArchiveRoot) : []);
        Assert.Empty(Git(_case.Main, "for-each-ref", "refs/dydo-archive").Text);
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("commits take no room in the archive's folder, so a full archive does not keep a worktree that has nothing but commits to archive")]
    [Trait("Job", "contract: DYD-3831 commits take no room in the archive's folder, so a full archive does not keep a worktree that has nothing but commits to archive")]
    public void AFullArchive_StillTakesCommits()
    {
        Cap(1);
        _case.MakeArchiveEntry(DateTime.UtcNow.AddDays(-3), "full", 2 * 1024 * 1024);
        var tree = Path.Combine(_case.Root, "loose");
        Git(_case.Main, "worktree", "add", "-q", "--detach", tree);
        CommitFile(tree, "only.txt", "only here\n");

        var (code, stdout, _) = _case.Clean(tree);

        Assert.True(code == 0, stdout);
        Assert.Equal(2, _case.ArchiveEntries().Count);
    }

    private void Cap(int megabytes) =>
        File.WriteAllText(Path.Combine(_case.Main, "dydo.json"), $$"""{ "clean": { "archiveSizeCapMb": {{megabytes}} } }""");

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive list, an entry that cannot be read is named and the exit code is 2")]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive list, an entry that cannot be read is named and the exit code is 2; DYD-3836")]
    public void AnUnreadableEntry_IsListed_WithExitTwo(bool former)
    {
        var entry = _case.MakeArchiveEntry(DateTime.UtcNow.AddDays(-1), "broken", 10, former);

        var (code, stdout, _) = DydoCli.Run("archive", "list");

        Assert.Equal(2, code);
        Assert.Contains(Path.GetFileName(entry), stdout);
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-archive-clean.md dydo archive clean, --dry-run and dydo archive list prune nothing; the list names the entries")]
    [InlineData("--dry-run")]
    [InlineData("list")]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean, --dry-run and dydo archive list prune nothing; the list names the entries")]
    public void ADryRunOrAListing_PrunesNothing(string option)
    {
        var old = _case.MakeArchiveEntry(DateTime.UtcNow.AddDays(-100), "old", 10);
        var recent = _case.MakeArchiveEntry(DateTime.UtcNow.AddDays(-1), "recent", 10);
        foreach (var entry in new[] { old, recent })
            Write(entry, "manifest.json", $$"""{ "worktree": "/gone", "head": "{{_case.Tip("HEAD")}}", "archivedUtc": "2026-12-01T10:00:00Z", "files": [] }""");
        _case.AddWorktree("feature");

        var (code, stdout, _) = option == "list" ? DydoCli.Run("archive", "list") : _case.Clean(option, "feature");

        Assert.Equal(0, code);
        Assert.Equal([old, recent], _case.ArchiveEntries());
        if (option == "list")
            Assert.All(new[] { old, recent }, entry => Assert.Contains(Path.GetFileName(entry), stdout));
        else
            Assert.Contains($"would prune archive entry {Path.GetFileName(old)} ", stdout);
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("configuration.md clean, dydo archive clean refuses to run, exit 2, when clean.archiveSizeCapMb is not a positive whole number")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("\"1024\"")]
    [Trait("Job", "contract: configuration.md clean, dydo archive clean refuses to run, exit 2, when clean.archiveSizeCapMb is not a positive whole number")]
    public void ACapThatIsNotAPositiveWholeNumber_StopsTheRun(string cap)
    {
        File.WriteAllText(Path.Combine(_case.Main, "dydo.json"), $$"""{ "clean": { "archiveSizeCapMb": {{cap}} } }""");
        var old = _case.MakeArchiveEntry(DateTime.UtcNow.AddDays(-100), "old", 10);
        var tree = _case.AddWorktree("feature");

        var (code, stdout, _) = _case.Clean("feature");

        Assert.Equal(2, code);
        Assert.Equal("", stdout);
        Assert.True(Directory.Exists(tree) && Directory.Exists(old));
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a dry run removed or pruned; it prints the same lines and warning with would, and changes nothing")]
    [Trait("Job", "trap: DYD-362 a dry run removed or pruned; it prints the same lines and warning with would, and changes nothing")]
    public void ADryRun_SaysWhatItWouldDo_AndChangesNothing()
    {
        var tree = _case.AddWorktree("feature");
        Write(tree, "notes.txt", "draft\n");
        var old = _case.MakeArchiveEntry(DateTime.UtcNow.AddDays(-100), "old", 10);
        var worktrees = Git(_case.Main, "worktree", "list", "--porcelain").Text;

        var (code, stdout, stderr) = _case.Clean("--all", "--dry-run");

        Assert.Equal(0, code);
        Assert.StartsWith($"would archive and remove {tree} -> ", LineFor(stdout, tree));
        Assert.StartsWith($"WARNING: {tree} holds uncommitted work; dydo archive clean would archive it", stderr);
        Assert.Contains("notes.txt", stderr);
        Assert.Equal("draft\n", File.ReadAllText(Path.Combine(tree, "notes.txt")));
        Assert.True(_case.HasBranch("feature"));
        Assert.Equal([old], _case.ArchiveEntries());
        Assert.Equal(worktrees, Git(_case.Main, "worktree", "list", "--porcelain").Text);
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-archive-clean.md --dry-run runs no busy check and each line says so")]
    [Trait("Job", "contract: dydo-commands-archive-clean.md --dry-run runs no busy check and each line says so")]
    public void ADryRun_RunsNoBusyCheck_AndSaysSo()
    {
        var tree = _case.AddWorktree("feature");
        using var user = Process.Start(new ProcessStartInfo("git", "hash-object --stdin")
        {
            WorkingDirectory = tree,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
        })!;
        try
        {
            var (code, stdout, _) = _case.Clean("--dry-run", "feature");

            Assert.Equal(0, code);
            var line = LineFor(stdout, tree);
            Assert.StartsWith($"would remove {tree}; ", line);
            Assert.EndsWith("; busy check not run in a dry run", line);
        }
        finally
        {
            user.StandardInput.Close();
            user.WaitForExit();
        }
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a busy probe that could not move the tree back stranded it; that tree fails naming where it is, is locked against prune, and the run goes on")]
    [Trait("Job", "trap: DYD-362 a busy probe that could not move the tree back stranded it; that tree fails naming where it is, is locked against prune, and the run goes on")]
    public void ABusyProbeThatCannotMoveTheTreeBack_FailsThatTree_LocksIt_AndTheRunGoesOn()
    {
        var stranded = _case.AddWorktree("stranded");
        var other = _case.AddWorktree("other");
        void MoveBackFails(string from, string to)
        {
            if (to == stranded)
                throw new IOException("the folder is held");
            Directory.Move(from, to);
        }

        var (code, stdout, _) = CleanWithProbe(path => path == stranded ? WorktreeProcessProbe.RenameProbe(path, MoveBackFails, TimeSpan.Zero) : null,
            "stranded", "other");

        Assert.Equal(2, code);
        var probe = Assert.Single(Directory.GetDirectories(Path.GetDirectoryName(stranded)!, "stranded.dydo-clean-probe-*"));
        Assert.StartsWith($"failed {stranded}: ", LineFor(stdout, stranded + ":"));
        Assert.Contains($"Move-Item -LiteralPath '{probe}' -Destination '{stranded}'", LineFor(stdout, stranded + ":"));
        Assert.False(Directory.Exists(other));
        Assert.Contains("branch refs/heads/stranded\nlocked", Git(_case.Main, "worktree", "list", "--porcelain").Text.ReplaceLineEndings("\n"));
        Assert.True(File.Exists(Path.Combine(probe, "readme.md")));
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a move back that failed once stranded the tree; the probe retries it, and the tree, back in place and not busy, is removed")]
    [Trait("Job", "trap: DYD-362 a move back that failed once stranded the tree; the probe retries it, and the tree, back in place and not busy, is removed")]
    public void ABusyProbeWhoseMoveBackFailsOnce_RetriesIt_AndTheTreeIsRemoved()
    {
        var tree = _case.AddWorktree("feature");
        var failures = 0;
        void MoveBackFailsOnce(string from, string to)
        {
            if (to == tree && failures++ == 0)
                throw new IOException("held for a moment");
            Directory.Move(from, to);
        }

        var (code, stdout, _) = CleanWithProbe(path => WorktreeProcessProbe.RenameProbe(path, MoveBackFailsOnce, TimeSpan.Zero), "feature");

        Assert.Equal(2, failures);
        Assert.Equal(0, code);
        Assert.StartsWith($"removed {tree}; ", LineFor(stdout, tree));
        Assert.False(Directory.Exists(tree));
        Assert.Empty(Directory.GetDirectories(Path.GetDirectoryName(tree)!, "feature.dydo-clean-probe-*"));
    }

    private (int Code, string Stdout, string Stderr) CleanWithProbe(Func<string, string?> probe, params string[] targets) =>
        ConsoleCapture.All(() => CliParsing.Parse(
            ArchiveCommand.Create(_case.Main, new SafeDeleteDependencies { FindUse = probe }, Console.Out), ["clean", .. targets]).Invoke());
}

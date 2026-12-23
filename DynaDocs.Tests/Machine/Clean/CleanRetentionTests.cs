namespace DynaDocs.Tests.Machine.Clean;

using System.Diagnostics;
using System.Runtime.InteropServices;
using DynaDocs.Commands;
using DynaDocs.Services;
using Microsoft.Win32.SafeHandles;
using static CleanCase;

/// <summary>
/// The archive's retention, listing and size cap, and what a dry run leaves alone
/// (dydo-commands-worktrees.md, dydo archive, retention; dydo-commands-archive-clean.md, --dry-run, Busy worktrees; configuration.md, clean).
/// </summary>
[Collection("Integration")]
public sealed class CleanRetentionTests : IDisposable
{
    private readonly CleanCase _case = new();

    public void Dispose() => _case.Dispose();

    [Theory]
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
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive, then the oldest entries until the archive fits clean.archiveSizeCapMb from the nearest dydo.json")]
    public void ARun_PrunesTheOldestEntriesPastTheSizeCap()
    {
        File.WriteAllText(Path.Combine(_case.Main, "dydo.json"), """{ "clean": { "archiveSizeCapMb": 1 } }""");
        var oldest = _case.MakeArchiveEntry(DateTime.UtcNow.AddDays(-3), "a", 400_000);
        var middle = _case.MakeArchiveEntry(DateTime.UtcNow.AddDays(-2), "b", 400_000);
        var newest = _case.MakeArchiveEntry(DateTime.UtcNow.AddDays(-1), "c", 400_000);

        var (code, _, _) = _case.Clean("--all");

        Assert.Equal(0, code);
        Assert.Equal([middle, newest], _case.ArchiveEntries());
        Assert.False(Directory.Exists(oldest));
    }

    [Theory]
    [InlineData(1023, 0)]
    [InlineData(null, 1)]
    [InlineData(1025, 2)]
    [Trait("Job", "contract: dydo-commands-worktrees.md and configuration.md dydo archive clean, prune oldest first until the archive fits clean.archiveSizeCapMb, default 1024 MB")]
    public void TheDefaultArchiveCap_IsExactly1024MiB(int? capMb, int entriesKept)
    {
        if (capMb.HasValue)
            File.WriteAllText(Path.Combine(_case.Main, "dydo.json"), $$"""{ "clean": { "archiveSizeCapMb": {{capMb}} } }""");
        var older = _case.MakeArchiveEntry(DateTime.UtcNow.AddDays(-2), "older", 1);
        var newer = _case.MakeArchiveEntry(DateTime.UtcNow.AddDays(-1), "newer", 0);
        using (var file = File.OpenWrite(Path.Combine(newer, "tracked.patch")))
        {
            const uint fsctlSetSparse = 0x900C4;
            if (OperatingSystem.IsWindows() && !DeviceIoControl(file.SafeFileHandle, fsctlSetSparse, 0, 0, 0, 0, out _, 0))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
            file.SetLength(1024L * 1024 * 1024);
        }

        var (code, _, _) = _case.Clean("--all");

        Assert.Equal(0, code);
        Assert.Equal(new[] { older, newer }.TakeLast(entriesKept), _case.ArchiveEntries());
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(SafeFileHandle file, uint code, nint input, uint inputSize,
        nint output, uint outputSize, out uint bytesReturned, nint overlapped);

    [Fact]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive, entries written by the same run are never pruned, even past the cap")]
    public void TheEntryARunWrites_IsNeverPrunedByThatRun()
    {
        File.WriteAllText(Path.Combine(_case.Main, "dydo.json"), """{ "clean": { "archiveSizeCapMb": 1 } }""");
        var older = _case.MakeArchiveEntry(DateTime.UtcNow.AddDays(-1), "older", 10);
        var tree = _case.AddWorktree("feature");
        WriteBytes(tree, "big.bin", new byte[2 * 1024 * 1024]);

        var (code, _, _) = _case.Clean("feature");

        Assert.Equal(0, code);
        var written = Assert.Single(_case.ArchiveEntries());
        Assert.NotEqual(older, written);
        Assert.Equal(2 * 1024 * 1024, new FileInfo(Path.Combine(written, "untracked", "big.bin")).Length);
    }

    [Fact]
    [Trait("Job", "trap: DYD-3831 the size cap deleted copies made seconds earlier; an entry younger than a day stays, and what a new entry will push out is named before it does")]
    public void TheSizeCap_LeavesEntriesOfTheLastDay_AndNamesWhatANewEntryPushesOut()
    {
        File.WriteAllText(Path.Combine(_case.Main, "dydo.json"), """{ "clean": { "archiveSizeCapMb": 1 } }""");
        var old = _case.MakeArchiveEntry(DateTime.UtcNow.AddDays(-2), "old", 10);
        var fresh = _case.MakeArchiveEntry(DateTime.UtcNow.AddHours(-1), "fresh", 10);
        var tree = _case.AddWorktree("feature");
        WriteBytes(tree, "big.bin", new byte[2 * 1024 * 1024]);

        var dry = _case.Clean("--dry-run", "feature");
        var real = _case.Clean("feature");
        var after = _case.Clean("--all");

        Assert.Equal((0, 0, 0), (dry.Code, real.Code, after.Code));
        Assert.All(new[] { dry.Stderr, real.Stderr }, warning => Assert.Contains($"PUSHES OUT {Path.GetFileName(old)} ", warning));
        Assert.Contains($"would prune archive entry {Path.GetFileName(old)} ", dry.Stdout);
        Assert.False(Directory.Exists(old));
        Assert.True(Directory.Exists(fresh));
        Assert.Equal(2, _case.ArchiveEntries().Count);
    }

    [Theory]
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

    // A process on Windows holds the folder, so the rename probe cannot move it back. That input
    // exists only on Windows; the probe's move is the one seam this rebuild keeps.
    [Fact]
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

    // An indexer or a virus scanner can hold the folder for a moment: the first move back fails, the retry succeeds.
    [Fact]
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

        Assert.Equal(2, failures); // one failed move back, then the retry
        Assert.Equal(0, code);
        Assert.StartsWith($"removed {tree}; ", LineFor(stdout, tree));
        Assert.False(Directory.Exists(tree));
        Assert.Empty(Directory.GetDirectories(Path.GetDirectoryName(tree)!, "feature.dydo-clean-probe-*"));
    }

    private (int Code, string Stdout, string Stderr) CleanWithProbe(Func<string, string?> probe, params string[] targets) =>
        ConsoleCapture.All(() => CliParsing.Parse(
            ArchiveCommand.Create(_case.Main, new SafeDeleteDependencies { FindUse = probe }, Console.Out), ["clean", .. targets]).Invoke());
}

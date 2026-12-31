namespace DynaDocs.Tests.Integration.Archive;

using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DynaDocs.Services;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class ArchiveRetentionTests : ArchiveCaseBase
{
    private static readonly DateTimeOffset Created = new(2026, 2, 14, 23, 30, 0, TimeSpan.FromHours(-5));

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (explicit UTC creation and expiry 30 calendar days apart, listed)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (explicit UTC creation and expiry 30 calendar days apart, listed)")]
    public async Task Entry_ExpiresThirtyCalendarDaysAfterItsUtcCreation()
    {
        Branch("topic");
        (await ArchiveAtAsync(Created, "topic")).AssertSuccess();

        var list = await DydoAsync("archive", "list");

        list.AssertSuccess();
        var instants = Regex.Matches(list.Stdout, @"\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d(?:\.\d+)?(?:Z|[+-]\d\d:\d\d)")
            .Select(m => DateTimeOffset.Parse(m.Value, CultureInfo.InvariantCulture)).ToList();
        Assert.All(instants, instant => Assert.Equal(TimeSpan.Zero, instant.Offset));
        Assert.Contains(Created.ToUniversalTime(), instants);
        Assert.Contains(Created.ToUniversalTime().AddDays(30), instants);
        Assert.Contains(ArchiveIds().Single(), list.Stdout);
    }

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (only real archive runs purge, only complete entries strictly past expiry; list, restore, help, dry-run and refusals never purge)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (only real archive runs purge, only complete entries strictly past expiry; list, restore, help, dry-run and refusals never purge)")]
    public async Task OnlyARealArchiveRun_PurgesAnEntry_AndOnlyStrictlyPastItsExpiry()
    {
        Branch("old");
        (await ArchiveAtAsync(Created, "old")).AssertSuccess();
        var old = ArchiveIds().Single();
        Branch("kept");
        Branch("probe");

        (await DydoAsync("archive", "list")).AssertSuccess();
        (await DydoAsync("archive", "--help")).AssertSuccess();
        (await DydoAsync("archive", "branch", "probe", "--dry-run")).AssertSuccess();
        (await DydoAsync("archive", "branch", "bad..name")).AssertExitCode(2);
        (await DydoAsync("archive", "restore", old)).AssertSuccess();
        Assert.Equal([old], ArchiveIds());

        var expiry = Created.ToUniversalTime().AddDays(30);
        (await ArchiveAtAsync(expiry, "kept")).AssertSuccess();
        Assert.Contains(old, ArchiveIds());

        var purge = await ArchiveAtAsync(expiry.AddTicks(1), "probe");

        purge.AssertSuccess();
        Assert.DoesNotContain(old, ArchiveIds());
        Assert.Equal(2, ArchiveIds().Count);
    }

    [SkippableFact]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Trap("archive branch and archive worktree purged first, so a run that then refused had already removed entries")]
    [Trait("Job", "trap: DYD-3831 archive branch and archive worktree purged first, so a run that then refused had already removed entries")]
    public async Task ARunThatRefusesLate_PurgesNothing()
    {
        Branch("old");
        (await ArchiveAtAsync(Created, "old")).AssertSuccess();
        var old = ArchiveIds().Single();
        Branch("topic");

        var refused = await ArchiveWithAsync(new SafeDeleteDependencies
        {
            Now = () => Created.AddDays(31),
            Checkpoint = step => { if (step == "before-proof") throw new IOException("No space left on device"); },
        }, "branch", "topic");

        refused.AssertExitCode(2);
        Assert.Contains(old, ArchiveIds());
    }

    [SkippableFact]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md dydo archive (malformed and incomplete entries are retained, with a diagnostic, by a purging run)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (malformed and incomplete entries are retained, with a diagnostic, by a purging run)")]
    public async Task MalformedAndIncompleteEntries_SurviveAPurgingRun()
    {
        var tree = Worktree("half");
        var late = new SafeDeleteDependencies
        {
            Now = () => Created,
            Checkpoint = name => { if (name == "before-proof") File.WriteAllText(Path.Combine(tree, "late.txt"), "late\n"); },
        };
        (await ArchiveWithAsync(late, "worktree", tree)).AssertExitCode(2);
        var incomplete = Assert.Single(Directory.GetDirectories(ArchiveRoot), d => Path.GetFileName(d).StartsWith('.'));
        Branch("whole");
        (await ArchiveAtAsync(Created, "whole")).AssertSuccess();
        var malformed = Path.Combine(ArchiveRoot, "20260214T000000Z-malformed");
        Directory.Move(Path.Combine(ArchiveRoot, ArchiveIds().Single()), malformed);
        File.WriteAllText(Path.Combine(malformed, "manifest.json"), "{ not a manifest");
        Branch("trigger");

        var purge = await DydoAsync("archive", "branch", "trigger");

        purge.AssertSuccess();
        Assert.True(Directory.Exists(incomplete), "the incomplete entry was purged");
        Assert.True(Directory.Exists(malformed), "the malformed entry was purged");
        Assert.Contains("20260214T000000Z-malformed", purge.Stdout);
    }

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (a linked archive root or entry fails closed: nothing behind the link is read, listed, restored or purged)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (a linked archive root or entry fails closed: nothing behind the link is read, listed, restored or purged)")]
    [InlineData("root")]
    [InlineData("entry")]
    public async Task LinkedContainer_FailsClosed_AndNothingBehindItChanges(string linked)
    {
        Branch("topic");
        (await ArchiveAtAsync(Created, "topic")).AssertSuccess();
        var id = ArchiveIds().Single();
        var outside = Path.Combine(Host.Scratch, "outside-archive");
        var moved = linked == "root" ? ArchiveRoot : Path.Combine(ArchiveRoot, id);
        Directory.Move(moved, outside);
        Directory.CreateSymbolicLink(moved, outside);
        Branch("trigger");
        var behind = Files(outside);
        var before = Targets();

        foreach (var args in new[] { new[] { "archive", "list" }, ["archive", "restore", id] })
        {
            var result = await DydoAsync(args);
            Assert.True(result.ExitCode == 2, $"{string.Join(' ', args)} with a linked {linked}: exit {result.ExitCode}\n{result.Stdout}{result.Stderr}");
        }
        Assert.Equal(before, Targets());

        var purge = await DydoAsync("archive", "branch", "trigger");

        Assert.True(purge.ExitCode == (linked == "root" ? 2 : 0), $"archive with a linked {linked}: exit {purge.ExitCode}\n{purge.Stdout}");
        if (linked == "entry")
            Assert.Contains(id, purge.Stdout);
        Assert.NotNull(new DirectoryInfo(moved).LinkTarget);
        Assert.Equal(behind, Files(outside));
    }

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (a corrupt or empty bundle cannot restore refs and the damaged entry survives expiry)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (a corrupt or empty bundle cannot restore refs and the damaged entry survives expiry)")]
    [InlineData("corrupt")]
    [InlineData("empty")]
    public async Task DamagedBundle_FailsTheRestore_BeforeAnyRef(string damage)
    {
        Branch("topic");
        (await ArchiveAtAsync(Created, "topic")).AssertSuccess();
        var id = ArchiveIds().Single();
        var bundle = Bundles(Path.Combine(ArchiveRoot, id)).Single();
        var bytes = File.ReadAllBytes(bundle);
        if (damage == "empty")
            bytes = [];
        else
            bytes[^20] ^= 0xFF;
        File.WriteAllBytes(bundle, bytes);
        await AssertNoRestoreOrPurgeAsync(id);
        Assert.Equal(bytes, File.ReadAllBytes(bundle));
    }

    [SkippableFact]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md dydo archive (a traversal path cannot restore refs or files and the damaged entry survives expiry)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (a traversal path cannot restore refs or files and the damaged entry survives expiry)")]
    public async Task ManifestPathClimbingOutOfTheWorktree_FailsTheRestore()
    {
        var tree = Worktree("topic");
        (await ArchiveWithAsync(new SafeDeleteDependencies { Now = () => Created }, "worktree", tree)).AssertSuccess();
        var id = ArchiveIds().Single();
        var manifestPath = Path.Combine(ArchiveRoot, id, "manifest.json");
        var manifest = JsonNode.Parse(File.ReadAllText(manifestPath))!;
        var file = manifest["files"]!.AsArray().First(f => (string?)f!["kind"] == "file")!;
        file["path"] = "../escaped.txt";
        File.WriteAllText(manifestPath, manifest.ToJsonString());
        var escaped = Path.Combine(Host.Scratch, "trees", "escaped.txt");
        Assert.False(File.Exists(escaped));
        await AssertNoRestoreOrPurgeAsync(id);
        Assert.False(File.Exists(escaped), "a file was written outside the worktree");
        Assert.False(Directory.Exists(tree), "the refused restore rebuilt the worktree");
    }

    private async Task AssertNoRestoreOrPurgeAsync(string id)
    {
        var before = State();
        var restore = await DydoAsync("archive", "restore", id);

        Assert.Equal(before, State());
        restore.AssertExitCode(2);

        Branch("trigger");
        var purge = await ArchiveAtAsync(Created.AddDays(31), "trigger");

        purge.AssertSuccess();
        Assert.Contains(id, ArchiveIds());
        Assert.Contains(id, purge.Stdout);
    }

    private Task<CommandResult> ArchiveAtAsync(DateTimeOffset now, string branch) =>
        ArchiveWithAsync(new SafeDeleteDependencies { Now = () => now }, "branch", branch);

    private IEnumerable<string> Bundles(string entry)
    {
        var empty = Path.Combine(Host.Scratch, "empty-" + Guid.NewGuid().ToString("N")[..8]);
        GitIn(Host.Scratch, "init", "-q", empty);
        return Directory.EnumerateFiles(entry, "*", SearchOption.AllDirectories)
            .Where(f => new FileInfo(f).Length > 0 && GitRunner.Run(empty, "bundle", "verify", "-q", f).Ok).ToList();
    }
}

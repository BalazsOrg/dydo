namespace DynaDocs.Tests.Integration.Archive;

using System.Text.RegularExpressions;
using DynaDocs.Services;

/// <summary>
/// The free-space reserve and the dry-run estimate (dydo/reference/configuration.md, archive): the
/// remaining bytes after the archive and the independent proof scratch must be at least the larger of
/// <c>archive.reserveBytes</c> (default 5 GiB) and <c>archive.reservePercent</c> of the volume (default
/// 10); output prints both estimates, available and total bytes, both settings and the computed
/// reserve. The volume is the command's <see cref="SafeDeleteDependencies.Space"/> seam, so each floor is
/// isolated on any host: a dry run first reads the run's own estimates, then a real run sits exactly
/// at the floor, or one byte under it.
/// </summary>
[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed partial class ArchiveSpaceTests : ArchiveCaseBase
{
    private const long GiB = 1L << 30;

    [SkippableTheory]
    [Trait("Job", "contract: configuration.md archive reserve (the larger of the byte and percentage floors decides, default or configured; at the floor the archive runs, one byte under it refuses and prints the numbers)")]
    [InlineData("the default 5 GiB byte floor", null, 20 * GiB, 5 * GiB, 5 * GiB, 10)]
    [InlineData("the default 10% floor", null, 100 * GiB, 10 * GiB, 5 * GiB, 10)]
    [InlineData("a configured byte floor", """{ "archive": { "reserveBytes": 1000, "reservePercent": 0 } }""", 1024 * GiB, 1000L, 1000L, 0)]
    [InlineData("a configured percentage floor", """{ "archive": { "reserveBytes": 0, "reservePercent": 50 } }""", 1_000_000_000L, 500_000_000L, 0L, 50)]
    public async Task TheDecidingFloor_AdmitsExactlyItsReserve(string floor, string? config, long total, long reserve, long bytes, int percent)
    {
        if (config != null)
            File.WriteAllText(Path.Combine(TestDir, "dydo.json"), config);
        Branch("topic");
        var (archive, scratch) = await EstimatesAsync("branch", "topic");
        var tip = Ref("refs/heads/topic");

        var under = await RunWithSpaceAsync(archive + scratch + reserve - 1, total, "branch", "topic");

        Assert.True(under.ExitCode == 2, $"{floor}: one byte under the reserve ran: exit {under.ExitCode}\n{under.Stdout}{under.Stderr}");
        Assert.Contains($"availableBytes={archive + scratch + reserve - 1}; totalBytes={total}", under.Stdout);
        var fields = under.Stdout.Split([';', '\n'], StringSplitOptions.TrimEntries);
        Assert.Contains($"reserveBytes={bytes}", fields);
        Assert.Contains($"reservePercent={percent}", fields);
        Assert.Contains($"requiredReserveBytes={reserve}", fields);
        Assert.Contains($"archiveBytes={archive}; proofScratchBytes={scratch}", under.Stdout);
        Assert.Equal(tip, Ref("refs/heads/topic"));
        Assert.Empty(ArchiveIds());

        var at = await RunWithSpaceAsync(archive + scratch + reserve, total, "branch", "topic");

        Assert.True(at.ExitCode == 0, $"{floor}: exactly the reserve refused: exit {at.ExitCode}\n{at.Stdout}{at.Stderr}");
        Assert.Null(Ref("refs/heads/topic"));
        Assert.Single(ArchiveIds());
    }

    [SkippableTheory]
    [Trait("Job", "contract: configuration.md archive reserve (an invalid setting refuses before anything is archived, and the settings file is not rewritten)")]
    [InlineData("""{ "archive": { "reservePercent": 100.5 } }""")]
    [InlineData("""{ "archive": { "reserveBytes": 1.5 } }""")]
    [InlineData("""{ "archive": { "reserveBytes": "5368709120" } }""")]
    [InlineData("""{ "archive": { "reservePercent": -0.1 } }""")]
    [InlineData("""{ "archive": { "reserveBytes": null } }""")]
    public async Task AnInvalidReserveSetting_RefusesBeforeArchiving(string config)
    {
        var settings = Path.Combine(TestDir, "dydo.json");
        File.WriteAllText(settings, config);
        Branch("topic");
        var before = State();

        var result = await RunWithSpaceAsync(1024 * GiB, 1024 * GiB, "branch", "topic");

        Assert.True(result.ExitCode is 1 or 2, $"exit {result.ExitCode}\n{result.Stdout}{result.Stderr}");
        Assert.Equal(before, State());
        Assert.Equal(config, File.ReadAllText(settings));
        Assert.DoesNotContain("requiredReserveBytes=", result.Stdout);
    }

    [SkippableTheory]
    [Trait("Job", "contract: configuration.md archive and dydo archive --dry-run (the dry run prints both estimates and their sum, the same the space check uses, and writes nothing)")]
    [InlineData("branch")]
    [InlineData("worktree")]
    public async Task DryRun_PrintsBothEstimatesAndTheirSum(string kind)
    {
        var target = "topic";
        if (kind == "branch")
            Branch(target);
        else
            target = Worktree(target);
        var before = State();

        var result = await RunWithSpaceAsync(1024 * GiB, 1024 * GiB, kind, target, "--dry-run");

        result.AssertSuccess();
        var dry = DryRunLine().Match(result.Stdout);
        Assert.True(dry.Success, result.Stdout);
        var (archive, scratch) = (long.Parse(dry.Groups[1].Value), long.Parse(dry.Groups[2].Value));
        Assert.True(archive > 0 && scratch > 0, result.Stdout);
        Assert.Equal(archive + scratch, long.Parse(dry.Groups[3].Value));
        Assert.Contains($"archiveBytes={archive}; proofScratchBytes={scratch}; availableBytes={1024 * GiB}", result.Stdout);
        Assert.Equal(before, State());
    }

    // A dry run on a roomy volume, which prints the estimates the real run's space check will use.
    private async Task<(long Archive, long Scratch)> EstimatesAsync(params string[] target)
    {
        var dry = await RunWithSpaceAsync(1024 * GiB, 1024 * GiB, [.. target, "--dry-run"]);
        dry.AssertSuccess();
        var match = DryRunLine().Match(dry.Stdout);
        Assert.True(match.Success, dry.Stdout);
        return (long.Parse(match.Groups[1].Value), long.Parse(match.Groups[2].Value));
    }

    private Task<CommandResult> RunWithSpaceAsync(long available, long total, params string[] args) =>
        ArchiveWithAsync(new SafeDeleteDependencies { Space = _ => (available, total) }, args);

    [GeneratedRegex(@"Dry run: archiveBytes=(\d+); proofScratchBytes=(\d+); sumBytes=(\d+);")]
    private static partial Regex DryRunLine();
}

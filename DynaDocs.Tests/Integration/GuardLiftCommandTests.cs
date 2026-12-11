namespace DynaDocs.Tests.Integration;

using System.Text.Json.Nodes;
using DynaDocs.Commands;
using DynaDocs.Services;

/// <summary>
/// <c>dydo guard lift &lt;minutes&gt; [path]</c> as the user runs it (DR 075 §9, DYD-2255): what it
/// accepts and refuses, the record line it appends, what it prints, and the query DR 075 §10's
/// lint-config hook asks.
/// </summary>
[Collection("Integration")]
public sealed class GuardLiftCommandTests : IntegrationTestBase
{
    // 2026-12-08 16:30 UTC; the user's zone is UTC+1.
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 16, 30, 0, TimeSpan.Zero);

    private string Record => Path.Combine(TestDir, ".git", "dydo", "guard-lift.log");

    [Theory]
    [Trait("Job", "contract: DYD-2255 item 1, minutes must be a positive whole number; anything else is refused with a non-zero exit and no lift")]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("1.5")]
    [InlineData("ten")]
    public async Task Minutes_NotAPositiveWholeNumber_IsRefused(string minutes)
    {
        await InitRepoAsync();

        var result = await LiftAsync(minutes, "dydo.json");

        Assert.NotEqual(0, result.ExitCode);
        Assert.False(File.Exists(Record), "a refused lift writes no record");
    }

    [Fact]
    [Trait("Job", "contract: DYD-2255 item 1, the minutes are required")]
    public async Task Minutes_Missing_IsRefused()
    {
        await InitRepoAsync();

        Assert.NotEqual(0, (await LiftAsync()).ExitCode);
    }

    // {R} is the lift record.
    [Theory]
    [Trait("Job", "contract: DR 075 §9 and DYD-2255 item 2, a lift never opens off-limits: naming an off-limits path, dydo/_system/** or the lift record is refused with a non-zero exit")]
    [InlineData(".env")]
    [InlineData("dydo/_system/types.json")]
    [InlineData(".git/dydo/guard-lift.log")]
    [InlineData("{R}")]
    public async Task OffLimitsPath_IsRefused(string path)
    {
        await InitRepoAsync();

        var result = await LiftAsync("30", path.Replace("{R}", Record));

        result.AssertExitCode(2);
        Assert.Contains("off-limits", result.Stderr);
        Assert.False(File.Exists(Record), "a refused lift writes no record");
    }

    [Theory]
    [Trait("Job", "contract: DYD-2255 items 1 and 5, a lift appends one line with its normalised path, lift time and expiry in UTC, and the working directory")]
    [InlineData("dydo.json")]
    [InlineData("./src/../dydo.json")]
    [InlineData("{T}/dydo.json")]
    public async Task PathLift_AppendsOneRecordLine(string path)
    {
        await InitRepoAsync();

        (await LiftAtNowAsync("30", path.Replace("{T}", TestDir))).AssertSuccess();

        var line = Assert.Single(File.ReadAllLines(Record));
        var entry = JsonNode.Parse(line)!;
        Assert.Equal("dydo.json", (string?)entry["path"]);
        Assert.False((bool)entry["whole"]!);
        Assert.Equal("2026-12-08T16:30:00Z", (string?)entry["lifted"]);
        Assert.Equal("2026-12-08T17:00:00Z", (string?)entry["expires"]);
        Assert.Equal(TestDir, (string?)entry["cwd"]);
    }

    [Fact]
    [Trait("Job", "contract: DYD-2255 item 5, a whole lift's line carries the whole-lift marker and no path; lifts append, never replace")]
    public async Task WholeLift_AppendsAWholeMarker()
    {
        await InitRepoAsync();
        (await LiftAsync("5", "dydo.json")).AssertSuccess();

        (await LiftAsync("30")).AssertSuccess();

        var lines = File.ReadAllLines(Record);
        Assert.Equal(2, lines.Length);
        var entry = JsonNode.Parse(lines[1])!;
        Assert.True((bool)entry["whole"]!);
        Assert.Null(entry["path"]);
    }

    [Fact]
    [Trait("Job", "contract: DYD-2255 item 8 (ruling condition 2), the command prints which path is open, until when in local time and UTC, and that the lift covers every worktree")]
    public async Task PathLift_PrintsWhatOpensUntilWhenAndItsScope()
    {
        await InitRepoAsync();

        var result = await LiftAtNowAsync("30", "dydo.json");

        result.AssertSuccess();
        result.AssertStdoutContains("Open: dydo.json");
        result.AssertStdoutContains("Until: 2026-12-08 18:00:00 +01:00 local, 2026-12-08 17:00:00 UTC");
        result.AssertStdoutContains("every worktree of this repository");
        result.AssertStdoutContains("Off-limits paths stay closed");
    }

    [Fact]
    [Trait("Job", "contract: DYD-2255 item 8, a whole lift names the tier it opens")]
    public async Task WholeLift_PrintsTheTier()
    {
        await InitRepoAsync();

        var result = await LiftAsync("30");

        result.AssertSuccess();
        result.AssertStdoutContains("Open: the whole protected tier (dydo.json, ");
        result.AssertStdoutContains("dydo/files-off-limits.md");
    }

    [Fact]
    [Trait("Job", "contract: DYD-2255 item 4, outside git the record falls back under dydo/_system/.local, where agents cannot write either, and the output says it covers this checkout only")]
    public async Task OutsideGit_RecordsUnderSystemLocal()
    {
        Assert.True(GuardLift.FindGitCommonDir(TestDir) == null, "a repository encloses the temp folder; this case would lift in it");
        await InitProjectAsync("none");

        var result = await LiftAsync("30", "dydo.json");

        result.AssertSuccess();
        result.AssertStdoutContains("this checkout only");
        AssertFileExists("dydo/_system/.local/guard-lift/guard-lift.log");
        var tiers = new OffLimitsService();
        tiers.LoadPatterns(TestDir);
        Assert.NotNull(tiers.IsPathOffLimits("dydo/_system/.local/guard-lift/guard-lift.log"));
    }

    [Fact]
    [Trait("Job", "edge: outside any dydo project there is nothing to lift; the command refuses")]
    public async Task OutsideAProject_IsRefused()
    {
        Assert.NotEqual(0, (await LiftAsync("30", "dydo.json")).ExitCode);
    }

    // ---- The query DR 075 §10's lint-config hook asks ----

    [Fact]
    [Trait("Job", "contract: DR 075 §10 and DYD-2255 item 2, a path lift may name a path outside the protected tier, such as a lint config, and IsLifted answers for it until it expires")]
    public async Task PathLiftOutsideTheTier_AnswersTheLiftQuery()
    {
        await InitRepoAsync();

        var result = await LiftAtNowAsync("30", "src/.eslintrc.json");

        result.AssertSuccess();
        result.AssertStdoutContains("not in the protected tier");
        var lift = Lift();
        Assert.True(lift.IsLifted("src/.eslintrc.json", Now.AddMinutes(29)));
        Assert.True(lift.IsLifted(Path.Combine(TestDir, "src", ".eslintrc.json"), Now.AddMinutes(29)));
        Assert.False(lift.IsLifted("src/.eslintrc.json", Now.AddMinutes(30)));
        Assert.False(lift.IsLifted("src/other.json", Now.AddMinutes(1)));
    }

    // A user in a subfolder still names paths from the project root.
    [Fact]
    [Trait("Job", "edge: a lift path that leaves the project through '..' is kept absolute, so the guard's absolute path for it matches")]
    public async Task PathLiftLeavingTheProject_AnswersForItsAbsolutePath()
    {
        await InitRepoAsync();
        Directory.CreateDirectory(Path.Combine(TestDir, "src"));
        Environment.CurrentDirectory = Path.Combine(TestDir, "src");
        var outside = Path.Combine(Path.GetDirectoryName(TestDir)!, Path.GetFileName(TestDir) + "-lint.json");

        (await LiftAtNowAsync("30", "../" + Path.GetFileName(outside))).AssertSuccess();

        Assert.True(Lift().IsLifted(outside, Now.AddMinutes(1)));
        Assert.False(Lift().IsLifted(Path.GetFileName(outside), Now.AddMinutes(1)));
    }

    [Fact]
    [Trait("Job", "contract: DR 075 §10 and DYD-2255 item 2, a whole lift answers the lift query for any path a hook asks about")]
    public async Task WholeLift_AnswersTheLiftQueryForAnyPath()
    {
        await InitRepoAsync();

        (await LiftAtNowAsync("30")).AssertSuccess();

        Assert.True(Lift().IsLifted("eslint.config.js", Now.AddMinutes(1)));
    }

    // Each row runs under a whole lift and a record line naming the path itself, as a forged line would.
    // {R} is the lift record.
    [Theory]
    [Trait("Job", "trap: DYD-2265 blocker 6, the lift query never answers true for an off-limits path, under a whole lift or a line naming it: secrets, dydo/_system/** and the lift record")]
    [InlineData(".env")]
    [InlineData("dydo/_system/types.json")]
    [InlineData("{R}")]
    public async Task LiftQuery_NeverOpensOffLimits(string path)
    {
        await InitRepoAsync();
        (await LiftAtNowAsync("30")).AssertSuccess();
        var target = path.Replace("{R}", Record);
        var line = new JsonObject { ["lifted"] = "2026-12-08T16:30:00Z", ["expires"] = "2026-12-08T17:00:00Z", ["path"] = target, ["whole"] = false };
        File.AppendAllText(Record, line.ToJsonString() + "\n");

        Assert.False(Lift().IsLifted(target, Now.AddMinutes(1)));
        Assert.True(Lift().IsLifted("dydo.json", Now.AddMinutes(1)), "the whole lift holds");
    }

    // dydo's own worktree at the main checkout's dydo/_system/.local/worktrees/release. Only the main
    // checkout's files-off-limits.md names a worktree's dydo.json, from the main checkout's root. The
    // user lifts the release worktree's dydo.json from the main checkout, or from inside that worktree.
    [Theory]
    [Trait("Job", "trap: DYD-2278 (round-6 blocker), a path lift is refused with a non-zero exit when an enclosing checkout's explicit files-off-limits.md rule marks the path under that checkout's dydo/_system, however the user names it; a rule naming another worktree leaves it open")]
    [InlineData("dydo/_system/.local/worktrees/release/dydo.json", false, 2)]
    [InlineData("dydo/_system/.local/worktrees/release/dydo.json", true, 2)]
    [InlineData("dydo/_system/.local/worktrees/other/dydo.json", false, 0)]
    [InlineData("dydo/_system/.local/worktrees/other/dydo.json", true, 0)]
    public async Task PathAnEnclosingCheckoutMarksUnderItsSystemFolder_IsRefused(string rule, bool fromWorktree, int exitCode)
    {
        await InitRepoAsync();
        PushedRepository.Git(TestDir, "add", "-A");
        PushedRepository.Git(TestDir, "-c", "user.name=Test", "-c", "user.email=test@example.com", "-c", "commit.gpgsign=false", "commit", "-m", "seed");
        var nested = Path.Combine(TestDir, "dydo", "_system", ".local", "worktrees", "release");
        PushedRepository.Git(TestDir, "worktree", "add", "-b", "release", nested);
        WriteFile("dydo/files-off-limits.md", ReadFile("dydo/files-off-limits.md") + $"\n## Off-Limits\n```\n{rule}\n```\n");
        Environment.CurrentDirectory = fromWorktree ? nested : TestDir;

        var result = await LiftAsync("30", fromWorktree ? "dydo.json" : "dydo/_system/.local/worktrees/release/dydo.json");

        result.AssertExitCode(exitCode);
        Assert.Equal(exitCode == 0, File.Exists(Record));
    }

    // ---- Fixture ----

    private async Task InitRepoAsync()
    {
        (await InitProjectAsync("none")).AssertSuccess();
        PushedRepository.Git(TestDir, "init", "-b", "main");
    }

    // The query as a hook in the project asks it: the project's off-limits tier answers first.
    private GuardLift Lift()
    {
        var tiers = new OffLimitsService();
        tiers.LoadPatterns(TestDir);
        return GuardLift.For(TestDir, new ConfigService(), path => tiers.IsPathOffLimits(path) != null);
    }

    // Through the daemon under the seam, on the real clock: for a case whose answer reads no time.
    private Task<CommandResult> LiftAsync(params string[] args) =>
        GuardDaemonSeam.Enabled ? GuardArgsAsync(["lift", .. args]) : LiftAtNowAsync(args);

    // In this process on the fixed clock and zone, whatever the seam says: for a case whose answer
    // reads the time. Its daemon twins are GuardDaemonTests.Lift_ThroughTheDaemon_*.
    private Task<CommandResult> LiftAtNowAsync(params string[] args) =>
        RunAsync(GuardLiftCommand.Create(new UserClock()), args);

    private sealed class UserClock : TimeProvider
    {
        private static readonly TimeZoneInfo PlusOne = TimeZoneInfo.CreateCustomTimeZone("dydo-test+1", TimeSpan.FromHours(1), "UTC+1", "UTC+1");

        public override DateTimeOffset GetUtcNow() => Now;

        public override TimeZoneInfo LocalTimeZone => PlusOne;
    }
}

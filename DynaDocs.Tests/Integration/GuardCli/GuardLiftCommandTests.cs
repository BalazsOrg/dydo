namespace DynaDocs.Tests.Integration.GuardCli;

using System.Text.Json.Nodes;
using DynaDocs.Commands;
using DynaDocs.Services;
using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// <c>dydo guard lift &lt;minutes&gt; [path]</c> as the user runs it (dydo/reference/dydo-commands-core.md,
/// dydo guard lift; DR 075 §9): what it accepts and refuses, the record line it appends and where,
/// what it prints, and what it opens, read back through the diagnostic <c>dydo guard --action write</c>.
/// The hook's write routes under a lift are the guard-hook area's (<c>GuardHookLiftTests</c>).
/// </summary>
[Collection("Integration")]
public sealed class GuardLiftCommandTests : GuardHookCaseBase
{
    // 2026-12-08 16:30 UTC; the user's zone is UTC+1.
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 16, 30, 0, TimeSpan.Zero);

    private string Record => Path.Combine(TestDir, ".git", "dydo", "guard-lift.log");

    [Theory]
    [Trait("Job", "contract: dydo-commands-core.md dydo guard lift, <minutes> is a positive whole number; anything else, or none, exits non-zero and records no lift")]
    [InlineData("0 dydo.json")]
    [InlineData("-5")]
    [InlineData("1.5 dydo.json")]
    [InlineData("ten")]
    [InlineData("")]
    public async Task Minutes_NotAPositiveWholeNumber_IsRefused(string arguments)
    {
        await InitRepoAsync();

        var result = await LiftAsync(Now, arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        Assert.NotEqual(0, result.ExitCode);
        Assert.False(File.Exists(Record), "a refused lift records nothing");
    }

    // {T} is the project. A row with a folder runs the lift from that subfolder.
    [Theory]
    [Trait("Job", "contract: dydo-commands-core.md dydo guard lift, a path relative to the project root or absolute opens that one file: a diagnosed write to it passes where it was refused before, and the rest of the tier stays refused")]
    [InlineData("dydo.json", null)]
    [InlineData("./src/../dydo.json", null)]
    [InlineData("{T}/dydo.json", null)]
    [InlineData("dydo.json", "src")]
    public async Task PathLift_OpensThatOneFile(string path, string? folder)
    {
        await InitRepoAsync();
        AssertRefused(await WriteAsync("dydo.json"), ProtectedRefusal);
        if (folder != null) Environment.CurrentDirectory = Directory.CreateDirectory(Path.Combine(TestDir, folder)).FullName;

        (await LiftAsync(null, "30", path.Replace("{T}", TestDir))).AssertSuccess();

        AssertAllowed(await WriteAsync(Path.Combine(TestDir, "dydo.json")));
        AssertRefused(await WriteAsync(Path.Combine(TestDir, "dydo", "index.md")), ProtectedRefusal);
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-core.md dydo guard lift, without a path the lift opens the whole protected tier and never off-limits: dydo.json, dydo/index.md and dydo/files-off-limits.md open, .env and dydo/_system stay refused")]
    public async Task WholeLift_OpensTheProtectedTier_NotOffLimits()
    {
        await InitRepoAsync();

        (await LiftAsync(null, "30")).AssertSuccess();

        foreach (var path in new[] { "dydo.json", "dydo/index.md", "dydo/files-off-limits.md" })
            AssertAllowed(await WriteAsync(path));
        AssertRefused(await WriteAsync(".env"), OffLimitsRefusal);
        AssertRefused(await WriteAsync("dydo/_system/types.json"), OffLimitsRefusal);
    }

    // {R} is the lift record.
    [Theory]
    [Trait("Job", "contract: dydo-commands-core.md dydo guard lift, a lift never opens off-limits: naming an off-limits path, dydo/_system or the lift record exits 2 and records nothing")]
    [InlineData(".env")]
    [InlineData("dydo/_system/types.json")]
    [InlineData(".git/dydo/guard-lift.log")]
    [InlineData("{R}")]
    public async Task OffLimitsPath_IsRefused(string path)
    {
        await InitRepoAsync();

        var result = await LiftAsync(Now, "30", path.Replace("{R}", Record));

        result.AssertExitCode(2);
        Assert.Contains("off-limits", result.Stderr);
        Assert.False(File.Exists(Record), "a refused lift records nothing");
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-core.md dydo guard lift, each lift appends one JSON line to <git common dir>/dydo/guard-lift.log with its path or \"whole\": true, the lift time and expiry in UTC, and the working directory")]
    public async Task EachLift_AppendsOneRecordLine()
    {
        await InitRepoAsync();
        var src = Directory.CreateDirectory(Path.Combine(TestDir, "src")).FullName;
        Environment.CurrentDirectory = src;

        (await LiftAsync(Now, "30", "dydo.json")).AssertSuccess();
        (await LiftAsync(Now, "5")).AssertSuccess();

        var lines = File.ReadAllLines(Record);
        Assert.Equal(2, lines.Length);
        var path = JsonNode.Parse(lines[0])!.AsObject();
        Assert.Equal("dydo.json", (string?)path["path"]);
        AssertTimesAndDirectory(path, Now, Now.AddMinutes(30), src);
        var whole = JsonNode.Parse(lines[1])!.AsObject();
        Assert.True((bool?)whole["whole"]);
        Assert.Null((string?)whole["path"]);
        AssertTimesAndDirectory(whole, Now, Now.AddMinutes(5), src);
    }

    // The clock time each zone label names on the line that gives both, in either order and wording:
    // the line splits into clauses at ',' or ';', and a clause's label is "UTC" or "local", its time
    // the first hh:mm not part of a +hh:mm offset.
    private static Dictionary<string, string> ExpiryByLabel(string stdout)
    {
        var line = stdout.Split('\n').Single(l => l.Contains("UTC", StringComparison.Ordinal) && l.Contains("local", StringComparison.OrdinalIgnoreCase));
        var times = new Dictionary<string, string>();
        foreach (var clause in line.Split(',', ';'))
        {
            var label = ZoneLabel(clause);
            var time = System.Text.RegularExpressions.Regex.Match(clause, @"(?<![+\-\d:])(\d{1,2}:\d{2})");
            if (label != null && time.Success)
                times[label] = time.Groups[1].Value.PadLeft(5, '0');
        }
        return times;
    }

    private static string? ZoneLabel(string clause)
    {
        if (clause.Contains("UTC", StringComparison.Ordinal))
            return "UTC";
        return clause.Contains("local", StringComparison.OrdinalIgnoreCase) ? "local" : null;
    }

    // The fields by meaning, in any order: the lift time and expiry as UTC instants, and the directory.
    private static void AssertTimesAndDirectory(JsonObject line, DateTimeOffset lifted, DateTimeOffset expires, string cwd)
    {
        Assert.Equal(lifted.UtcDateTime, Utc(line["lifted"]));
        Assert.Equal(expires.UtcDateTime, Utc(line["expires"]));
        Assert.Equal(cwd, (string?)line["cwd"]);
    }

    // A UTC timestamp in either zero-offset spelling, Z or ±00:00; an absent or nonzero offset fails.
    private static DateTime Utc(JsonNode? value)
    {
        var text = (string)value!;
        Assert.Matches(@"(Z|[+-]00:?00)$", text);
        return DateTimeOffset.Parse(text, System.Globalization.CultureInfo.InvariantCulture).UtcDateTime;
    }

    [Theory]
    [Trait("Job", "contract: dydo-commands-core.md dydo guard lift, the command prints the paths it opened, the expiry in local time and UTC, and that the lift covers every worktree")]
    [InlineData("dydo.json", new[] { "dydo.json" })]
    [InlineData(null, new[] { "dydo.json", "dydo/index.md", "dydo/files-off-limits.md" })]
    public async Task Report_NamesWhatOpensUntilWhenAndItsScope(string? path, string[] opened)
    {
        await InitRepoAsync();

        var result = await LiftAsync(Now, path == null ? ["30"] : ["30", path]);

        result.AssertSuccess();
        foreach (var name in opened)
            result.AssertStdoutContains(name);
        // The expiry, 17:00 UTC, is 18:00 in the user's UTC+1 zone.
        Assert.Equal(new Dictionary<string, string> { ["local"] = "18:00", ["UTC"] = "17:00" }, ExpiryByLabel(result.Stdout));
        result.AssertStdoutContains("every worktree");
    }

    // {T} is the project; {N} its folder's name. The second path leaves the repository through '..'.
    [Theory]
    [Trait("Job", "contract: dydo-commands-core.md dydo guard lift, a path may lie outside the protected tier and is lifted as named from the checkout's root; one outside the repository is named absolutely")]
    [InlineData("src/.eslintrc.json", "src/.eslintrc.json")]
    [InlineData("../{N}-lint.json", "{T}-lint.json")]
    public async Task PathOutsideTheTier_IsRecorded(string path, string recorded)
    {
        // A path outside the project is lifted in the repository holding it: none may hold the temp folder.
        Assert.True(GuardLift.FindGitCommonDir(Path.GetDirectoryName(TestDir)!) == null, "a repository encloses the temp folder; this case would lift in it");
        await InitRepoAsync();

        (await LiftAsync(Now, "30", path.Replace("{N}", Path.GetFileName(TestDir)))).AssertSuccess();

        var line = Assert.Single(File.ReadAllLines(Record));
        Assert.Equal(SameFile(recorded.Replace("{T}", TestDir)), SameFile((string?)JsonNode.Parse(line)!["path"]));
    }

    // One file's name as the platform compares it: Windows reads '\' and '/' alike and ignores case;
    // elsewhere a '\' is a filename character and case counts. A relative name stays relative.
    private static string? SameFile(string? path) =>
        path == null || !OperatingSystem.IsWindows() ? path : path.Replace('\\', '/').ToUpperInvariant();

    [Fact]
    [Trait("Job", "contract: dydo-commands-core.md dydo guard lift, the record sits in the git common dir and names the path from the root of the checkout holding it: a lift made in a linked worktree opens the file in the main checkout")]
    public async Task LiftInALinkedWorktree_OpensTheFileInTheMainCheckout()
    {
        await InitRepoAsync();
        Assert.True(GuardLift.FindGitCommonDir(HostScratch) == null, "a repository encloses the scratch folder; this case would write in it");
        var worktree = Path.Combine(HostScratch, "wt");
        Git(TestDir, "worktree", "add", "-b", "wt", worktree);
        Environment.CurrentDirectory = worktree;

        (await LiftAsync(null, "30", "dydo.json")).AssertSuccess();

        Assert.Equal("dydo.json", (string?)JsonNode.Parse(Assert.Single(File.ReadAllLines(Record)))!["path"]);
        Environment.CurrentDirectory = TestDir;
        AssertAllowed(await WriteAsync("dydo.json"));
    }

    // keys.txt is protected in every folder, committed, so the sibling worktree holds the rule too. A
    // row then marks vendor/keys.txt off-limits, uncommitted, in one checkout's files-off-limits.md.
    [Theory]
    [Trait("Job", "contract: dydo-commands-core.md dydo guard lift, under a whole lift made in the main checkout a diagnosed write into a sibling worktree's protected file opens unless, named from the root of the checkout holding it, the file is off-limits to the project asking (trap: DYD-2272), under that checkout's files-off-limits.md (trap: DYD-2268 round-3 blocker 4) or in its dydo/_system (trap: DYD-2266 blocker 6); then it stays refused")]
    [InlineData("vendor/keys.txt", "main", 2)]
    [InlineData("vendor/keys.txt", "sibling", 2)]
    [InlineData("dydo/_system/keys.txt", null, 2)]
    [InlineData("vendor/keys.txt", null, 0)]
    public async Task WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed(string path, string? ruledIn, int exitCode)
    {
        await InitProjectAsync();
        WriteFile("dydo/files-off-limits.md", ReadFile("dydo/files-off-limits.md") + "\n## Protected Patterns\n```\nkeys.txt\n```\n");
        await InitRepoAsync(initialised: true);
        Assert.True(GuardLift.FindGitCommonDir(HostScratch) == null, "a repository encloses the scratch folder; this case would write in it");
        var sibling = Path.Combine(HostScratch, "wt");
        Git(TestDir, "worktree", "add", "-b", "wt", sibling);
        if (ruledIn != null)
        {
            var rules = Path.Combine(ruledIn == "main" ? TestDir : sibling, "dydo", "files-off-limits.md");
            File.AppendAllText(rules, "\n## Off-Limits\n```\nvendor/keys.txt\n```\n");
        }

        (await LiftAsync(null, "30")).AssertSuccess();

        var result = await WriteAsync(Path.Combine(sibling, path));
        if (exitCode == 0) AssertAllowed(result);
        else AssertRefused(result, "BLOCKED:");
    }

    // structure.root names the docs folder; dydo/_system/** is built-in off-limits under the project root.
    [Theory]
    [Trait("Job", "contract: dydo-commands-core.md dydo guard lift, outside git the record sits in dydo/_system/.local/guard-lift/ under the project root whatever structure.root names, the command says the lift covers this checkout only, and a whole lift opens the tier but never the record; the handbook row is trap: DYD-2272 (round-4 blocker 3) the record followed structure.root out of the off-limits tier")]
    [InlineData(null)]
    [InlineData("handbook")]
    public async Task OutsideGit_RecordsUnderTheProjectsSystemFolder(string? docsRoot)
    {
        Assert.True(GuardLift.FindGitCommonDir(TestDir) == null, "a repository encloses the temp folder; this case would lift in it");
        await InitProjectAsync();
        if (docsRoot != null)
        {
            var config = JsonNode.Parse(ReadFile("dydo.json"))!.AsObject();
            config["structure"] = new JsonObject { ["root"] = docsRoot };
            WriteFile("dydo.json", config.ToJsonString());
        }

        var result = await LiftAsync(null, "30");

        result.AssertSuccess();
        Assert.DoesNotContain("every worktree", result.Stdout);
        result.AssertStdoutContains("this checkout only");
        AssertFileExists("dydo/_system/.local/guard-lift/guard-lift.log");
        AssertAllowed(await WriteAsync("dydo.json"));
        AssertRefused(await WriteAsync("dydo/_system/.local/guard-lift/guard-lift.log"), OffLimitsRefusal);
    }

    // Lifted ten minutes ahead of the clock the diagnosed write runs on.
    [Fact]
    [Trait("Job", "trap: DYD-2261 a lift held before the moment the user made it")]
    public async Task Lift_DoesNotHoldBeforeItWasMade()
    {
        await InitRepoAsync();

        (await LiftAsync(DateTimeOffset.UtcNow.AddMinutes(10), "30", "dydo.json")).AssertSuccess();

        AssertRefused(await WriteAsync("dydo.json"), ProtectedRefusal);
    }

    // A stray empty /tmp/.git on a shared machine once took a test's record (DYD-2255 hop 1).
    [Fact]
    [Trait("Job", "trap: DYD-2255 a .git folder with no HEAD, which git does not read as a repository, took the lift record")]
    public async Task DotGitWithoutHead_IsNoRepository()
    {
        await InitRepoAsync();
        var inner = Path.Combine(TestDir, "inner");
        Directory.CreateDirectory(Path.Combine(inner, ".git"));
        File.WriteAllText(Path.Combine(inner, "dydo.json"), "{}");
        Environment.CurrentDirectory = inner;

        (await LiftAsync(Now, "30", "dydo.json")).AssertSuccess();

        Assert.Equal("inner/dydo.json", (string?)JsonNode.Parse(Assert.Single(File.ReadAllLines(Record)))!["path"]);
        Assert.False(Directory.Exists(Path.Combine(inner, ".git", "dydo")), "the empty .git took the record");
    }

    // dydo's own worktree at the main checkout's dydo/_system/.local/worktrees/release. Only the main
    // checkout's files-off-limits.md names a worktree's dydo.json, from the main checkout's root. The
    // user lifts the release worktree's dydo.json from the main checkout, or from inside that worktree.
    [Theory]
    [Trait("Job", "trap: DYD-2278 (round-6 blocker), a path lift is refused with exit 2 when an enclosing checkout's explicit files-off-limits.md rule marks the path under that checkout's dydo/_system, however the user names it; a rule naming another worktree leaves it open")]
    [InlineData("dydo/_system/.local/worktrees/release/dydo.json", false, 2)]
    [InlineData("dydo/_system/.local/worktrees/release/dydo.json", true, 2)]
    [InlineData("dydo/_system/.local/worktrees/other/dydo.json", false, 0)]
    [InlineData("dydo/_system/.local/worktrees/other/dydo.json", true, 0)]
    public async Task PathAnEnclosingCheckoutMarksUnderItsSystemFolder_IsRefused(string rule, bool fromWorktree, int exitCode)
    {
        await InitRepoAsync();
        var nested = Path.Combine(TestDir, "dydo", "_system", ".local", "worktrees", "release");
        Git(TestDir, "worktree", "add", "-b", "release", nested);
        WriteFile("dydo/files-off-limits.md", ReadFile("dydo/files-off-limits.md") + $"\n## Off-Limits\n```\n{rule}\n```\n");
        Environment.CurrentDirectory = fromWorktree ? nested : TestDir;

        var result = await LiftAsync(Now, "30", fromWorktree ? "dydo.json" : "dydo/_system/.local/worktrees/release/dydo.json");

        result.AssertExitCode(exitCode);
        Assert.Equal(exitCode == 0, File.Exists(Record));
    }

    // ---- Fixture ----

    private async Task InitRepoAsync(bool initialised = false)
    {
        if (!initialised) await InitProjectAsync();
        Git(TestDir, "init", "-b", "main");
        Git(TestDir, "config", "user.name", "Test");
        Git(TestDir, "config", "user.email", "test@example.com");
        Git(TestDir, "config", "commit.gpgsign", "false");
        Git(TestDir, "add", "-A");
        Git(TestDir, "commit", "-m", "seed");
    }

    private static void Git(string directory, params string[] args) => PushedRepository.Git(directory, args);

    /// <summary>
    /// The user's lift, made at <paramref name="at"/> in UTC+1, or on the real clock when null. It runs
    /// only when the record lands in the case's own folders.
    /// </summary>
    private Task<CommandResult> LiftAsync(DateTimeOffset? at, params string[] arguments)
    {
        AssertTheRecordStaysInTheCase(arguments.Length > 1 ? arguments[1] : null);
        return RunAsync(GuardLiftCommand.Create(at == null ? null : new UserClock(at.Value)), arguments);
    }

    /// <summary>
    /// Stops the case before the command runs when its record would land outside the case's project
    /// and scratch folder. The record folder is asked of <see cref="GuardLift"/> itself, for the
    /// project and path the command will use, so it is the path the product resolves. On POSIX dydo
    /// reads a '\' in a temp folder's name as a separator, which can put that folder inside a
    /// neighbouring checkout (DYD-3359).
    /// </summary>
    private void AssertTheRecordStaysInTheCase(string? path)
    {
        var config = new ConfigService();
        var root = (path != null && Path.IsPathRooted(path) ? config.GetProjectRoot(Path.GetDirectoryName(Path.GetFullPath(path))) : null)
            ?? config.GetProjectRoot(Environment.CurrentDirectory);
        if (root == null)
            return;
        var lift = GuardLift.For(root, config, _ => false);
        var folder = (path == null ? lift : lift.Of(Path.GetFullPath(path, root))).RecordFolder;
        Assert.True(Within(folder, TestDir) || Within(folder, HostScratch),
            $"the lift would record at {folder}, outside the case's folders; run the tests with a TMPDIR whose path dydo reads as written");
    }

    // Whether path is folder or under it, as the platform compares paths.
    private static bool Within(string path, string folder)
    {
        var (p, f) = (SameFile(path)!.TrimEnd('/'), SameFile(folder)!.TrimEnd('/'));
        return p == f || p.StartsWith(f + "/", StringComparison.Ordinal);
    }

    private Task<CommandResult> WriteAsync(string path) =>
        RunAsync(GuardCommand.Create(), "--action", "write", "--path", path);

    private static void AssertAllowed(CommandResult result) =>
        Assert.True(result.ExitCode == 0, $"expected an allow: exit {result.ExitCode}\n{result.Stderr}");

    private static void AssertRefused(CommandResult result, string refusal)
    {
        Assert.True(result.ExitCode == 2, $"expected exit 2: exit {result.ExitCode}\n{result.Stderr}");
        Assert.StartsWith(refusal, result.Stderr);
    }

    private sealed class UserClock(DateTimeOffset now) : TimeProvider
    {
        private static readonly TimeZoneInfo PlusOne = TimeZoneInfo.CreateCustomTimeZone("dydo-test+1", TimeSpan.FromHours(1), "UTC+1", "UTC+1");

        public override DateTimeOffset GetUtcNow() => now;

        public override TimeZoneInfo LocalTimeZone => PlusOne;
    }
}

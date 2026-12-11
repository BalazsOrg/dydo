namespace DynaDocs.Tests.Services;

using DynaDocs.Services;
using DynaDocs.Tests.Integration;

/// <summary>
/// Where the guard lift keeps its record (DR 075 §9, DYD-2255 item 4) and how it reads it: the git
/// common dir, found without starting git, the same from the main checkout and every linked worktree.
/// </summary>
public sealed class GuardLiftTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "dydo-guard-lift-" + Guid.NewGuid().ToString("N")[..8]);

    public GuardLiftTests() => Directory.CreateDirectory(_root);

    public void Dispose() => TestDirectory.Delete(_root);

    [Fact]
    [Trait("Job", "contract: DYD-2255 item 4, the record's folder is the git common dir's, the one git itself reports, from the main checkout, a subfolder and a linked worktree")]
    public void GitCommonDir_IsWhatGitReports_InTheMainCheckoutAndALinkedWorktree()
    {
        var main = Path.Combine(_root, "main");
        var worktree = Path.Combine(_root, "wt");
        Directory.CreateDirectory(Path.Combine(main, "src"));
        Git(main, "init", "-b", "main");
        Git(main, "-c", "user.name=Test", "-c", "user.email=test@example.com", "-c", "commit.gpgsign=false",
            "commit", "--allow-empty", "-m", "seed");
        Git(main, "worktree", "add", "-b", "wt", worktree);

        foreach (var start in new[] { main, Path.Combine(main, "src"), worktree })
            AssertSameDirectory(Git(start, "rev-parse", "--path-format=absolute", "--git-common-dir"), GuardLift.FindGitCommonDir(start));
    }

    // Compared by identity, not spelling: a probe written through one path is seen through the
    // other, whatever short names, separators or case either uses.
    private static void AssertSameDirectory(string expected, string? actual)
    {
        Assert.NotNull(actual);
        var probe = "probe-" + Guid.NewGuid().ToString("N")[..8];
        File.WriteAllText(Path.Combine(actual, probe), "");
        try
        {
            Assert.True(File.Exists(Path.Combine(expected, probe)), $"{actual} is not git's common dir {expected}");
        }
        finally
        {
            File.Delete(Path.Combine(actual, probe));
        }
    }

    [Fact]
    [Trait("Job", "contract: DYD-2255 item 4, outside git there is no common dir and the record falls back under the project root's dydo/_system/.local")]
    public void OutsideGit_TheRecordFallsBackUnderSystemLocal()
    {
        var lift = GuardLift.For(_root, new ConfigService(), _ => false);

        Assert.Null(lift.GitCommonDir);
        Assert.Equal(Path.Combine(_root, "dydo", "_system", ".local", "guard-lift", GuardLift.RecordFileName).Replace('\\', '/'),
            lift.RecordPath.Replace('\\', '/'));
    }

    // structure.root names the docs folder, handbook; the built-in off-limits tier covers dydo/_system.
    [Fact]
    [Trait("Job", "trap: DYD-2272 (round-4 blocker 3), outside git the record sits under the project root's dydo/_system whatever structure.root names, where the built-in off-limits tier holds it and no lift opens it")]
    public void OutsideGit_TheRecordIsOffLimitsWhateverTheDocsRoot()
    {
        Assert.True(GuardLift.FindGitCommonDir(_root) == null, "a repository encloses the scratch folder; this case would lift in it");
        var project = Path.Combine(_root, "handbook-project");
        Directory.CreateDirectory(project);
        File.WriteAllText(Path.Combine(project, "dydo.json"), """{"structure":{"root":"handbook"}}""");
        var lift = TiersLift(project);

        lift.Open(null, 30, Now, project);

        Assert.Equal("dydo/_system/.local/guard-lift/" + GuardLift.RecordFileName, Path.GetRelativePath(project, lift.RecordPath).Replace('\\', '/'));
        Assert.False(lift.IsLifted(lift.RecordPath, Now));
        Assert.True(lift.IsLifted(Path.Combine(project, "dydo.json"), Now), "the whole lift holds");
    }

    // Two projects whose names differ only by case are two folders on Linux and one on Windows and macOS.
    [Fact]
    [Trait("Job", "trap: DYD-2272 (round-4 blocker 4), outside git a whole lift opens its own project only, as the filesystem tells folders apart: a project whose name differs only by case answers no where they are two folders")]
    public void OutsideGit_WholeLift_TellsProjectsApartAsTheFilesystemDoes()
    {
        Assert.True(GuardLift.FindGitCommonDir(_root) == null, "a repository encloses the scratch folder; this case would lift in it");
        var upper = Path.Combine(_root, "App");
        var lower = Path.Combine(_root, "app");
        Directory.CreateDirectory(upper);
        File.WriteAllText(Path.Combine(upper, "dydo.json"), "{}");
        var oneFolder = Directory.Exists(lower);
        Directory.CreateDirectory(lower);
        File.WriteAllText(Path.Combine(lower, "dydo.json"), "{}");
        var lift = TiersLift(upper);

        lift.Open(null, 30, Now, upper);

        Assert.True(lift.IsLifted(Path.Combine(upper, "dydo.json"), Now));
        Assert.Equal(oneFolder, lift.IsLifted(Path.Combine(lower, "dydo.json"), Now));
    }

    // dydo's own worktrees sit under the main checkout's dydo/_system/.local/worktrees. The query is
    // asked as a hook running in the nested worktree composes it.
    [Fact]
    [Trait("Job", "trap: DYD-2272 (round-4 blocker 1), the §10 query judges a path in a worktree nested under the main checkout's dydo/_system/.local/worktrees against that worktree: under a whole lift its dydo.json answers yes, its own dydo/_system, the outer one and the record no")]
    public void WholeLift_JudgesANestedWorktreesPathAgainstThatWorktree()
    {
        var (main, nested) = MainAndWorktree(Path.Combine("dydo", "_system", ".local", "worktrees", "wt"));
        var lift = TiersLift(nested);

        lift.Open(null, 30, Now, main);

        Assert.True(lift.IsLifted(Path.Combine(nested, "dydo.json"), Now));
        Assert.True(lift.IsLifted("dydo.json", Now));
        Assert.False(lift.IsLifted(Path.Combine(nested, "dydo", "_system", "types.json"), Now));
        Assert.False(lift.IsLifted(Path.Combine(main, "dydo", "_system", "types.json"), Now));
        Assert.False(lift.IsLifted(lift.RecordPath, Now));
    }

    // A stray empty /tmp/.git on a shared machine put a test's record there (DYD-2255 hop 1).
    [Fact]
    [Trait("Job", "trap: DYD-2255 a .git folder with no HEAD is no repository, as git reads it; the walk goes on past it")]
    public void DotGitWithoutHead_IsNoRepository()
    {
        var inner = Path.Combine(_root, "inner");
        Directory.CreateDirectory(Path.Combine(inner, ".git"));
        Git(_root, "init", "-b", "main");

        AssertSameDirectory(Path.Combine(_root, ".git"), GuardLift.FindGitCommonDir(inner));
    }

    [Fact]
    [Trait("Job", "edge: a record line that is not a lift is skipped; the lifts around it still hold")]
    public void MalformedRecordLine_IsSkipped()
    {
        Git(_root, "init", "-b", "main");
        var lift = GuardLift.For(_root, new ConfigService(), _ => false);
        var now = new DateTimeOffset(2026, 12, 8, 16, 30, 0, TimeSpan.Zero);
        Directory.CreateDirectory(lift.RecordFolder);
        File.WriteAllText(lift.RecordPath, "not json\n{\"path\":\n\n");

        lift.Open("dydo.json", 10, now, _root);

        Assert.True(lift.IsLifted("dydo.json", now.AddMinutes(5)));
        Assert.False(lift.IsLifted("other.json", now.AddMinutes(5)));
    }

    [Fact]
    [Trait("Job", "trap: DYD-2261 a lift holds from the moment the user made it: a query for a time before it answers no")]
    public void Lift_DoesNotHoldBeforeItWasMade()
    {
        Git(_root, "init", "-b", "main");
        var lift = Lift();
        var now = new DateTimeOffset(2026, 12, 8, 16, 30, 0, TimeSpan.Zero);

        lift.Open("dydo.json", 10, now, _root);

        Assert.False(lift.IsLifted("dydo.json", now.AddMinutes(-1)));
        Assert.True(lift.IsLifted("dydo.json", now));
    }

    [Fact]
    [Trait("Job", "trap: DYD-2262 one query instance sees a lift another process appends after its first answer")]
    public void Query_SeesALiftAppendedAfterItsFirstAnswer()
    {
        Git(_root, "init", "-b", "main");
        var reader = Lift();
        var now = new DateTimeOffset(2026, 12, 8, 16, 30, 0, TimeSpan.Zero);
        Assert.False(reader.IsLifted("dydo.json", now));

        Lift().Open("dydo.json", 10, now, _root);

        Assert.True(reader.IsLifted("dydo.json", now.AddMinutes(1)));
    }

    // The query as the guard composes it: the off-limits tier of the project it runs in, and that of
    // the checkout holding the path, decide what no lift opens, for a path in any checkout.
    [Fact]
    [Trait("Job", "trap: DYD-2266 blocker 6, the §10 query never opens an off-limits path in any checkout: under a whole lift a sibling worktree's dydo/_system file and the lift record answer no, while the worktree's protected file answers yes")]
    public void WholeLift_NeverOpensOffLimits_InASiblingWorktree()
    {
        var (main, worktree) = MainAndSiblingWorktree();
        var lift = TiersLift(main);

        lift.Open(null, 30, Now, main);

        Assert.True(lift.IsLifted(Path.Combine(worktree, "dydo.json"), Now));
        Assert.False(lift.IsLifted(Path.Combine(worktree, "dydo", "_system", "types.json"), Now));
        Assert.False(lift.IsLifted(Path.Combine(main, "dydo", "_system", "types.json"), Now));
        Assert.False(lift.IsLifted(lift.RecordPath, Now));
    }

    // The sibling's own files-off-limits.md names a file the main checkout's does not.
    [Fact]
    [Trait("Job", "trap: DYD-2268 (round-3 blocker 4), the §10 query reads the off-limits tier of the checkout holding the path: under a whole lift a file only the sibling worktree's files-off-limits.md names answers no")]
    public void WholeLift_NeverOpensWhatTheSiblingCheckoutMarksOffLimits()
    {
        var (main, worktree) = MainAndSiblingWorktree();
        Directory.CreateDirectory(Path.Combine(worktree, "dydo"));
        File.WriteAllText(Path.Combine(worktree, "dydo", OffLimitsService.OffLimitsFileName), "## Off-Limits\n```\nvendor/keys.txt\n```\n");
        var lift = TiersLift(main);

        lift.Open(null, 30, Now, main);

        Assert.False(lift.IsLifted(Path.Combine(worktree, "vendor", "keys.txt"), Now));
        Assert.True(lift.IsLifted(Path.Combine(main, "vendor", "keys.txt"), Now), "the main checkout names no such rule");
    }

    // Only the main checkout's own files-off-limits.md names the file; the sibling's revision has none.
    [Fact]
    [Trait("Job", "trap: DYD-2272, the §10 query judges a path in any checkout by the off-limits tier of the project asking too, named from that checkout's root: under a whole lift a file only the asking checkout marks off-limits answers no in a sibling worktree")]
    public void WholeLift_NeverOpensWhatTheAskingCheckoutMarksOffLimits()
    {
        var (main, worktree) = MainAndSiblingWorktree();
        Directory.CreateDirectory(Path.Combine(main, "dydo"));
        File.WriteAllText(Path.Combine(main, "dydo", OffLimitsService.OffLimitsFileName), "## Off-Limits\n```\nvendor/keys.txt\n```\n");
        var lift = TiersLift(main);

        lift.Open(null, 30, Now, main);

        Assert.False(lift.IsLifted(Path.Combine(worktree, "vendor", "keys.txt"), Now));
        Assert.True(lift.IsLifted(Path.Combine(worktree, "vendor", "other.txt"), Now));
    }

    // A worktree nested in the main checkout at worktrees/release; only the main checkout's
    // files-off-limits.md names its dydo.json, from the main checkout's root. Asked as a hook running
    // in the nested worktree composes the query.
    [Fact]
    [Trait("Job", "trap: DYD-2277 (round-5 blocker 3), the §10 query judges a path in a nested worktree by each enclosing checkout's files-off-limits.md too, named from that checkout's root: under a whole lift the file the main checkout marks answers no, its sibling yes, and the record and the worktree's own dydo/_system no")]
    public void WholeLift_NeverOpensWhatAnEnclosingCheckoutMarksOffLimits()
    {
        var (main, nested) = MainAndWorktree(Path.Combine("worktrees", "release"));
        Directory.CreateDirectory(Path.Combine(main, "dydo"));
        File.WriteAllText(Path.Combine(main, "dydo", OffLimitsService.OffLimitsFileName), "## Off-Limits\n```\nworktrees/release/dydo.json\n```\n");
        var lift = TiersLift(nested);

        lift.Open(null, 30, Now, main);

        Assert.False(lift.IsLifted(Path.Combine(nested, "dydo.json"), Now));
        Assert.False(lift.IsLifted("dydo.json", Now));
        Assert.True(lift.IsLifted(Path.Combine(nested, "other.json"), Now), "the main checkout marks only dydo.json");
        Assert.False(lift.IsLifted(Path.Combine(nested, "dydo", "_system", "types.json"), Now));
        Assert.False(lift.IsLifted(lift.RecordPath, Now));
    }

    // dydo's own worktree at the main checkout's dydo/_system/.local/worktrees/release; only the main
    // checkout's files-off-limits.md names its dydo.json, from the main checkout's root. Asked as a
    // hook running in the nested worktree composes the query.
    [Fact]
    [Trait("Job", "trap: DYD-2278 (round-6 blocker), the §10 query applies an enclosing checkout's explicit files-off-limits.md rule to a path under that checkout's dydo/_system, skipping only its built-in rule: under a whole lift the file the main checkout marks answers no, its sibling yes, and the record and the worktree's own dydo/_system no")]
    public void WholeLift_NeverOpensWhatAnEnclosingCheckoutMarksUnderItsSystemFolder()
    {
        var (main, nested) = MainAndWorktree(Path.Combine("dydo", "_system", ".local", "worktrees", "release"));
        Directory.CreateDirectory(Path.Combine(main, "dydo"));
        File.WriteAllText(Path.Combine(main, "dydo", OffLimitsService.OffLimitsFileName),
            "## Off-Limits\n```\ndydo/_system/.local/worktrees/release/dydo.json\n```\n");
        var lift = TiersLift(nested);

        lift.Open(null, 30, Now, main);

        Assert.False(lift.IsLifted(Path.Combine(nested, "dydo.json"), Now));
        Assert.False(lift.IsLifted("dydo.json", Now));
        Assert.True(lift.IsLifted(Path.Combine(nested, "other.json"), Now), "the main checkout marks only dydo.json");
        Assert.False(lift.IsLifted(Path.Combine(nested, "dydo", "_system", "types.json"), Now));
        Assert.False(lift.IsLifted(lift.RecordPath, Now));
    }

    private static readonly DateTimeOffset Now = new(2026, 12, 8, 16, 30, 0, TimeSpan.Zero);

    // A project's main checkout and a linked worktree beside it, both under the scratch folder.
    private (string Main, string Worktree) MainAndSiblingWorktree() =>
        MainAndWorktree(Path.Combine("..", "wt"));

    // A project's main checkout under the scratch folder, and a linked worktree at worktreeFromMain.
    private (string Main, string Worktree) MainAndWorktree(string worktreeFromMain)
    {
        Assert.True(GuardLift.FindGitCommonDir(_root) == null, "a repository encloses the scratch folder; this case would write in it");
        var main = Path.Combine(_root, "main");
        var worktree = Path.GetFullPath(Path.Combine(main, worktreeFromMain));
        Directory.CreateDirectory(main);
        File.WriteAllText(Path.Combine(main, "dydo.json"), "{}");
        Git(main, "init", "-b", "main");
        Git(main, "add", "dydo.json");
        Git(main, "-c", "user.name=Test", "-c", "user.email=test@example.com", "-c", "commit.gpgsign=false", "commit", "-m", "seed");
        Git(main, "worktree", "add", "-b", "wt", worktree);
        return (main, worktree);
    }

    // The lift as the guard composes it in the project at root: its off-limits tier answers first.
    private static GuardLift TiersLift(string root)
    {
        var tiers = new OffLimitsService();
        tiers.LoadPatterns(root);
        return GuardLift.For(root, new ConfigService(), path => tiers.IsPathOffLimits(path) != null);
    }

    private GuardLift Lift() => GuardLift.For(_root, new ConfigService(), _ => false);

    private static string Git(string directory, params string[] args) => PushedRepository.Git(directory, args).Text.Trim();
}

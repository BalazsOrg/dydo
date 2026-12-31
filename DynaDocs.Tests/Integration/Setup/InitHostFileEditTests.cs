namespace DynaDocs.Tests.Integration.Setup;

using Dytest.TestTags;

[Collection("Integration")]
public sealed class InitHostFileEditTests : SetupCaseBase
{
    private const string MemoriesOff = "[features]\nmemories = false\n\n";
    private const string DydoKeys = "max_depth = 3\nmax_concurrent_threads_per_session = 16\n";

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Trap("a line starting with [ inside a multi-line array or string passed for a table header, so init wrote its keys into the user's value and exited 0, at times leaving a file that no longer parses")]
    [InlineData(MemoriesOff + "[agents]\nallowed = [\n  [1, 2],\n  [3, 4],\n]\n", DydoKeys)]
    [InlineData(MemoriesOff + "[agents]\nnote = \"\"\"\n[important] do x\n\"\"\"\n", DydoKeys)]
    [InlineData(MemoriesOff + "[notes]\nold = '''\n[agents]\nmine = 1\n'''\n", "\n[agents]\n" + DydoKeys)]
    [Trait("Job", "trap: DYD-4521: a line starting with [ inside a multi-line array or string passed for a table header, so init wrote its keys into the user's value and exited 0, at times leaving a file that no longer parses")]
    public async Task CodexConfig_GetsDydosKeysAfterAValueThatLooksLikeATable(string own, string added)
    {
        WriteText(".codex/config.toml", own);

        await InitAsync("codex");

        Assert.Equal(own + added, ReadFile(".codex/config.toml"));
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Trap("sharing Claude's settings put the local allow list in the committed file")]
    [InlineData(".claude/settings.json", ".claude/settings.local.json", false)]
    [InlineData(".claude/settings.local.json", ".claude/settings.json", false)]
    [InlineData(".claude/settings.json", ".claude/settings.local.json", true)]
    [InlineData(".claude/settings.local.json", ".claude/settings.json", true)]
    [Trait("Job", "trap: DYD-5427: sharing Claude's settings put the local allow list in the committed file")]
    public async Task ClaudeSettingsThatAreOneFile_StopBeforeSharingLocalPermissions(string real, string link, bool join)
    {
        if (join) await InitAsync("none");
        WriteText(real, "{ \"mine\": \"x\" }\n");
        File.CreateSymbolicLink(PathOf(link), Path.GetFileName(real));
        var before = Snapshot();
        string[] options = join ? ["--join"] : [];

        var result = await DydoAsync(["init", "claude", .. options]);

        Assert.Equal(2, result.ExitCode);
        Assert.Contains(real, result.Stderr);
        Assert.Contains(link, result.Stderr);
        AssertUnchanged(before, result);
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Trap("the error blamed a nonexistent line in valid TOML")]
    [InlineData("features.web_search = true")]
    [InlineData("features = { web_search = true }")]
    [InlineData("[features]\n\"memories\" = true")]
    [Trait("Job", "trap: DYD-4754: the error blamed a nonexistent line in valid TOML")]
    public async Task CodexFeaturesInAnotherForm_ExplainTheRequiredTable(string features)
    {
        WriteText(".codex/config.toml", features + "\n");
        var before = Snapshot();

        var result = await DydoAsync("init", "codex");

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("[features]", result.Stderr);
        Assert.Contains("memories", result.Stderr);
        Assert.DoesNotContain("malformed", result.Stderr);
        AssertUnchanged(before, result);
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Trap("the error for dotted keys also rejected a table whose parent is implicit")]
    [Trait("Job", "trap: DYD-4754: the error for dotted keys also rejected a table whose parent is implicit")]
    public async Task CodexFeaturesSubtable_AllowsAnExplicitParent()
    {
        const string file = ".codex/config.toml";
        const string child = "[features.example]\r\nenabled = true\r\n";
        WriteText(file, child);

        await InitAsync("codex");
        var installed = ReadFile(file);
        await InitAsync("codex", "--join");

        Assert.StartsWith(child, installed);
        Assert.Contains("[features]\r\nmemories = false\r\n", installed);
        Assert.Equal(installed, ReadFile(file));
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Trap("adding a second limit silently overrode the user's lower max_threads")]
    [Trait("Job", "trap: DYD-4755: adding a second limit silently overrode the user's lower max_threads")]
    public async Task CodexLegacyLimitBelowMinimum_StopsBeforeWriting()
    {
        WriteText(".codex/config.toml", "[agents]\nmax_threads = 4\n");
        var before = Snapshot();

        var result = await DydoAsync("init", "codex");

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("agents.max_threads integer >= 16", result.Stderr);
        AssertUnchanged(before, result);
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Trap("a higher thread limit stays effective, with the current name taking precedence")]
    [InlineData("max_threads = 24")]
    [InlineData("max_threads = 4\nmax_concurrent_threads_per_session = 24")]
    [Trait("Job", "trap: DYD-4755: a higher thread limit stays effective, with the current name taking precedence")]
    public async Task CodexKeepsTheEffectiveThreadLimit(string limits)
    {
        var original = MemoriesOff + "[agents]\nmax_depth = 3\n" + limits + "\n";
        WriteText(".codex/config.toml", original);

        await InitAsync("codex");
        await InitAsync("codex", "--join");

        Assert.Equal(original, ReadFile(".codex/config.toml"));
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Trap("replacing a managed hook dropped the user's timeout and other settings")]
    [InlineData(".claude/settings.json", "dydo guard --host claude")]
    [InlineData(".codex/hooks.json", "dydo guard")]
    [Trait("Job", "trap: DYD-4524: replacing a managed hook dropped the user's timeout and other settings")]
    public async Task RewiringKeepsTheProjectsHookSettings(string file, string command)
    {
        WriteText(file, """
            {"hooks":{
              "PreToolUse":[{"matcher":"Bash","hooks":[{"type":"command","command":"dydo guard","timeout":30},{"command":"./mine.sh"}]}],
              "PostToolUse":[{"matcher":"Edit","note":"ours","hooks":[{"command":"dydo guard --post-write","extra":{"enabled":true}}]}]
            }}
            """.ReplaceLineEndings("\r\n"));

        await InitAsync("all");
        var installed = Bytes(file);
        await InitAsync("all", "--join");

        Assert.Equal(installed, Bytes(file));
        var hooks = Json(file)["hooks"]!;
        var before = hooks["PreToolUse"]!;
        Assert.Equal(command, (string?)before[0]?["hooks"]?[0]?["command"]);
        Assert.Equal(30, (int?)before[0]?["hooks"]?[0]?["timeout"]);
        Assert.Equal("./mine.sh", (string?)before[1]?["hooks"]?[0]?["command"]);
        Assert.Null(before[1]?["hooks"]?[0]?["timeout"]);
        var after = hooks["PostToolUse"]?[0];
        Assert.Equal("ours", (string?)after?["note"]);
        Assert.Equal(command + " --post-write", (string?)after?["hooks"]?[0]?["command"]);
        Assert.True((bool?)after?["hooks"]?[0]?["extra"]?["enabled"]);
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Trap("fresh init suggested --join after a shared settings file stopped it before dydo.json existed")]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Job", "trap: DYD-5402: fresh init suggested --join after a shared settings file stopped it before dydo.json existed")]
    public async Task AfterSeparatingHostFiles_RepeatTheOriginalCommand(bool join)
    {
        if (join) await InitAsync("none");
        WriteText(".claude/settings.json", "{}");
        Directory.CreateDirectory(PathOf(".codex"));
        var link = PathOf(".codex/hooks.json");
        File.CreateSymbolicLink(link, Path.Combine("..", ".claude", "settings.json"));
        string[] options = join ? ["--join"] : [];

        var result = await DydoAsync(["init", "all", .. options]);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("same command", result.Stderr);
        Assert.Equal(join, Exists("dydo.json"));
        File.Delete(link);
        WriteText(".codex/hooks.json", "{}");
        await InitAsync("all", options);
        AssertFileExists("dydo.json");
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Trap("where .codex/hooks.json is Claude's settings file, wiring one host replaced the other host's guard command and reported success")]
    [InlineData("claude", "codex")]
    [InlineData("codex", "claude")]
    [InlineData("none", "all")]
    [Trait("Job", "trap: DYD-4522: where .codex/hooks.json is Claude's settings file, wiring one host replaced the other host's guard command and reported success")]
    public async Task OneFileForBothHosts_StopsInit_NamingBoth_AndStaysAsItWas(string wired, string joining)
    {
        await InitAsync(wired);
        var (real, link) = wired == "codex" ? (".codex/hooks.json", ".claude/settings.json") : (".claude/settings.json", ".codex/hooks.json");
        if (wired == "none")
            WriteText(real, "{ \"mine\": \"x\" }\n");
        Directory.CreateDirectory(Path.GetDirectoryName(PathOf(link))!);
        File.CreateSymbolicLink(PathOf(link), Path.Combine("..", real.Replace('/', Path.DirectorySeparatorChar)));
        var before = ReadFile(real);

        var result = await DydoAsync("init", joining, "--join");

        Assert.True(result.ExitCode != 0, $"exit 0, expected a refusal:\n{result.Stdout}");
        Assert.Contains(".codex/hooks.json", result.Stderr);
        Assert.Contains(".claude/settings.json", result.Stderr);
        Assert.Equal(before, ReadFile(real));
    }
}

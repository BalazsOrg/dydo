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
    [Feature("dydo.setup"), EndToEndTest, Trap("where one Claude settings file links to the other, every second --join took the guard hook out")]
    [InlineData(".claude/settings.json", ".claude/settings.local.json")]
    [InlineData(".claude/settings.local.json", ".claude/settings.json")]
    [Trait("Job", "trap: DYD-4522: where one Claude settings file links to the other, every second --join took the guard hook out")]
    public async Task ClaudeSettingsThatAreOneFile_KeepTheGuardOnEveryRun(string real, string link)
    {
        WriteText(real, "{ \"mine\": \"x\" }\n");
        File.CreateSymbolicLink(PathOf(link), Path.GetFileName(real));

        await InitAsync("claude");
        for (var run = 1; run <= 3; run++)
        {
            Assert.Contains("dydo guard --host claude", HookCommands(Json(real), "PreToolUse"));
            Assert.Equal("x", (string?)Json(real)["mine"]);
            await InitAsync("claude", "--join");
        }
        Assert.Contains("Bash(dydo:*)", Json(real)["permissions"]?["allow"]?.AsArray().Select(entry => (string?)entry) ?? []);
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

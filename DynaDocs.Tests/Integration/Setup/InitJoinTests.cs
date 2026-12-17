namespace DynaDocs.Tests.Integration.Setup;

using System.Text.Json.Nodes;

/// <summary>
/// <c>dydo init &lt;integration&gt; --join</c> on an initialized project: a fresh clone, or a runtime
/// added later (dydo-commands-core.md "dydo init"; getting-started.md step 2; dydo-commands-utilities.md
/// "dydo validate" for the settings join refuses).
/// </summary>
[Collection("Integration")]
public sealed class InitJoinTests : SetupCaseBase
{
    [Theory]
    [InlineData("claude", ".claude/settings.json", "claude")]
    [InlineData("codex", ".codex/hooks.json", "codex")]
    [InlineData("all", ".codex/config.toml", "codex")]
    [Trait("Job", "contract: dydo-commands-core.md --join: writes the selected hosts' files and records the integration, without re-scaffolding or overwriting the tree")]
    public async Task Join_WiresTheHost_WithoutTouchingTheTree(string integration, string hostFile, string recorded)
    {
        await InitAsync("none");
        WriteText("dydo/index.md", "# Edited in place\n");
        File.Delete(PathOf("dydo/welcome.md"));

        await InitAsync(integration, "--join");

        AssertFileExists(hostFile);
        Assert.True((bool?)Json("dydo.json")["integrations"]?[recorded] == true, $"integrations.{recorded} not recorded: {ReadFile("dydo.json")}");
        Assert.Equal("# Edited in place\n", ReadFile("dydo/index.md"));
        AssertFileNotExists("dydo/welcome.md");
    }

    [Theory]
    [InlineData("claude", "codex")]
    [InlineData("codex", "claude")]
    [InlineData("none", "all")]
    [Trait("Job", "trap: issue 0300: a joined second host replaced the first in dydo.json")]
    public async Task JoiningASecondHost_RecordsBoth(string first, string second)
    {
        await InitAsync(first);

        await InitAsync(second, "--join");

        var integrations = Json("dydo.json")["integrations"];
        Assert.True((bool?)integrations?["claude"] == true && (bool?)integrations?["codex"] == true,
            $"Both hosts are not recorded: {integrations?.ToJsonString()}");
        AssertFileExists(".claude/settings.json");
        AssertFileExists(".codex/hooks.json");
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-core.md --join targets an already-initialized project: outside one it is refused and writes nothing")]
    public async Task JoinOutsideAProject_IsRefused_AndWritesNothing()
    {
        var result = await DydoAsync("init", "claude", "--join");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Empty(Snapshot());
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-core.md --join: writes the entry point when it is missing")]
    public async Task Join_WritesAMissingEntryPoint()
    {
        await InitAsync("none");
        File.Delete(PathOf("AGENTS.md"));

        await InitAsync("codex", "--join");

        AssertFileExists("AGENTS.md");
    }

    [Theory]
    [InlineData("0.9.0")]
    [InlineData(null)]
    [Trait("Job", "contract: dydo-commands-core.md --join and configuration.md dydoVersion: --join leaves dydoVersion alone and never adds it")]
    public async Task Join_LeavesDydoVersionAlone(string? recorded)
    {
        await InitAsync("none");
        var config = Json("dydo.json").AsObject();
        if (recorded == null) config.Remove("dydoVersion");
        else config["dydoVersion"] = recorded;
        WriteText("dydo.json", config.ToJsonString());

        await InitAsync("claude", "--join");

        Assert.Equal(recorded, (string?)Json("dydo.json")["dydoVersion"]);
    }

    [Theory]
    [InlineData("{ \"hooks\": ")]
    [InlineData("[]")]
    [InlineData("{ \"hooks\": [] }")]
    [InlineData("{ \"hooks\": { \"PreToolUse\": {} } }")]
    [Trait("Job", "trap: DYD-1734 carried: dydo init claude --join refuses settings that are not valid JSON, not an object, or have a non-object hooks or non-array PreToolUse, and leaves them as they are")]
    public async Task Join_RefusesMalformedClaudeSettings_AndLeavesThem(string settings)
    {
        await InitAsync("none");
        WriteText(".claude/settings.json", settings);

        var result = await DydoAsync("init", "claude", "--join");

        Assert.True(result.ExitCode != 0, $"exit 0, expected a refusal\n{result.Stdout}\n{result.Stderr}");
        Assert.Equal(settings, ReadFile(".claude/settings.json"));
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-core.md init host table: dydo rewrites .codex/rules/dydo.rules on every init and --join")]
    public async Task Join_RewritesTheCodexRules()
    {
        await InitAsync("codex");
        var written = ReadFile(".codex/rules/dydo.rules");
        WriteText(".codex/rules/dydo.rules", "# hand edit\n");

        await InitAsync("codex", "--join");

        Assert.Equal(written, ReadFile(".codex/rules/dydo.rules"));
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-core.md dydo init: a file with nothing to change is not written")]
    public async Task ARerunWithNothingToChange_WritesNoHostFile()
    {
        await InitAsync("all");
        string[] files = [".claude/settings.json", ".claude/settings.local.json", ".codex/hooks.json", ".codex/config.toml", ".gitignore", "dydo.json"];
        var stamp = new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        foreach (var file in files) File.SetLastWriteTimeUtc(PathOf(file), stamp);
        var before = Snapshot();

        var result = await InitAsync("all", "--join");

        AssertUnchanged(before, result);
        var rewritten = files.Where(f => File.GetLastWriteTimeUtc(PathOf(f)) != stamp).ToList();
        Assert.True(rewritten.Count == 0, $"Written with nothing to change: {string.Join(", ", rewritten)}");
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-core.md dydo init: claude and --join remove a CLAUDE.md equal to AGENTS.md")]
    public async Task Join_RemovesACopyOfTheEntryPoint()
    {
        await InitAsync("none");
        WriteText("AGENTS.md", "# Our project's entry point, edited\n");
        WriteText("CLAUDE.md", "# Our project's entry point, edited\n");

        await InitAsync("claude", "--join");

        AssertFileNotExists("CLAUDE.md");
        Assert.Equal("# Our project's entry point, edited\n", ReadFile("AGENTS.md"));
    }

    [PosixFact]
    [Trait("Job", "contract: dydo-commands-core.md dydo init: --join appends a dydo completions line to the shell profile it detects")]
    public async Task Join_AppendsTheCompletionLineToTheDetectedProfile()
    {
        await InitAsync("none");
        SetVariable("SHELL", "/usr/bin/zsh");

        await InitAsync("codex", "--join");

        Assert.Contains("dydo completions zsh", File.ReadAllText(Path.Combine(Home, ".zshrc")));
    }

    [Fact]
    [Trait("Job", "contract: getting-started.md step 2: --join keeps both skill projection lines and adds the local settings line to .gitignore")]
    public async Task Join_KeepsTheGitignoreRows()
    {
        await InitAsync("none");
        WriteText(".gitignore", "node_modules/\n");

        await InitAsync("claude", "--join");

        var rows = ReadFile(".gitignore").ReplaceLineEndings("\n").Split('\n');
        Assert.Equal("node_modules/", rows[0]);
        foreach (var row in new[] { "/.claude/skills/", "/.agents/skills/", ".claude/settings.local.json" })
            Assert.Contains(row, rows);
        Assert.True(JsonNode.Parse(ReadFile(".claude/settings.local.json"))?["permissions"]?["allow"] is JsonArray, "no allow list for this machine");
    }
}

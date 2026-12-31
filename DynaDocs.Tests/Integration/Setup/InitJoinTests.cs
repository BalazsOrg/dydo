namespace DynaDocs.Tests.Integration.Setup;

using System.Text;
using System.Text.Json.Nodes;
using DynaDocs.Commands;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class InitJoinTests : SetupCaseBase
{
    [Theory]
    [Feature("dydo.setup"), IntegrationTest(typeof(InitCommand)), Trap("a join or adoption silently rolled back a completed config edit")]
    [InlineData("join", """{"dydoVersion":"4.0.0","integrations":{"claude":true}}""")]
    [InlineData("adopt", """{"dydoVersion":"3.6.0","integrations":{"claude":true,"codex":true}}""")]
    [Trait("Job", "trap: DYD-5483: a join or adoption silently rolled back a completed config edit")]
    public void ConcurrentConfigEdit_StopsTheStaleWriter(string operation, string later)
    {
        WriteText("dydo.json", """{"dydoVersion":"3.6.0","integrations":{"claude":true}}""");
        var expected = Snapshot();
        expected["dydo.json"] = Encoding.UTF8.GetBytes(later);
        void OtherWriter() => WriteText("dydo.json", later);

        var result = ConsoleCapture.All(() => operation == "join"
            ? InitCommand.ExecuteJoin("codex", OtherWriter)
            : AdoptCommand.Execute("4.0.0", OtherWriter));

        AssertUnchanged(expected, new CommandResult(result.exitCode, result.stdout, result.stderr));
        Assert.Equal(2, result.exitCode);
        Assert.Contains("dydo.json", result.stderr);
        Assert.Contains("changed", result.stderr);
        Assert.Contains("again", result.stderr);
        Assert.DoesNotContain("Recorded", result.stdout);
    }

    [Theory]
    [Feature("dydo.setup"), IntegrationTest(typeof(InitCommand)), Trap("a completed edit to a host file or .gitignore was overwritten by a pending join")]
    [InlineData("dydo.json", """{"dydoVersion":"3.6.0"}""", false)]
    [InlineData(".codex/config.toml", "model = 'my-model'\r\n", false)]
    [InlineData(".gitignore", "# My new rule\r\nprivate/\r\n")]
    [InlineData(".gitignore", "")]
    [InlineData(".claude/settings.local.json", "{ \"mine\": true }")]
    [InlineData(".claude/settings.json", "{ \"mine\": true }")]
    [InlineData(".codex/config.toml", "model = 'my-model'\r\n")]
    [InlineData(".codex/hooks.json", "{ \"mine\": true }")]
    [InlineData(".codex/rules/dydo.rules", "# My latest rules\r\n")]
    [Trait("Job", "trap: DYD-5483: a completed edit to a host file or .gitignore was overwritten by a pending join")]
    public void ConcurrentSettingsEdit_StopsSetupBeforeAnyWrite(string file, string edit, bool join = true)
    {
        if (join)
            WriteText("dydo.json", """{"integrations":{"claude":true}}""");
        if (join && file.EndsWith(".json", StringComparison.Ordinal))
            WriteText(file, "{}");
        var expected = Snapshot();
        expected[file] = Encoding.UTF8.GetBytes(edit);
        void OtherWriter() => WriteText(file, edit);

        var result = ConsoleCapture.All(() => join
            ? InitCommand.ExecuteJoin("all", OtherWriter)
            : InitCommand.ExecuteInit("all", OtherWriter));

        AssertUnchanged(expected, new CommandResult(result.exitCode, result.stdout, result.stderr));
        Assert.Equal(2, result.exitCode);
        Assert.Contains(file, result.stderr.Replace('\\', '/'));
        Assert.Contains("changed", result.stderr);
        Assert.Contains("again", result.stderr);
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md --join: writes the selected hosts' files and records the integration, without re-scaffolding or overwriting the tree")]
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
    [Feature("dydo.setup"), EndToEndTest, Trap("issue 0300: a joined second host replaced the first in dydo.json")]
    [InlineData("claude", "codex")]
    [InlineData("codex", "claude")]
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

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md dydo init: a conflicting managed value stops --join before it writes anything, the entry point and a generated CLAUDE.md included")]
    [InlineData(".codex/config.toml", "[agents]\nmax_depth = 1\n")]
    [InlineData(".claude/settings.json", "{ \"env\": { \"CLAUDE_CODE_MAX_SUBAGENT_SPAWN_DEPTH\": \"1\" } }")]
    [Trait("Job", "contract: dydo-commands-core.md dydo init: a conflicting managed value stops --join before it writes anything, the entry point and a generated CLAUDE.md included")]
    public async Task AConflictingManagedValue_StopsJoinBeforeAnyWrite(string file, string content)
    {
        await InitAsync("none");
        File.Move(PathOf("AGENTS.md"), PathOf("CLAUDE.md"));
        WriteText(file, content);
        var before = Snapshot();

        var result = await DydoAsync("init", "all", "--join");

        Assert.NotEqual(0, result.ExitCode);
        AssertUnchanged(before, result);
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md --join writes the selected hosts' rows: on a fresh clone, the committed Claude guard, spawn depth and memory off")]
    [Trait("Job", "contract: dydo-commands-core.md --join writes the selected hosts' rows: on a fresh clone, the committed Claude guard, spawn depth and memory off")]
    public async Task JoinClaude_OnAFreshClone_InstallsTheClaudeSettings()
    {
        await InitAsync("none");

        await InitAsync("claude", "--join");

        var settings = Json(".claude/settings.json");
        Assert.Contains("dydo guard --host claude", HookCommands(settings, "PreToolUse"));
        Assert.Contains("dydo guard --host claude --post-write", HookCommands(settings, "PostToolUse"));
        Assert.Equal("3", (string?)settings["env"]?["CLAUDE_CODE_MAX_SUBAGENT_SPAWN_DEPTH"]);
        Assert.False((bool?)settings["autoMemoryEnabled"] ?? true, "autoMemoryEnabled is not false");
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md --join writes the selected hosts' rows: on a fresh clone, the Codex guard, agent capacity and memories off")]
    [Trait("Job", "contract: dydo-commands-core.md --join writes the selected hosts' rows: on a fresh clone, the Codex guard, agent capacity and memories off")]
    public async Task JoinCodex_OnAFreshClone_InstallsTheCodexSettings()
    {
        await InitAsync("none");

        await InitAsync("codex", "--join");

        Assert.Contains("dydo guard", HookCommands(Json(".codex/hooks.json"), "PreToolUse"));
        var config = ReadFile(".codex/config.toml");
        Assert.Matches(@"(?ms)^\[agents\]$(?:(?!^\[).)*^max_depth = 3$", config);
        Assert.Matches(@"(?ms)^\[agents\]$(?:(?!^\[).)*^max_concurrent_threads_per_session = 16$", config);
        Assert.Matches(@"(?ms)^\[features\]$(?:(?!^\[).)*^memories = false$", config);
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md dydo init: --join records the integration in dydo.json, keeping its text (mark, line endings, unknown keys)")]
    [Trait("Job", "contract: dydo-commands-core.md dydo init: --join records the integration in dydo.json, keeping its text (mark, line endings, unknown keys)")]
    public async Task JoinRecordingAnIntegration_KeepsTheConfigText()
    {
        await InitAsync("claude");
        const string Original = "{\r\n  \"zeta\":   \"unknown, kept\",\r\n  \"version\": 1,\r\n  \"integrations\": {\"claude\": true}\r\n}\r\n";
        WriteBytes("dydo.json", [0xEF, 0xBB, 0xBF, .. System.Text.Encoding.UTF8.GetBytes(Original)]);

        await InitAsync("codex", "--join");

        var bytes = Bytes("dydo.json");
        Assert.True(bytes.AsSpan().StartsWith((byte[])[0xEF, 0xBB, 0xBF]), "the byte-order mark was dropped");
        var text = System.Text.Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        Assert.StartsWith("{\r\n  \"zeta\":   \"unknown, kept\",\r\n  \"version\": 1,", text);
        Assert.DoesNotMatch(@"(?<!\r)\n", text);
        Assert.True((bool?)JsonNode.Parse(text)?["integrations"]?["codex"] == true, $"codex not recorded: {text}");
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md --join records the integration in dydo.json: joining all records both hosts, so validate still checks the Claude guard")]
    [Trait("Job", "contract: dydo-commands-core.md --join records the integration in dydo.json: joining all records both hosts, so validate still checks the Claude guard")]
    public async Task JoiningAll_RecordsBothHosts()
    {
        await InitAsync("none");

        await InitAsync("all", "--join");

        var integrations = Json("dydo.json")["integrations"];
        Assert.True((bool?)integrations?["claude"] == true && (bool?)integrations?["codex"] == true,
            $"Both hosts are not recorded: {integrations?.ToJsonString()}");
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md --join targets an already-initialized project: outside one it is refused and writes nothing")]
    [Trait("Job", "contract: dydo-commands-core.md --join targets an already-initialized project: outside one it is refused and writes nothing")]
    public async Task JoinOutsideAProject_IsRefused_AndWritesNothing()
    {
        var result = await DydoAsync("init", "claude", "--join");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Empty(Snapshot());
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md --join: writes the entry point when it is missing")]
    [Trait("Job", "contract: dydo-commands-core.md --join: writes the entry point when it is missing")]
    public async Task Join_WritesAMissingEntryPoint()
    {
        await InitAsync("none");
        File.Delete(PathOf("AGENTS.md"));

        await InitAsync("codex", "--join");

        AssertFileExists("AGENTS.md");
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Trap("join pointed a new entry at dydo/index.md even with a custom docs root")]
    [InlineData("claude", "knowledge", "knowledge/index.md")]
    [InlineData("codex", "team notes/docs", "team%20notes/docs/index.md")]
    [Trait("Job", "trap: DYD-5442: join pointed a new entry at dydo/index.md even with a custom docs root")]
    public async Task Join_LinksTheConfiguredIndexAndKeepsAnAuthoredEntry(string host, string root, string target)
    {
        await InitAsync("none");
        var config = Json("dydo.json");
        config["structure"]!["root"] = root;
        WriteText("dydo.json", config.ToJsonString());
        WriteText(root + "/index.md", "# Our docs\n");
        File.Delete(PathOf("AGENTS.md"));

        await InitAsync(host, "--join");

        Assert.Contains($"[{root}/index.md]({target})", ReadFile("AGENTS.md"));
        WriteText("AGENTS.md", "# Our instructions\r\n");
        var own = Bytes("AGENTS.md");
        await InitAsync(host, "--join");
        Assert.Equal(own, Bytes("AGENTS.md"));
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md --join and configuration.md dydoVersion: --join leaves dydoVersion alone and never adds it")]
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
    [Feature("dydo.setup"), EndToEndTest, Trap("carried: dydo init claude --join refuses settings that are not valid JSON, not an object, or have a non-object hooks or non-array PreToolUse, and leaves them as they are")]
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
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md init host table: dydo rewrites .codex/rules/dydo.rules on every init and --join")]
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
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md dydo init: a file with nothing to change is not written")]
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
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md dydo init: claude and --join remove a CLAUDE.md equal to AGENTS.md")]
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
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md dydo init: --join appends a dydo completions line to the shell profile it detects")]
    [Trait("Job", "contract: dydo-commands-core.md dydo init: --join appends a dydo completions line to the shell profile it detects")]
    public async Task Join_AppendsTheCompletionLineToTheDetectedProfile()
    {
        await InitAsync("none");
        SetVariable("SHELL", "/usr/bin/zsh");

        await InitAsync("codex", "--join");

        Assert.Contains("dydo completions zsh", File.ReadAllText(Path.Combine(Home, ".zshrc")));
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Trap("Git offered local workspace and runtime files after joining with a non-canonical docs root")]
    [InlineData("docs/")]
    [InlineData("./docs")]
    [Trait("Job", "trap: DYD-5471: Git offered local workspace and runtime files after joining with a non-canonical docs root")]
    public async Task Join_IgnoresLocalStateUnderTheConfiguredRoot(string root)
    {
        PushedRepository.Git(TestDir, "init");
        await InitAsync("none");
        var config = Json("dydo.json");
        config["structure"]!["root"] = root;
        WriteText("dydo.json", config.ToJsonString());
        WriteText("docs/index.md", "# Docs\n");
        WriteText("docs/agents/team/session.txt", "local");
        WriteText("docs/_system/.local/state.txt", "local");

        await InitAsync("all", "--join");

        var untracked = PushedRepository.Git(TestDir, "ls-files", "--others", "--exclude-standard", "--", "docs");
        Assert.Equal("docs/index.md", untracked.Text.Trim());
        Assert.Equal(root, (string?)Json("dydo.json")["structure"]?["root"]);
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Contract("getting-started.md step 2: --join keeps both skill projection lines and adds the local settings line to .gitignore")]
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

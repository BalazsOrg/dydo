namespace DynaDocs.Tests.Integration.Setup;

using System.Text.RegularExpressions;

/// <summary>
/// The runtime files <c>dydo init</c> writes per selected host (dydo-commands-core.md "dydo init",
/// its host table; DR 055; DR 056; getting-started.md step 7). Each value asserted is the one the
/// spec names.
/// </summary>
[Collection("Integration")]
public sealed class InitHostTests : SetupCaseBase
{
    private const string ClaudeGuard = "dydo guard --host claude";
    private const string ClaudePostWrite = "dydo guard --host claude --post-write";

    private static readonly string[] ClaudeAllowEntries =
    [
        "Bash(dydo:*)", "PowerShell(dydo:*)", "Bash(dydo clean:*)", "PowerShell(dydo clean:*)",
        "Bash(dydo merge:*)", "PowerShell(dydo merge:*)",
    ];

    [Theory]
    [InlineData("claude")]
    [InlineData("all")]
    [Trait("Job", "contract: dydo-commands-core.md init host table, claude rows; DR 055 §1; DR 056: the guard is committed, the allow list stays local")]
    public async Task Claude_CommitsTheGuardAndTheSettings_AndKeepsTheAllowListLocal(string integration)
    {
        await InitAsync(integration);

        var settings = Json(".claude/settings.json");
        Assert.Contains(ClaudeGuard, HookCommands(settings, "PreToolUse"));
        Assert.Contains(ClaudePostWrite, HookCommands(settings, "PostToolUse"));
        Assert.Equal("Write|Edit|MultiEdit", MatcherOf(settings, "PostToolUse", ClaudePostWrite));
        Assert.Equal("3", (string?)settings["env"]?["CLAUDE_CODE_MAX_SUBAGENT_SPAWN_DEPTH"]);
        Assert.False((bool?)settings["autoMemoryEnabled"] ?? true, "autoMemoryEnabled is not false");

        var local = Json(".claude/settings.local.json");
        var allow = local["permissions"]?["allow"]?.AsArray().Select(e => (string?)e).ToList() ?? [];
        Assert.All(ClaudeAllowEntries, entry => Assert.Contains(entry, allow));
        Assert.Null(local["hooks"]);
        Assert.Contains(".claude/settings.local.json", ReadFile(".gitignore").ReplaceLineEndings("\n").Split('\n'));
    }

    [Theory]
    [InlineData("codex")]
    [InlineData("all")]
    [Trait("Job", "contract: dydo-commands-core.md init host table, codex rows; configuration.md Hook configuration; DR 055 §1")]
    public async Task Codex_CommitsTheGuardTheRulesAndTheAgentSettings(string integration)
    {
        await InitAsync(integration);

        var hooks = Json(".codex/hooks.json");
        Assert.Contains("dydo guard", HookCommands(hooks, "PreToolUse"));
        Assert.Contains("apply_patch", (MatcherOf(hooks, "PreToolUse", "dydo guard") ?? "").Split('|'));
        Assert.Equal("apply_patch|Edit|Write", MatcherOf(hooks, "PostToolUse", "dydo guard --post-write"));

        var rules = ReadFile(".codex/rules/dydo.rules");
        foreach (var verb in new[] { "archive", "clean", "merge" })
            Assert.Matches($@"prefix_rule\(\s*pattern = \[(\[""dydo"", ""dydo.exe""\]|""dydo""), ""{verb}""\]", rules);
        Assert.Contains("pattern = [[\"dydo\", \"dydo.exe\"], \"merge\"]", rules);

        var config = ReadFile(".codex/config.toml");
        Assert.Matches(@"(?ms)^\[agents\]$(?:(?!^\[).)*^max_depth = 3$", config);
        Assert.Matches(@"(?ms)^\[agents\]$(?:(?!^\[).)*^max_concurrent_threads_per_session = 16$", config);
        Assert.Matches(@"(?ms)^\[features\]$(?:(?!^\[).)*^memories = false$", config);
    }

    [Fact]
    [Trait("Job", "trap: a tool the Claude matcher does not name bypasses every guard layer (PowerShell, NotebookEdit, Agent)")]
    public async Task ClaudeGuardMatcher_NamesEveryGuardedTool()
    {
        await InitAsync("claude");

        var matched = (MatcherOf(Json(".claude/settings.json"), "PreToolUse", ClaudeGuard) ?? "").Split('|');
        Assert.All(new[] { "Edit", "Write", "Read", "Bash", "Glob", "Grep", "Agent", "PowerShell", "NotebookEdit" },
            tool => Assert.Contains(tool, matched));
    }

    [Fact]
    [Trait("Job", "trap: existing Claude local settings were replaced; the allow list is merged in, each dydo entry once")]
    public async Task ClaudeLocalSettings_AreMergedNotReplaced()
    {
        WriteText(".claude/settings.local.json", """{ "model": "keep-me", "permissions": { "allow": [ "Bash(git:*)", "Bash(dydo:*)" ] } }""");

        await InitAsync("claude");

        var local = Json(".claude/settings.local.json");
        Assert.Equal("keep-me", (string?)local["model"]);
        var allow = local["permissions"]!["allow"]!.AsArray().Select(e => (string?)e).ToList();
        Assert.Contains("Bash(git:*)", allow);
        Assert.All(ClaudeAllowEntries, entry => Assert.Equal(1, allow.Count(e => e == entry)));
    }

    [Fact]
    [Trait("Job", "trap: DYD-392: init changes only dydo's own lines of a project's committed Codex files; foreign hooks, tables and comments keep their bytes")]
    public async Task CodexFiles_KeepTheProjectsOwnLines()
    {
        const string Toml = "# team settings\r\n[model_providers.acme]\r\nname = \"Acme\"  # keep\r\n";
        WriteText(".codex/config.toml", Toml);
        WriteText(".codex/hooks.json", """
            { "hooks": { "PreToolUse": [ { "matcher": "Bash", "hooks": [ { "type": "command", "command": "team-audit --strict" } ] } ] } }
            """);

        await InitAsync("codex");

        Assert.StartsWith(Toml, ReadFile(".codex/config.toml"));
        var hooks = Json(".codex/hooks.json");
        Assert.Equal("team-audit --strict", HookCommands(hooks, "PreToolUse")[0]);
        Assert.Contains("dydo guard", HookCommands(hooks, "PreToolUse"));
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-core.md dydo init: the integration is claude, codex, all or none; anything else is refused and nothing is written")]
    public async Task AnUnknownIntegration_IsRefused_AndWritesNothing()
    {
        var result = await DydoAsync("init", "opencode");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Empty(Snapshot());
    }

    [Theory]
    [InlineData("claude", ".codex")]
    [InlineData("codex", ".claude")]
    [Trait("Job", "contract: dydo-commands-core.md dydo init: the runtime modes add files per selected host only")]
    public async Task AHostNotSelected_GetsNoFiles(string integration, string absent)
    {
        await InitAsync(integration);

        Assert.False(Exists(absent), $"init {integration} wrote {absent}");
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-core.md dydo init and DR 056: one dydo guard entry where dydo's earlier one stood; other dydo guard entries, the Stop entry and dydo hooks in settings.local.json go; foreign hooks stay")]
    public async Task EarlierDydoHooks_CollapseToOneInPlace_AndForeignHooksStay()
    {
        WriteText(".claude/settings.json", """
            {
              "hooks": {
                "PreToolUse": [
                  { "matcher": "Bash", "hooks": [ { "type": "command", "command": "lint-hook" } ] },
                  { "matcher": "Edit", "hooks": [ { "type": "command", "command": "dydo guard" } ] },
                  { "matcher": "Read", "hooks": [ { "type": "command", "command": "audit-hook" } ] },
                  { "matcher": "Write", "hooks": [ { "type": "command", "command": "dydo guard --host claude" } ] }
                ],
                "Stop": [ { "hooks": [ { "type": "command", "command": "dydo guard --stop" } ] } ]
              }
            }
            """);
        WriteText(".claude/settings.local.json", """
            { "hooks": { "PreToolUse": [ { "matcher": "Bash", "hooks": [ { "type": "command", "command": "dydo guard" } ] } ] } }
            """);

        await InitAsync("claude");

        var settings = Json(".claude/settings.json");
        Assert.Equal(["lint-hook", ClaudeGuard, "audit-hook"], HookCommands(settings, "PreToolUse"));
        Assert.DoesNotContain("dydo guard --stop", HookCommands(settings, "Stop"));
        var local = Json(".claude/settings.local.json");
        Assert.DoesNotContain(HookCommands(local, "PreToolUse"), c => c.StartsWith("dydo guard", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-core.md dydo init: an edited JSON file keeps its text: unchanged values' bytes, key order, unknown keys, BOM, line endings and trailing newline")]
    public async Task ClaudeSettings_KeepTheirText()
    {
        const string Original = "{\r\n  \"zeta\":   [1,2],\r\n  \"alpha\": {\"keep\": \"me\"},\r\n  \"permissions\": {\"deny\": [\"Read(./secret)\"]}\r\n}";
        WriteBytes(".claude/settings.json", [0xEF, 0xBB, 0xBF, .. System.Text.Encoding.UTF8.GetBytes(Original)]);

        await InitAsync("claude");

        var bytes = Bytes(".claude/settings.json");
        Assert.True(bytes.AsSpan().StartsWith((byte[])[0xEF, 0xBB, 0xBF]), "the byte-order mark was dropped");
        var text = System.Text.Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        Assert.Contains("\"zeta\":   [1,2]", text);
        Assert.Contains("\"alpha\": {\"keep\": \"me\"}", text);
        Assert.Contains("\"permissions\": {\"deny\": [\"Read(./secret)\"]}", text);
        Assert.True(text.IndexOf("\"zeta\"", StringComparison.Ordinal) < text.IndexOf("\"alpha\"", StringComparison.Ordinal), "key order changed");
        Assert.DoesNotMatch(@"(?<!\r)\n", text);
        Assert.False(text.EndsWith('\n'), "a trailing newline was added");
        Assert.Contains(ClaudeGuard, HookCommands(Json(".claude/settings.json"), "PreToolUse"));
    }

    [Theory]
    [InlineData(".claude/settings.json", "{ \"env\": { \"CLAUDE_CODE_MAX_SUBAGENT_SPAWN_DEPTH\": \"1\" } }")]
    [InlineData(".claude/settings.json", "{ \"env\": { \"CLAUDE_CODE_MAX_SUBAGENT_SPAWN_DEPTH\": \"deep\" } }")]
    [InlineData(".codex/config.toml", "[agents]\nmax_depth = 1\n")]
    [InlineData(".codex/config.toml", "[agents]\nmax_concurrent_threads_per_session = 2\n")]
    [Trait("Job", "contract: dydo-commands-core.md dydo init and getting-started.md step 7: a conflicting managed value (a spawn depth or thread cap the three-layer tree cannot run under) stops init before it writes anything")]
    public async Task AConflictingManagedValue_StopsInitBeforeAnyWrite(string file, string content)
    {
        WriteText(file, content);
        var before = Snapshot();

        var result = await DydoAsync("init", "all");

        Assert.NotEqual(0, result.ExitCode);
        AssertUnchanged(before, result);
    }

    [Fact]
    [Trait("Job", "contract: DR 055 §1: init writes native memory off for both hosts, over a project's own true")]
    public async Task NativeMemory_IsTurnedOff_OverAProjectsTrue()
    {
        WriteText(".claude/settings.json", "{ \"autoMemoryEnabled\": true }");
        WriteText(".codex/config.toml", "[features]\nmemories = true\n");

        await InitAsync("all");

        Assert.False((bool?)Json(".claude/settings.json")["autoMemoryEnabled"] ?? true, "autoMemoryEnabled is not false");
        Assert.Matches(@"(?ms)^\[features\]$(?:(?!^\[).)*^memories = false$", ReadFile(".codex/config.toml"));
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-core.md dydo init: claude removes a CLAUDE.md that is dydo's own copy of the entry point")]
    public async Task AGeneratedClaudeMd_IsRemoved()
    {
        var template = File.ReadAllText(Path.Combine(RepositoryRoot(), "Scaffold", "entry-point.md"));
        WriteText("CLAUDE.md", template.Replace("{{PROJECT_NAME}}", ProjectName));

        await InitAsync("claude");

        AssertFileNotExists("CLAUDE.md");
        AssertFileExists("AGENTS.md");
    }

    [Theory]
    [InlineData("CLAUDE.md", "# Our own Claude notes\n", "@AGENTS.md")]
    [InlineData("CLAUDE.local.md", "# Machine notes\n", "@AGENTS.md")]
    [InlineData(".claude/CLAUDE.md", "# Folder notes\n", "@../AGENTS.md")]
    [Trait("Job", "contract: dydo-commands-core.md dydo init: a CLAUDE.md the user wrote, CLAUDE.local.md and .claude/CLAUDE.md are kept, each with its own warning")]
    public async Task AUserWrittenClaudeFile_IsKeptWithItsWarning(string file, string content, string remedy)
    {
        WriteText(file, content);

        var result = await InitAsync("claude");

        Assert.Equal(content, ReadFile(file));
        var output = result.Stdout + result.Stderr;
        var warning = output.Split('\n').FirstOrDefault(line => line.Contains(file, StringComparison.Ordinal) && line.Contains(remedy, StringComparison.Ordinal));
        Assert.True(warning != null, $"No warning names {file} and {remedy}:\n{output}");
    }

    [PosixFact]
    [Trait("Job", "contract: dydo-commands-core.md dydo init: init appends a dydo completions line to the shell profile it detects")]
    public async Task Init_AppendsTheCompletionLineToTheDetectedProfile()
    {
        SetVariable("SHELL", "/bin/bash");
        File.WriteAllText(Path.Combine(Home, ".bashrc"), "# existing profile\n");

        await InitAsync("none");

        var profile = File.ReadAllText(Path.Combine(Home, ".bashrc"));
        Assert.StartsWith("# existing profile\n", profile);
        Assert.Matches(new Regex(@"^.*dydo completions bash.*$", RegexOptions.Multiline), profile);
    }
}

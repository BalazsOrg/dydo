namespace DynaDocs.Tests.Integration.Setup;

using System.Text.RegularExpressions;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class InitHostTests : SetupCaseBase
{
    private const string ClaudeGuard = "dydo guard --host claude";
    private const string ClaudePostWrite = "dydo guard --host claude --post-write";

    private static readonly string[] ClaudeAllowEntries =
    [
        "Bash(dydo:*)", "PowerShell(dydo:*)", "Bash(dydo clean:*)", "PowerShell(dydo clean:*)",
        "Bash(dydo archive clean:*)", "PowerShell(dydo archive clean:*)",
        "Bash(dydo merge:*)", "PowerShell(dydo merge:*)",
    ];

    private static readonly string[] CodexGuardedTools =
        ["Bash", "apply_patch", "Edit", "Write", "Agent", "shell_command", "exec", "local_shell", "unified_exec"];

    private static string Rule(string words) => $@"prefix_rule\(\s*pattern = \[{words}\],\s*decision = ""allow"",";

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md init host table, claude rows; DR 055 §1; DR 056: the guard is committed, the allow list stays local")]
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
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md init host table, codex rows; configuration.md Hook configuration; DR 055 §1; trap: issue 0295 (a Codex shell name missing from the matcher went unguarded)")]
    [InlineData("codex")]
    [InlineData("all")]
    [Trait("Job", "contract: dydo-commands-core.md init host table, codex rows; configuration.md Hook configuration; DR 055 §1; trap: issue 0295 (a Codex shell name missing from the matcher went unguarded)")]
    public async Task Codex_CommitsTheGuardTheRulesAndTheAgentSettings(string integration)
    {
        var result = await InitAsync(integration);
        Assert.Contains("✓ Codex hooks configured", result.Stdout);

        var hooks = Json(".codex/hooks.json");
        Assert.Contains("dydo guard", HookCommands(hooks, "PreToolUse"));
        var matched = (MatcherOf(hooks, "PreToolUse", "dydo guard") ?? "").Split('|');
        Assert.All(CodexGuardedTools, tool => Assert.Contains(tool, matched));
        Assert.Equal("apply_patch|Edit|Write", MatcherOf(hooks, "PostToolUse", "dydo guard --post-write"));
        Assert.All(hooks["hooks"]!.AsObject().SelectMany(e => e.Value!.AsArray()).SelectMany(entry => entry!["hooks"]!.AsArray()),
            hook => Assert.Equal("command", (string?)hook!["type"]));

        var rules = ReadFile(".codex/rules/dydo.rules");
        Assert.Matches(Rule(@"\[""dydo"", ""dydo.exe""\], ""archive"""), rules);
        Assert.Matches(Rule(@"(?:\[""dydo"", ""dydo.exe""\]|""dydo""), ""clean"""), rules);
        Assert.Matches(Rule(@"\[""dydo"", ""dydo.exe""\], ""merge"""), rules);

        var config = ReadFile(".codex/config.toml");
        Assert.Matches(@"(?ms)^\[agents\]$(?:(?!^\[).)*^max_depth = 3$", config);
        Assert.Matches(@"(?ms)^\[agents\]$(?:(?!^\[).)*^max_concurrent_threads_per_session = 16$", config);
        Assert.Matches(@"(?ms)^\[features\]$(?:(?!^\[).)*^memories = false$", config);
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Trap("a tool the Claude matcher does not name bypasses every guard layer (PowerShell, NotebookEdit, Agent)")]
    [Trait("Job", "trap: a tool the Claude matcher does not name bypasses every guard layer (PowerShell, NotebookEdit, Agent)")]
    public async Task ClaudeGuardMatcher_NamesEveryGuardedTool()
    {
        await InitAsync("claude");

        var matched = (MatcherOf(Json(".claude/settings.json"), "PreToolUse", ClaudeGuard) ?? "").Split('|');
        Assert.All(new[] { "Edit", "Write", "Read", "Bash", "Glob", "Grep", "Agent", "PowerShell", "NotebookEdit" },
            tool => Assert.Contains(tool, matched));
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Trap("existing Claude local settings were replaced; the allow list is merged in, each dydo entry once")]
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
    [Feature("dydo.setup"), EndToEndTest, Trap("init changes only dydo's own lines of a project's committed Codex files; foreign hooks, tables and comments keep their bytes")]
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
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md dydo init: the integration is claude, codex, all or none; anything else is refused and nothing is written")]
    [Trait("Job", "contract: dydo-commands-core.md dydo init: the integration is claude, codex, all or none; anything else is refused and nothing is written")]
    public async Task AnUnknownIntegration_IsRefused_AndWritesNothing()
    {
        var result = await DydoAsync("init", "opencode");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Empty(Snapshot());
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md dydo init: the runtime modes add files per selected host only")]
    [InlineData("claude", ".codex")]
    [InlineData("codex", ".claude")]
    [Trait("Job", "contract: dydo-commands-core.md dydo init: the runtime modes add files per selected host only")]
    public async Task AHostNotSelected_GetsNoFiles(string integration, string absent)
    {
        await InitAsync(integration);

        Assert.False(Exists(absent), $"init {integration} wrote {absent}");
    }

    private const string EarlierHooks = """
        {
          "hooks": {
            "PreToolUse": [
              { "matcher": "Bash", "hooks": [ { "type": "command", "command": "lint-hook" } ] },
              { "matcher": "Edit", "hooks": [ { "type": "command", "command": "dydo guard" } ] },
              { "matcher": "Read", "hooks": [ { "type": "command", "command": "audit-hook" }, { "type": "command", "command": "GUARD" } ] },
              { "matcher": "Write", "hooks": [ { "type": "command", "command": "GUARD" } ] }
            ],
            "Stop": [ { "hooks": [ { "type": "command", "command": "dydo guard --stop" } ] }, { "hooks": [ { "type": "command", "command": "notify-done" } ] } ]
          }
        }
        """;

    private async Task WireAsync(string integration, string how)
    {
        if (how == "init") await InitAsync(integration);
        else await InitAsync(integration, "--join");
    }

    private async Task StartAsync(string how)
    {
        if (how == "join") await InitAsync("none");
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md dydo init and DR 056 §§1-2: one dydo guard entry where dydo's first stood; other dydo guard commands, the Stop entry and dydo hooks in settings.local.json go; foreign hooks, mixed in or not, stay; the committed file gets no allow list")]
    [InlineData("init")]
    [InlineData("join")]
    [Trait("Job", "contract: dydo-commands-core.md dydo init and DR 056 §§1-2: one dydo guard entry where dydo's first stood; other dydo guard commands, the Stop entry and dydo hooks in settings.local.json go; foreign hooks, mixed in or not, stay; the committed file gets no allow list")]
    public async Task EarlierClaudeHooks_CollapseToOneInPlace_AndForeignHooksStay(string how)
    {
        await StartAsync(how);
        WriteText(".claude/settings.json", EarlierHooks.Replace("GUARD", ClaudeGuard));
        WriteText(".claude/settings.local.json", """
            { "hooks": {
                "PreToolUse": [ { "matcher": "Bash", "hooks": [ { "type": "command", "command": "local-lint" }, { "type": "command", "command": "dydo guard" } ] } ],
                "Stop": [ { "hooks": [ { "type": "command", "command": "dydo guard --stop" } ] } ] } }
            """);

        await WireAsync("claude", how);

        var settings = Json(".claude/settings.json");
        Assert.Equal(["lint-hook", ClaudeGuard, "audit-hook"], HookCommands(settings, "PreToolUse"));
        Assert.Equal(["notify-done"], HookCommands(settings, "Stop"));
        Assert.Null(settings["permissions"]);
        var local = Json(".claude/settings.local.json");
        Assert.Equal(["local-lint"], HookCommands(local, "PreToolUse"));
        Assert.Empty(HookCommands(local, "Stop"));
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md dydo init: in .codex/hooks.json one dydo guard entry where dydo's first stood; the Stop entry goes; foreign hooks, mixed in or not, stay")]
    [InlineData("init")]
    [InlineData("join")]
    [Trait("Job", "contract: dydo-commands-core.md dydo init: in .codex/hooks.json one dydo guard entry where dydo's first stood; the Stop entry goes; foreign hooks, mixed in or not, stay")]
    public async Task EarlierCodexHooks_CollapseToOneInPlace_AndForeignHooksStay(string how)
    {
        await StartAsync(how);
        WriteText(".codex/hooks.json", EarlierHooks.Replace("GUARD", "dydo guard"));

        await WireAsync("codex", how);

        var hooks = Json(".codex/hooks.json");
        Assert.Equal(["lint-hook", "dydo guard", "audit-hook"], HookCommands(hooks, "PreToolUse"));
        Assert.Equal(["notify-done"], HookCommands(hooks, "Stop"));
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md dydo init: an edited JSON file keeps its text: unchanged values' bytes, key order, unknown keys, BOM, line endings and trailing newline")]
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
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md dydo init and getting-started.md step 7: a conflicting managed value (a spawn depth or thread cap the three-layer tree cannot run under) stops init before it writes anything")]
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
    [Feature("dydo.setup"), EndToEndTest, Contract("DR 055 §1: init writes native memory off for both hosts, over a project's own true")]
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
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md dydo init: claude removes a CLAUDE.md that is dydo's own copy of the entry point")]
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
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md dydo init: a CLAUDE.md the user wrote, CLAUDE.local.md and .claude/CLAUDE.md are kept, each with its own warning")]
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
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md dydo init: init appends a dydo completions line to the shell profile it detects")]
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

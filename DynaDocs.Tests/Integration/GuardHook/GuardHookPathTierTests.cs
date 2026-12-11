namespace DynaDocs.Tests.Integration.GuardHook;

using System.Text.Json.Nodes;

/// <summary>
/// The two path tiers of dydo/files-off-limits.md, the code whose file operations the guard cannot
/// see, and the host memory folders (dydo/understand/guard-system-paths.md, DR 045 §10, DR 055).
/// </summary>
[Collection("Integration")]
public sealed class GuardHookPathTierTests : GuardHookCaseBase
{
    // ---- Off-limits ----

    // A row with an agent id runs in the worker lane (a native sub-agent); the tiers bind there too.
    [Theory]
    [Trait("Job", "contract: guard-system-paths.md off-limits blocks every operation: read, write, search, bash; guard-system-hook.md the path tiers apply to every caller, sub-agents included")]
    [InlineData("Read", ".env")]
    [InlineData("Write", "config/secrets.json")]
    [InlineData("Grep", ".env")]
    [InlineData("Glob", "deploy/server.pem")]
    [InlineData("Bash", "cat .env")]
    [InlineData("PowerShell", "Get-Content config/secrets.json")]
    [InlineData("Write", "config/secrets.json", "wkr-1")]
    [InlineData("Grep", ".env", "wkr-1")]
    public async Task OffLimitsPath_IsRefusedForEveryOperation(string tool, string target, string? agentId = null)
    {
        await InitProjectAsync("none");

        var payload = tool switch
        {
            "Bash" or "PowerShell" => Hook(tool, new { command = target }, agentId),
            "Grep" or "Glob" => Hook(tool, new { path = target, pattern = "*" }, agentId),
            _ => FileTool(tool, target, agentId),
        };
        var reason = (await GuardWithStdinAsync(payload)).AssertPreToolUseDenied();

        Assert.Contains("off-limits", reason);
    }

    // A project's off-limits file that lists nothing still leaves dydo's machine state closed. A
    // path through '..' names the same file, in either lane.
    [Theory]
    [Trait("Job", "contract: guard-system-paths.md the hardcoded dydo/_system/** is off-limits whatever the file lists; guard-system-hook.md the path tiers apply to every caller")]
    [InlineData("Read", "dydo/_system/.local/last-validation")]
    [InlineData("Write", "dydo/_system/types.json")]
    [InlineData("Glob", "src/../dydo/_system/types.json")]
    [InlineData("Read", "src/../dydo/_system/types.json")]
    [InlineData("Read", "src/../dydo/_system/types.json", "wkr-1")]
    public async Task DydoSystemState_IsOffLimitsWithAnEmptyOffLimitsFile(string tool, string target, string? agentId = null)
    {
        await InitProjectAsync("none");
        WriteFile("dydo/files-off-limits.md", "# Files Off-Limits\n\nNothing listed.\n");

        var payload = tool == "Glob" ? Hook(tool, new { path = target, pattern = "*" }, agentId) : FileTool(tool, target, agentId);
        var reason = (await GuardWithStdinAsync(payload)).AssertPreToolUseDenied();

        Assert.Contains("Pattern: dydo/_system/**", reason);
        (await GuardWithStdinAsync(FileTool("Read", ".env"))).AssertPreToolUseAllowed();
    }

    [Theory]
    [Trait("Job", "contract: guard-system-paths.md matching is case-insensitive on every platform")]
    [InlineData(".ENV")]
    [InlineData("Config/Secrets.JSON")]
    [InlineData("DYDO/_System/types.json")]
    public async Task OffLimitsMatching_IgnoresCase(string target)
    {
        await InitProjectAsync("none");

        (await GuardWithStdinAsync(FileTool("Read", target))).AssertPreToolUseDenied();
    }

    private const string WhitelistedOffLimitsFile = """
        # Files Off-Limits

        - .env*

        ## Whitelist

        - .env.example
        - dydo/_system/**
        """;

    [Theory]
    [Trait("Job", "contract: guard-system-paths.md the whitelist carves exceptions to the configured patterns, never to the hardcoded ones")]
    [InlineData(".env.example", false)]
    [InlineData(".env.local", true)]
    [InlineData("dydo/_system/types.json", true)]
    public async Task Whitelist_LiftsOnlyConfiguredPatterns(string target, bool refused)
    {
        await InitProjectAsync("none");
        WriteFile("dydo/files-off-limits.md", WhitelistedOffLimitsFile);

        Assert.Equal(refused ? "deny" : "allow", Decision(await GuardWithStdinAsync(FileTool("Read", target))));
    }

    // The project keeps its docs, and its off-limits file, under structure.root "docs", so the
    // default root holds no off-limits file. A dydo.json the guard cannot parse must not send it to
    // that default root, where .env is open: it refuses the call and names dydo.json. An explicit
    // null is malformed too: a null root picked the default root, and a null nudge list or nudge
    // threw inside the call's decision, which lets a call through. So is a root that cannot name a
    // folder, a NUL in it or a name over the filesystem's limit, or that runs through a file: the
    // lookup of its off-limits file failed and read as no file. A dydo.json whose bytes are not
    // valid in its encoding (UTF-8, or the UTF-16 or UTF-32 its byte-order mark names) is
    // malformed too: decoded with replacement characters, its root named another folder.
    [Theory]
    [Trait("Job", "trap: DYD-1743 a malformed dydo.json read as absent sent the guard to the default root's off-limits file, so a project with a custom root lost its off-limits; an explicit null member did the same, or threw where the guard allows; a root that cannot name a folder, or runs through a file, failed the off-limits lookup, which read as no file; a dydo.json not in UTF-8 decoded to another root")]
    [InlineData("a valid config", "Read")]
    [InlineData("a missing closing brace", "Read")]
    [InlineData("a root of the wrong type", "Read")]
    [InlineData("a null document", "Read")]
    [InlineData("a null root", "Read")]
    [InlineData("a root that is no path", "Read")]
    [InlineData("a root name too long for a folder", "Read")]
    [InlineData("a root name too long under a missing folder", "Read")]
    [InlineData("a root through a file", "Read")]
    [InlineData("a config in a legacy encoding", "Read")]
    [InlineData("a config with a UTF-8 BOM and a legacy byte", "Read")]
    [InlineData("a null structure", "Read")]
    [InlineData("a null nudge list", "Bash")]
    [InlineData("a null nudge", "Bash")]
    public async Task MalformedConfig_WithACustomRoot_StillRefusesAnOffLimitsPath(string state, string tool)
    {
        await InitProjectAsync("none");
        Directory.Move(DydoDir, Path.Combine(TestDir, "docs"));
        var config = JsonNode.Parse(ReadFile("dydo.json"))!.AsObject();
        config["structure"]!["root"] = "docs";
        var valid = config.ToJsonString();
        switch (state)
        {
            case "a root of the wrong type": config["structure"]!["root"] = 7; break;
            case "a null root": config["structure"]!["root"] = null; break;
            case "a root that is no path": config["structure"]!["root"] = "docs\0"; break;
            case "a root name too long for a folder": config["structure"]!["root"] = new string('d', 256); break;
            case "a root name too long under a missing folder": config["structure"]!["root"] = "missing/" + new string('d', 256); break;
            case "a root through a file": config["structure"]!["root"] = "docs/index.md"; break;
            case "a null structure": config["structure"] = null; break;
            case "a null nudge list": config["nudges"] = null; break;
            case "a null nudge": config["nudges"]!.AsArray().Add(null); break;
        }
        var text = state switch
        {
            "a valid config" => valid,
            "a missing closing brace" => valid.TrimEnd()[..^1],
            "a null document" => "null",
            _ => config.ToJsonString(),
        };
        if (state.StartsWith("a config with") || state == "a config in a legacy encoding")
        {
            // Saved in Windows-1252, the root's é is the lone byte E9, behind a UTF-8 BOM or none.
            Directory.Move(Path.Combine(TestDir, "docs"), Path.Combine(TestDir, "café"));
            byte[] bom = state.Contains("BOM") ? [0xEF, 0xBB, 0xBF] : [];
            File.WriteAllBytes(Path.Combine(TestDir, "dydo.json"),
                [.. bom, .. System.Text.Encoding.Latin1.GetBytes(text.Replace("\"docs\"", "\"café\""))]);
        }
        else WriteFile("dydo.json", text);

        var result = await GuardWithStdinAsync(tool == "Bash" ? Bash("cat .env") : FileTool("Read", ".env"));

        Assert.False(result.IsPreToolUseAllowed, $"{state}: the guard allowed the read. Stderr: {result.Stderr}");
        var reason = result.AssertPreToolUseDenied();
        if (state == "a valid config") Assert.StartsWith(OffLimitsRefusal, reason);
        else Assert.StartsWith("BLOCKED: dydo guard could not initialize (dydo.json", reason);
    }

    // The must-allow twin of the rows above: an empty root is a valid config, and the root check
    // must not mistake it for a malformed one. It means the default root, as it does for docs
    // discovery and the PR check (configuration.md), so dydo/'s off-limits file binds.
    [Fact]
    [Trait("Job", "trap: DYD-1743 the root check threw on an empty structure.root, so the guard refused every call in a valid project; the guard read an empty root as the project folder while docs discovery read it as dydo/")]
    public async Task EmptyRoot_IsAValidConfigMeaningTheDefaultRoot()
    {
        await InitProjectAsync("none");
        var config = JsonNode.Parse(ReadFile("dydo.json"))!.AsObject();
        config["structure"]!["root"] = "";
        WriteFile("dydo.json", config.ToJsonString());

        var ordinary = await GuardWithStdinAsync(FileTool("Read", "notes.md"));
        var offLimits = await GuardWithStdinAsync(FileTool("Read", ".env"));

        Assert.True(ordinary.IsPreToolUseAllowed, $"the guard refused a read in a valid project. Stderr: {ordinary.Stderr}");
        Assert.False(offLimits.IsPreToolUseAllowed, $"dydo/'s off-limits file did not bind. Stderr: {offLimits.Stderr}");
        Assert.StartsWith(OffLimitsRefusal, offLimits.AssertPreToolUseDenied());
    }

    // ---- Protected ----

    [Theory]
    [Trait("Job", "contract: guard-system-paths.md protected files are readable by every agent (DR 045 §10)")]
    [InlineData("Read", "dydo/index.md")]
    [InlineData("Read", "dydo.json")]
    [InlineData("Bash", "cat dydo/files-off-limits.md")]
    [InlineData("Bash", "head -n 5 dydo.json")]
    public async Task ProtectedFile_IsReadable(string tool, string target)
    {
        await InitProjectAsync("none");

        var payload = tool == "Bash" ? Bash(target) : FileTool(tool, target);
        (await GuardWithStdinAsync(payload)).AssertPreToolUseAllowed();
    }

    [Theory]
    [Trait("Job", "contract: guard-system-paths.md Edit, Write, NotebookEdit and Codex apply_patch on a protected file are refused (DR 045 §10); configuration.md NotebookEdit names it in notebook_path")]
    [InlineData("Edit", "dydo/index.md")]
    [InlineData("Write", "dydo/files-off-limits.md")]
    [InlineData("NotebookEdit", "dydo.json")]
    [InlineData("apply_patch", "dydo/index.md")]
    public async Task ProtectedFile_FileToolWrite_IsRefused(string tool, string target)
    {
        await InitProjectAsync("none");

        var payload = tool switch
        {
            "apply_patch" => ApplyPatch(TestDir, null, $"*** Update File: {target}", "@@", "-a", "+b"),
            "NotebookEdit" => Hook(tool, new { notebook_path = target, new_source = "x" }),
            _ => FileTool(tool, target),
        };
        var reason = (await GuardWithStdinAsync(payload)).AssertPreToolUseDenied();

        Assert.StartsWith(ProtectedRefusal, reason);
    }

    [Theory]
    [Trait("Job", "contract: guard-system-paths.md every shell operation that is not a read of a protected file is refused: write, delete, move, copy, permission change")]
    [InlineData("sed -i 's/a/b/' dydo/index.md")]
    [InlineData("echo broken > dydo/files-off-limits.md")]
    [InlineData("rm dydo.json")]
    [InlineData("mv other.md dydo/index.md")]
    [InlineData("cp evil.json dydo.json")]
    [InlineData("chmod 777 dydo.json")]
    public async Task ProtectedFile_ShellMutation_IsRefused(string command)
    {
        await InitProjectAsync("none");

        var reason = (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseDenied();

        Assert.StartsWith(ProtectedRefusal, reason);
    }

    [Theory]
    [Trait("Job", "contract: guard-system-paths.md dydo's own commands still rewrite what they manage; the tier stops hand edits, not dydo's tooling")]
    [InlineData("dydo index")]
    [InlineData("dydo fix")]
    public async Task DydoCommandRewritingAProtectedFile_Passes(string command)
    {
        await InitProjectAsync("none");

        (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseAllowed();
    }

    // ---- Code whose file operations the command text does not show ----

    [Theory]
    [Trait("Job", "contract: guard-system-paths.md inline interpreter code is refused whatever it touches")]
    [InlineData("python -c \"open('notes.md','w').write('x')\"")]
    [InlineData("node -e \"require('fs').writeFileSync('notes.md','x')\"")]
    [InlineData("perl -e 'print 1'")]
    public async Task InlineInterpreterCode_IsRefused(string command)
    {
        await InitProjectAsync("none");

        (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseDenied();
    }

    [Theory]
    [Trait("Job", "contract: guard-system-paths.md a Python program read from stdin is refused, also behind a runner's run subcommand")]
    [InlineData("python - <<'EOF'\nprint(1)\nEOF", true)]
    [InlineData("uv run python - <<'EOF'\nprint(1)\nEOF", true)]
    [InlineData("printf 'print(1)' | poetry run python3", true)]
    [InlineData("uv run python -m pytest", false)]
    public async Task PythonProgramOnStdin_IsRefused(string command, bool refused)
    {
        await InitProjectAsync("none");

        Assert.Equal(refused ? "deny" : "allow", Decision(await GuardWithStdinAsync(Bash(command))));
    }

    // The path a command after a cd names depends on that cd; dydo's own commands skip the refusal.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md a cd chained with another command is refused, since it breaks path analysis; skipped for dydo's own commands")]
    [InlineData("cd /tmp && ls", "deny")]
    [InlineData("cd /c/Users/User/Desktop/Projects && git diff --name-only", "deny")]
    [InlineData("cd tools", "allow")]
    [InlineData("cd tools && dydo check", "allow")]
    public async Task CdChainedWithACommand_IsRefused(string command, string decision)
    {
        await InitProjectAsync("none");

        var result = await GuardWithStdinAsync(Bash(command));

        Assert.Equal(decision, Decision(result));
        if (decision == "deny") Assert.StartsWith("BLOCKED: Don't chain cd", result.Stderr);
    }

    // ---- Host memory (DR 055) ----

    // {H} is the user's home. In the case's scratch folder: {X} is CODEX_HOME, {C} is
    // CLAUDE_CONFIG_DIR, and {U}, {P} and {A} the autoMemoryDirectory the user settings in {C}, the
    // project's committed settings and its local settings name. A patch applies from the project, or
    // from the cwd a row names; "apply_patch" updates the target, "apply_patch CRLF" too with the
    // line ends Codex uses on Windows, and Add, Delete and Move name it in that header. A row with an
    // agent id runs in the worker lane.
    [Theory]
    [Trait("Job", "contract: DR 055 every agent write to a host memory folder is refused, sub-agents' too: projects/*/memory and agent-memory* under any ~/.claude* profile and CLAUDE_CONFIG_DIR, the autoMemoryDirectory the user, project or local settings set, the project's .claude/agent-memory*, $CODEX_HOME/memories; a file beside one is not")]
    [InlineData("Write", "{H}/.claude/projects/my-proj/memory/MEMORY.md", null, true)]
    [InlineData("Write", "{H}/.claude-personal2/projects/p/memory/MEMORY.md", null, true)]
    [InlineData("Write", "{H}/.claude-personal2/agent-memory-local/x.md", null, true)]
    [InlineData("Write", "{H}/.claude/projects/p/session.jsonl", null, false)]
    [InlineData("Write", "{C}/projects/p/memory/MEMORY.md", null, true)]
    [InlineData("Write", "{C}/agent-memory/reviewer/MEMORY.md", null, true)]
    [InlineData("Write", "{A}/MEMORY.md", null, true)]
    [InlineData("Write", "{A}-other/MEMORY.md", null, false)]
    [InlineData("Write", "{U}/MEMORY.md", null, true)]
    [InlineData("Write", "{P}/MEMORY.md", null, true)]
    [InlineData("Edit", ".claude/agent-memory/reviewer/MEMORY.md", null, true)]
    [InlineData("apply_patch", "{X}/memories/note.md", null, true)]
    [InlineData("apply_patch CRLF", "{X}/memories/note.md", null, true)]
    [InlineData("apply_patch Add", "{X}/memories/new.md", null, true)]
    [InlineData("apply_patch Delete", "{X}/memories/old.md", null, true)]
    [InlineData("apply_patch Move", "{X}/memories/moved.md", null, true)]
    [InlineData("apply_patch", "memories/note.md", "{X}", true)]
    [InlineData("Write", "{X}/sessions/rollout.jsonl", null, false)]
    [InlineData("Bash", "rm .claude/agent-memory/reviewer/MEMORY.md", null, true)]
    [InlineData("Write", "{H}/.claude/projects/my-proj/memory/MEMORY.md", null, true, "wkr-1")]
    [InlineData("apply_patch", "memories/note.md", "{X}", true, "wkr-1")]
    [InlineData("Bash", "rm .claude/agent-memory/reviewer/MEMORY.md", null, true, "wkr-1")]
    public async Task HostMemoryWrite_IsRefusedOnlyInAMemoryFolder(
        string tool, string target, string? cwd, bool refused, string? agentId = null)
    {
        await InitProjectAsync("none");
        WriteFile(".claude/settings.json", MemorySettings("{P}"));
        WriteFile(".claude/settings.local.json", MemorySettings("{A}"));
        Directory.CreateDirectory(ClaudeConfigDir);
        File.WriteAllText(Expand("{C}/settings.json"), MemorySettings("{U}"));
        var path = Expand(target);
        var patchCwd = cwd == null ? TestDir : Expand(cwd);
        var payload = tool switch
        {
            "Bash" => Bash(path, agentId),
            "apply_patch Add" => ApplyPatch(patchCwd, agentId, $"*** Add File: {path}", "+x"),
            "apply_patch Delete" => ApplyPatch(patchCwd, agentId, $"*** Delete File: {path}"),
            "apply_patch Move" => ApplyPatch(patchCwd, agentId, "*** Update File: notes.md", $"*** Move to: {path}", "@@", "-a", "+b"),
            "apply_patch" or "apply_patch CRLF" => ApplyPatchWith(tool == "apply_patch" ? "\n" : "\r\n",
                patchCwd, agentId, $"*** Update File: {path}", "@@", "-a", "+b"),
            _ => FileTool(tool, path, agentId),
        };
        var result = await GuardWithStdinAsync(payload);

        if (refused) Assert.StartsWith("BLOCKED: Agents do not write host memory (DR 055).", result.AssertPreToolUseDenied());
        else result.AssertPreToolUseAllowed();
    }

    [Fact]
    [Trait("Job", "contract: DR 055 Codex memory is $CODEX_HOME/memories, ~/.codex/memories when CODEX_HOME is unset")]
    public async Task HostMemoryWrite_WithoutCodexHome_IsRefusedInTheDefaultCodexFolder()
    {
        await InitProjectAsync("none");
        Environment.SetEnvironmentVariable("CODEX_HOME", null);

        var reason = (await GuardWithStdinAsync(FileTool("Write", Expand("{H}/.codex/memories/note.md"))))
            .AssertPreToolUseDenied();

        Assert.StartsWith("BLOCKED: Agents do not write host memory (DR 055).", reason);
    }

    // The guard reads autoMemoryDirectory from the Claude settings. A project settings file it
    // cannot read names no extra folder and opens none, whichever way the read fails: it does not
    // parse, a lone surrogate escape throws once its name is read, or the file cannot be opened.
    [Theory]
    [Trait("Job", "contract: DR 055 a write to a host memory folder is refused whatever state the Claude settings are in")]
    [InlineData("malformed settings")]
    [InlineData("lone surrogate escape")]
    [InlineData("settings that cannot be opened")]
    public async Task HostMemoryWrite_WithUnreadableClaudeSettings_IsStillRefused(string state)
    {
        await InitProjectAsync("none");
        var settings = Path.Combine(TestDir, ".claude", "settings.json");
        WriteFile(".claude/settings.json", state switch
        {
            "malformed settings" => "{\"autoMemoryDirectory\":",
            "lone surrogate escape" => """{"\uD800":0}""",
            _ => "{}",
        });

        CommandResult result;
        using (state == "settings that cannot be opened" ? MakeUnopenable(settings) : null)
            result = await GuardWithStdinAsync(FileTool("Write", Expand("{X}/memories/note.md")));

        Assert.StartsWith("BLOCKED: Agents do not write host memory (DR 055).", result.AssertPreToolUseDenied());
    }

    [Theory]
    [Trait("Job", "contract: DR 055 host memory folders stay readable, past the off-limits patterns, sub-agents' reads too")]
    [InlineData("Read", "{H}/.claude/projects/my-proj/memory/MEMORY.md")]
    [InlineData("Read", "{X}/memories/secrets.json")]
    [InlineData("Bash", "cat .claude/agent-memory/reviewer/MEMORY.md")]
    [InlineData("Read", "{X}/memories/secrets.json", "wkr-1")]
    public async Task HostMemoryRead_Passes(string tool, string target, string? agentId = null)
    {
        await InitProjectAsync("none");

        var path = Expand(target);
        (await GuardWithStdinAsync(tool == "Bash" ? Bash(path, agentId) : FileTool(tool, path, agentId))).AssertPreToolUseAllowed();
    }

    // {H} is the home the guard reads, the case's scratch home off Windows (HostIsolation).
    private string Expand(string template) => template
        .Replace("{H}", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).Replace('\\', '/'))
        .Replace("{A}", $"{HostScratch}/notes-memory")
        .Replace("{U}", $"{HostScratch}/user-memory")
        .Replace("{P}", $"{HostScratch}/project-memory")
        .Replace("{C}", ClaudeConfigDir)
        .Replace("{X}", CodexHome);

    // Serialized, not interpolated: a temp folder may hold any character a path can, a quote too.
    private string MemorySettings(string folder) =>
        new JsonObject { ["autoMemoryDirectory"] = Expand(folder) }.ToJsonString();
}

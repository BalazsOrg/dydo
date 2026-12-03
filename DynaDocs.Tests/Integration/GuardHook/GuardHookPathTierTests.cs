namespace DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// The two path tiers of dydo/files-off-limits.md, the code whose file operations the guard cannot
/// see, and the host memory folders (dydo/understand/guard-system-paths.md, DR 045 §10, DR 055).
/// </summary>
[Collection("Integration")]
public sealed class GuardHookPathTierTests : GuardHookCaseBase
{
    // ---- Off-limits ----

    [Theory]
    [Trait("Job", "contract: guard-system-paths.md off-limits blocks every operation: read, write, search, bash")]
    [InlineData("Read", ".env")]
    [InlineData("Write", "config/secrets.json")]
    [InlineData("Grep", ".env")]
    [InlineData("Glob", "deploy/server.pem")]
    [InlineData("Bash", "cat .env")]
    [InlineData("PowerShell", "Get-Content config/secrets.json")]
    public async Task OffLimitsPath_IsRefusedForEveryOperation(string tool, string target)
    {
        await InitProjectAsync("none");

        var payload = tool switch
        {
            "Bash" or "PowerShell" => Hook(tool, new { command = target }),
            "Grep" or "Glob" => Hook(tool, new { path = target, pattern = "*" }),
            _ => FileTool(tool, target),
        };
        var reason = (await GuardWithStdinAsync(payload)).AssertPreToolUseDenied();

        Assert.Contains("off-limits", reason);
    }

    // A project's off-limits file that lists nothing still leaves dydo's machine state closed. A
    // path through '..' names the same file.
    [Theory]
    [Trait("Job", "contract: guard-system-paths.md the hardcoded dydo/_system/** is off-limits whatever the file lists")]
    [InlineData("Read", "dydo/_system/.local/last-validation")]
    [InlineData("Write", "dydo/_system/types.json")]
    [InlineData("Glob", "src/../dydo/_system/types.json")]
    [InlineData("Read", "src/../dydo/_system/types.json")]
    public async Task DydoSystemState_IsOffLimitsWithAnEmptyOffLimitsFile(string tool, string target)
    {
        await InitProjectAsync("none");
        WriteFile("dydo/files-off-limits.md", "# Files Off-Limits\n\nNothing listed.\n");

        var payload = tool == "Glob" ? Hook(tool, new { path = target, pattern = "*" }) : FileTool(tool, target);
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

    // {H} is the user's home; {X} is CODEX_HOME and {A} the autoMemoryDirectory the project's
    // settings name, both in a scratch folder. A patch applies from the project, or from the cwd a
    // row names; "apply_patch CRLF" ends its lines as Codex on Windows does.
    [Theory]
    [Trait("Job", "contract: DR 055 every agent write to a host memory folder is refused: projects/*/memory and agent-memory* under any ~/.claude* profile, the autoMemoryDirectory, the project's .claude/agent-memory*, $CODEX_HOME/memories; a folder beside one is not")]
    [InlineData("Write", "{H}/.claude/projects/my-proj/memory/MEMORY.md", null, true)]
    [InlineData("Write", "{H}/.claude-personal2/projects/p/memory/MEMORY.md", null, true)]
    [InlineData("Write", "{A}/MEMORY.md", null, true)]
    [InlineData("Write", "{A}-other/MEMORY.md", null, false)]
    [InlineData("Edit", ".claude/agent-memory/reviewer/MEMORY.md", null, true)]
    [InlineData("apply_patch", "{X}/memories/note.md", null, true)]
    [InlineData("apply_patch CRLF", "{X}/memories/note.md", null, true)]
    [InlineData("apply_patch", "memories/note.md", "{X}", true)]
    [InlineData("Bash", "rm .claude/agent-memory/reviewer/MEMORY.md", null, true)]
    public async Task HostMemoryWrite_IsRefusedOnlyInAMemoryFolder(string tool, string target, string? cwd, bool refused)
    {
        await InitProjectAsync("none");

        await WithCodexHome(async codexHome =>
        {
            WriteFile(".claude/settings.local.json", $$"""{ "autoMemoryDirectory": "{{Expand("{A}", codexHome)}}" }""");
            var path = Expand(target, codexHome);
            var payload = tool switch
            {
                "Bash" => Bash(path),
                "apply_patch" or "apply_patch CRLF" => ApplyPatchWith(tool == "apply_patch" ? "\n" : "\r\n",
                    cwd == null ? TestDir : Expand(cwd, codexHome), null, $"*** Update File: {path}", "@@", "-a", "+b"),
                _ => FileTool(tool, path),
            };
            var result = await GuardWithStdinAsync(payload);

            if (refused) Assert.StartsWith("BLOCKED: Agents do not write host memory (DR 055).", result.AssertPreToolUseDenied());
            else result.AssertPreToolUseAllowed();
            return 0;
        });
    }

    [Theory]
    [Trait("Job", "contract: DR 055 host memory folders stay readable, past the off-limits patterns")]
    [InlineData("Read", "{H}/.claude/projects/my-proj/memory/MEMORY.md")]
    [InlineData("Read", "{X}/memories/secrets.json")]
    [InlineData("Bash", "cat .claude/agent-memory/reviewer/MEMORY.md")]
    public async Task HostMemoryRead_Passes(string tool, string target)
    {
        await InitProjectAsync("none");

        await WithCodexHome(async codexHome =>
        {
            var path = Expand(target, codexHome);
            (await GuardWithStdinAsync(tool == "Bash" ? Bash(path) : FileTool(tool, path))).AssertPreToolUseAllowed();
            return 0;
        });
    }

    private static string Expand(string template, string codexHome) => template
        .Replace("{H}", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).Replace('\\', '/'))
        .Replace("{A}", $"{codexHome}/notes-memory")
        .Replace("{X}", codexHome);

    private static async Task<T> WithCodexHome<T>(Func<string, Task<T>> body)
    {
        var saved = Environment.GetEnvironmentVariable("CODEX_HOME");
        var scratch = Directory.CreateTempSubdirectory("dydo-codex-home-").FullName.Replace('\\', '/');
        Environment.SetEnvironmentVariable("CODEX_HOME", scratch);
        try
        {
            return await body(scratch);
        }
        finally
        {
            Environment.SetEnvironmentVariable("CODEX_HOME", saved);
            Directory.Delete(scratch, recursive: true);
        }
    }
}

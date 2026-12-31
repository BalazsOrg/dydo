namespace DynaDocs.Tests.Integration.GuardHook;

using System.Text.Json.Nodes;
using Dytest.TestTags;

[Collection("Integration")]
public sealed partial class GuardHookPathTierTests : GuardHookCaseBase
{
    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md off-limits blocks a file tool or known shell command naming the path; guard-system-hook.md the path tiers apply to every caller, sub-agents included")]
    [Trait("Job", "contract: guard-system-paths.md off-limits blocks a file tool or known shell command naming the path; guard-system-hook.md the path tiers apply to every caller, sub-agents included")]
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

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md the hardcoded dydo/_system/** is off-limits whatever the file lists; guard-system-hook.md the path tiers apply to every caller")]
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
        Assert.Contains("no exceptions", reason);
        Assert.DoesNotContain("Configure exceptions", reason);
        (await GuardWithStdinAsync(FileTool("Read", ".env"))).AssertPreToolUseAllowed();
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md matching is case-insensitive on every platform")]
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
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md the whitelist carves exceptions to the configured patterns, never to the hardcoded ones")]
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

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a malformed dydo.json read as absent sent the guard to the default root's off-limits file, so a project with a custom root lost its off-limits; an explicit null member did the same, or threw where the guard allows; a root that cannot name a folder, or runs through a file, failed the off-limits lookup, which read as no file; a dydo.json not in UTF-8 decoded to another root")]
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
        else
        {
            Assert.StartsWith("BLOCKED: dydo guard could not initialize (dydo.json", reason);
            Assert.Contains("ask the user to repair it before retrying", reason);
        }
    }

    [Fact]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("the root check threw on an empty structure.root, so the guard refused every call in a valid project; the guard read an empty root as the project folder while docs discovery read it as dydo")]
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

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md protected files are readable by every agent (DR 045 §10)")]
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
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md Edit, Write, NotebookEdit and Codex apply_patch on a protected file are refused (DR 045 §10); configuration.md NotebookEdit names it in notebook_path")]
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
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md every shell operation that is not a read of a protected file is refused: write, delete, move, copy, permission change")]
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
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md dydo's own commands still rewrite what they manage; the tier stops hand edits, not dydo's tooling")]
    [Trait("Job", "contract: guard-system-paths.md dydo's own commands still rewrite what they manage; the tier stops hand edits, not dydo's tooling")]
    [InlineData("dydo index")]
    [InlineData("dydo fix")]
    public async Task DydoCommandRewritingAProtectedFile_Passes(string command)
    {
        await InitProjectAsync("none");

        (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseAllowed();
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md inline interpreter code is refused whatever it touches")]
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
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md a Python program read from stdin is refused, also behind a runner's run subcommand")]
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

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md a cd chained with another command is refused, since it breaks path analysis; skipped for dydo's own commands")]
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
}

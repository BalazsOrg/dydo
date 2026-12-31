namespace DynaDocs.Tests.Integration.GuardHook;

using System.Text.Json.Nodes;
using Dytest.TestTags;

public sealed partial class GuardHookPathTierTests
{
    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("DR 055 every agent write to a host memory folder is refused, sub-agents' too: projects/*/memory and agent-memory* under any ~/.claude* profile and CLAUDE_CONFIG_DIR, the autoMemoryDirectory the user, project or local settings set, the project's .claude/agent-memory*, $CODEX_HOME/memories; a file beside one is not")]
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
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("DR 055 Codex memory is $CODEX_HOME/memories, ~/.codex/memories when CODEX_HOME is unset")]
    [Trait("Job", "contract: DR 055 Codex memory is $CODEX_HOME/memories, ~/.codex/memories when CODEX_HOME is unset")]
    public async Task HostMemoryWrite_WithoutCodexHome_IsRefusedInTheDefaultCodexFolder()
    {
        await InitProjectAsync("none");
        Environment.SetEnvironmentVariable("CODEX_HOME", null);

        var reason = (await GuardWithStdinAsync(FileTool("Write", Expand("{H}/.codex/memories/note.md"))))
            .AssertPreToolUseDenied();

        Assert.StartsWith("BLOCKED: Agents do not write host memory (DR 055).", reason);
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("DR 055 a write to a host memory folder is refused whatever state the Claude settings are in")]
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
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("DR 055 host memory folders stay readable, past the off-limits patterns, sub-agents' reads too")]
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

    private string Expand(string template) => template
        .Replace("{H}", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).Replace('\\', '/'))
        .Replace("{A}", $"{HostScratch}/notes-memory")
        .Replace("{U}", $"{HostScratch}/user-memory")
        .Replace("{P}", $"{HostScratch}/project-memory")
        .Replace("{C}", ClaudeConfigDir)
        .Replace("{X}", CodexHome);

    private string MemorySettings(string folder) =>
        new JsonObject { ["autoMemoryDirectory"] = Expand(folder) }.ToJsonString();
}

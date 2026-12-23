namespace DynaDocs.Tests.Integration.GuardShell;

using System.Text.Json.Nodes;

/// <summary>
/// Host memory through the shell (DR 055, dydo/understand/guard-system-paths.md): every shell
/// operation a command names that can change a file in a host memory folder is refused, in the
/// top-level lane and the worker lane, and reading one passes.
/// </summary>
/// <remarks>
/// In a row, ~ is the user's home as the command names it; the guard expands it. {C} is
/// CLAUDE_CONFIG_DIR and {X} CODEX_HOME, both in the case's scratch folder; {U}, {P} and {A} are the
/// autoMemoryDirectory the user settings in {C}, the project's committed settings and its local
/// settings name, scratch folders too. A scratch path is quoted as one bash word, so a redirection,
/// which ends its target at a space, names only a ~ or project path.
/// </remarks>
[Collection("Integration")]
public sealed class GuardShellHostMemoryTests : GuardShellFileCaseBase
{
    [Theory]
    [Trait("Job", "contract: DR 055 an agent's shell write to a host memory folder is refused, in the top-level and the worker lane: projects/*/memory and agent-memory* under ~/.claude, any ~/.claude* profile and CLAUDE_CONFIG_DIR, the autoMemoryDirectory the user, project or local settings set, the project's .claude/agent-memory*, $CODEX_HOME/memories")]
    [InlineData("echo x > ~/.claude/projects/my-proj/memory/MEMORY.md", null)]
    [InlineData("echo x > ~/.claude/agent-memory/reviewer/MEMORY.md", null)]
    [InlineData("echo x > ~/.claude-personal2/projects/p/memory/MEMORY.md", null)]
    [InlineData("echo x > ~/.claude-personal2/agent-memory-local/x.md", null)]
    [InlineData("tee {C}/projects/p/memory/MEMORY.md", null)]
    [InlineData("tee {C}/agent-memory/reviewer/MEMORY.md", null)]
    [InlineData("tee {U}/MEMORY.md", null)]
    [InlineData("tee {P}/MEMORY.md", null)]
    [InlineData("tee {A}/MEMORY.md", null)]
    [InlineData("echo x > .claude/agent-memory/reviewer/MEMORY.md", null)]
    [InlineData("echo x > .claude/agent-memory-local/x.md", null)]
    [InlineData("tee {X}/memories/note.md", null)]
    [InlineData("echo x > notes/../.claude/agent-memory/x.md", null)]
    [InlineData("echo x > ~/.claude/projects/p/x/../memory/MEMORY.md", null)]
    [InlineData("echo x > ~/.claude/projects/my-proj/memory/MEMORY.md", "wkr-1")]
    [InlineData("echo x > ~/.claude-personal2/agent-memory-local/x.md", "wkr-1")]
    [InlineData("tee {C}/projects/p/memory/MEMORY.md", "wkr-1")]
    [InlineData("tee {U}/MEMORY.md", "wkr-1")]
    [InlineData("echo x > .claude/agent-memory/reviewer/MEMORY.md", "wkr-1")]
    [InlineData("tee {X}/memories/note.md", "wkr-1")]
    public async Task ShellWriteToEachHostMemoryFolder_IsRefused(string template, string? agentId)
    {
        await InitWithMemorySettingsAsync();

        var reason = await AssertRefusedTwiceAsync("Bash", Expand(template), agentId);

        Assert.Contains("DR 055", reason);
    }

    // Every kind of change the shell names: a write, an edit in place, a delete, a move in or away, a
    // copy in (by its last path, by the flag that names its destination, separate or after =, or by
    // robocopy's second path), a permission change.
    [Theory]
    [Trait("Job", "contract: DR 055 and guard-system-bash.md part 5 every extracted operation that can change a host memory file is refused - write, delete, move either way, copy in, permission change - in the top-level and the worker lane")]
    [InlineData("Bash", "tee -a .claude/agent-memory/r/MEMORY.md", null)]
    [InlineData("Bash", "touch ~/.claude/agent-memory/r/MEMORY.md", null)]
    [InlineData("Bash", "sed -i 's/a/b/' ~/.claude/projects/p/memory/MEMORY.md", null)]
    [InlineData("Bash", "rm ~/.claude/projects/p/memory/MEMORY.md", null)]
    [InlineData("Bash", "mv notes.md .claude/agent-memory/r/MEMORY.md", null)]
    [InlineData("Bash", "mv .claude/agent-memory/r/MEMORY.md notes.md", null)]
    [InlineData("Bash", "cp notes.md ~/.claude/projects/p/memory/MEMORY.md", null)]
    [InlineData("Bash", "cp -t {X}/memories notes.md", null)]
    [InlineData("Bash", "cp --target-directory=.claude/agent-memory/r notes.md", null)]
    [InlineData("PowerShell", "robocopy src .claude/agent-memory/r note.md", null)]
    [InlineData("Bash", "cp --target-directory=.claude/agent-memory/r notes.md", "wkr-1")]
    [InlineData("PowerShell", "robocopy src .claude/agent-memory/r note.md", "wkr-1")]
    [InlineData("Bash", "chmod 600 {X}/memories/note.md", null)]
    [InlineData("Bash", "ls; rm {X}/memories/note.md", null)]
    [InlineData("Bash", "bash -c \"rm .claude/agent-memory/r/MEMORY.md\"", null)]
    [InlineData("PowerShell", "Set-Content .claude/agent-memory/r/MEMORY.md x", null)]
    [InlineData("PowerShell", "Remove-Item ~/.claude/projects/p/memory/MEMORY.md", null)]
    [InlineData("PowerShell", "Copy-Item -Destination .claude/agent-memory/r/MEMORY.md notes.md", null)]
    [InlineData("PowerShell", "Move-Item .claude/agent-memory/r/MEMORY.md notes.md", null)]
    [InlineData("Bash", "mv .claude/agent-memory/r/MEMORY.md notes.md", "wkr-1")]
    [InlineData("Bash", "cp notes.md ~/.claude/projects/p/memory/MEMORY.md", "wkr-1")]
    [InlineData("PowerShell", "Copy-Item -Destination .claude/agent-memory/r/MEMORY.md notes.md", "wkr-1")]
    public async Task EveryShellChangeToHostMemory_IsRefused(string tool, string template, string? agentId)
    {
        await InitWithMemorySettingsAsync();

        var reason = await AssertRefusedTwiceAsync(tool, Expand(template), agentId);

        Assert.Contains("DR 055", reason);
    }

    // Host memory stays readable past the off-limits patterns: a read, and a copy out, which only
    // reads its source. A file beside a memory folder is no memory at all.
    [Theory]
    [Trait("Job", "contract: DR 055 and guard-system-paths.md host memory folders are readable through the shell, past the off-limits patterns, a copy out of one included, in both lanes; a write beside a memory folder is no memory write")]
    [InlineData("Bash", "cat ~/.claude/projects/my-proj/memory/MEMORY.md", null)]
    [InlineData("Bash", "head -n 5 .claude/agent-memory/r/MEMORY.md", null)]
    [InlineData("Bash", "grep -n lesson {X}/memories/note.md", null)]
    [InlineData("Bash", "cat {X}/memories/secrets.json", null)]
    [InlineData("Bash", "cp ~/.claude/projects/p/memory/MEMORY.md notes.md", null)]
    [InlineData("PowerShell", "Get-Content .claude/agent-memory/r/MEMORY.md", null)]
    [InlineData("PowerShell", "Copy-Item .claude/agent-memory/r/MEMORY.md -Destination notes.md", null)]
    [InlineData("Bash", "cat {X}/memories/secrets.json", "wkr-1")]
    [InlineData("Bash", "cp .claude/agent-memory/r/MEMORY.md notes.md", "wkr-1")]
    [InlineData("Bash", "echo x > ~/.claude/projects/p/session.jsonl", null)]
    [InlineData("Bash", "echo x > ~/.claude/projects/p/memory/../session.jsonl", null)]
    [InlineData("Bash", "tee {C}/projects/p/session.jsonl", null)]
    [InlineData("Bash", "tee {U}-other/MEMORY.md", null)]
    [InlineData("Bash", "tee {X}/sessions/rollout.jsonl", null)]
    [InlineData("Bash", "echo x > .claude/agents/reviewer.md", null)]
    [InlineData("Bash", "tee {X}/sessions/rollout.jsonl", "wkr-1")]
    public async Task HostMemoryRead_OrAWriteBesideIt_Passes(string tool, string template, string? agentId)
    {
        await InitWithMemorySettingsAsync();

        (await ShellCallAsync(tool, Expand(template), agentId)).AssertPreToolUseAllowed();
    }

    [Fact]
    [Trait("Job", "contract: DR 055 Codex memory is $CODEX_HOME/memories, ~/.codex/memories when CODEX_HOME is unset, through the shell too")]
    public async Task ShellWriteToTheDefaultCodexMemory_WithoutCodexHome_IsRefused()
    {
        await InitWithMemorySettingsAsync();
        Environment.SetEnvironmentVariable("CODEX_HOME", null);

        var reason = await AssertRefusedTwiceAsync("Bash", "echo x > ~/.codex/memories/note.md");

        Assert.Contains("DR 055", reason);
    }

    private async Task InitWithMemorySettingsAsync()
    {
        await InitWithTiersAsync();
        WriteFile(".claude/settings.json", MemorySettings($"{HostScratch}/project-memory"));
        WriteFile(".claude/settings.local.json", MemorySettings($"{HostScratch}/local-memory"));
        WriteInScratch($"{ClaudeConfigDir}/settings.json", MemorySettings($"{HostScratch}/user-memory"));
    }

    private string Expand(string template) => ExpandOne(ExpandOne(ExpandOne(ExpandOne(ExpandOne(template,
        "{C}", ClaudeConfigDir), "{X}", CodexHome), "{U}", $"{HostScratch}/user-memory"),
        "{P}", $"{HostScratch}/project-memory"), "{A}", $"{HostScratch}/local-memory");

    // A token and the rest of its word become one quoted bash word: {U}-other/MEMORY.md included.
    private static string ExpandOne(string template, string token, string folder)
    {
        var at = template.IndexOf(token, StringComparison.Ordinal);
        if (at < 0) return template;
        var end = template.IndexOf(' ', at);
        end = end < 0 ? template.Length : end;
        var word = folder + template[(at + token.Length)..end];
        return template[..at] + BashWord(word) + template[end..];
    }

    // Serialized, not interpolated: a temp folder may hold any character a path can, a quote too.
    private static string MemorySettings(string folder) =>
        new JsonObject { ["autoMemoryDirectory"] = folder }.ToJsonString();

    // The case writes outside its project only into its own scratch folder. The check reads the
    // path in both separators, so neither spelling can name a folder outside the scratch.
    private void WriteInScratch(string path, string content)
    {
        var full = Path.GetFullPath(path);
        var scratch = Path.GetFullPath(HostScratch).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        Assert.StartsWith(scratch, full, StringComparison.Ordinal);
        Assert.StartsWith(scratch.Replace('\\', '/'), full.Replace('\\', '/'), StringComparison.Ordinal);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, content);
    }
}

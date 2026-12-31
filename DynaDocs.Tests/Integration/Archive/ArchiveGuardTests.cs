namespace DynaDocs.Tests.Integration.Archive;

using DynaDocs.Tests.Integration.GuardHook;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class ArchiveGuardTests : GuardHookCaseBase
{
    private const string Worker = "archive-worker";

    private static readonly string[] Lanes =
        ["claude-bash", "claude-bash-worker", "claude-powershell", "codex-shell", "codex-exec", "codex-exec-worker", "codex-argv"];

    public static TheoryData<string, string> ArchiveCommands => Cross(
        "dydo archive branch topic",
        "dydo archive branch topic --remote origin --dry-run",
        "dydo archive worktree ../tree",
        "dydo archive worktree ../tree --dry-run",
        "dydo archive list",
        "dydo archive restore 20261217T000000Z-id",
        "dydo archive restore 20261217T000000Z-id --branch restored --path ../back --remote");

    public static TheoryData<string, string> RawDeletions => Cross(
        "git branch -D topic",
        "git branch -d -f topic",
        "git branch --delete --force topic",
        "git branch --force --delete topic",
        "git branch -df topic",
        "git update-ref -d refs/heads/topic",
        "git push origin --delete topic",
        "git push origin -d topic",
        "git push origin :refs/heads/topic",
        "git push origin +:refs/heads/topic",
        "git push --prune origin",
        "git push --mirror origin",
        "git worktree remove tree",
        "git worktree remove --force tree",
        "git worktree remove -f tree",
        "git -C repo branch -D topic",
        "git -c core.bare=false push origin :refs/heads/topic",
        "/usr/bin/git --git-dir=repo push origin +:refs/heads/topic",
        "git --git-dir repo update-ref -d refs/heads/topic",
        "git --no-pager worktree remove tree",
        "git --work-tree=. branch -D topic",
        "dydo archive list && git branch -D topic",
        "dydo archive list; git push --mirror origin",
        "dydo archive list || git worktree remove tree",
        "echo done | git push origin --delete topic");

    public static TheoryData<string, string> NonDeletions => Cross(
        "git branch -d topic",
        "git branch --delete topic",
        "git -C repo branch -d topic",
        "git push origin topic",
        "git push origin HEAD:refs/heads/topic",
        "git update-ref refs/heads/topic HEAD",
        "git worktree list",
        "git worktree add ../tree topic");

    [Theory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md Archive-before-delete guard (archive, list and restore pass for agents and subagents)")]
    [Trait("Job", "contract: guard-system-enforcement.md Archive-before-delete guard (archive, list and restore pass for agents and subagents)")]
    [MemberData(nameof(ArchiveCommands))]
    public async Task ArchiveCommands_Pass(string lane, string command)
    {
        await InitProjectAsync();

        var result = await GuardWithStdinAsync(Payload(lane, command));

        Assert.True(result.IsPreToolUseAllowed, $"{lane}: {command} was refused: {result.Stdout}{result.Stderr}");
    }

    [Theory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md Archive-before-delete guard (raw deletion forms refused with an archive command hint)")]
    [Trait("Job", "contract: guard-system-enforcement.md Archive-before-delete guard (raw deletion forms refused with an archive command hint)")]
    [MemberData(nameof(RawDeletions))]
    public async Task RawDeletion_IsRefusedWithAnArchiveHint(string lane, string command)
    {
        await InitProjectAsync();

        var result = await GuardWithStdinAsync(Payload(lane, command));

        Assert.False(result.IsPreToolUseAllowed, $"{lane}: {command} was allowed");
        Assert.Contains("dydo archive", result.AssertPreToolUseDenied());
    }

    [Theory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md Archive-before-delete guard (nonforced git branch -d stays allowed; twins: the same verbs without a deletion form)")]
    [Trait("Job", "contract: guard-system-enforcement.md Archive-before-delete guard (nonforced git branch -d stays allowed; twins: the same verbs without a deletion form)")]
    [MemberData(nameof(NonDeletions))]
    public async Task NonforcedDelete_AndTheSameVerbsWithoutDeletion_Pass(string lane, string command)
    {
        await InitProjectAsync();

        var result = await GuardWithStdinAsync(Payload(lane, command));

        Assert.True(result.IsPreToolUseAllowed, $"{lane}: {command} was refused: {result.Stdout}{result.Stderr}");
    }

    private static TheoryData<string, string> Cross(params string[] commands)
    {
        var data = new TheoryData<string, string>();
        foreach (var lane in Lanes)
            foreach (var command in commands)
                if (lane != "codex-argv" || !IsCompound(command))
                    data.Add(lane, command);
        return data;
    }

    private static bool IsCompound(string command) => command.Contains("&&") || command.Contains("||") || command.Contains(';') || command.Contains('|');

    private static string Payload(string lane, string command) => lane switch
    {
        "claude-bash" => Hook("Bash", new { command }),
        "claude-bash-worker" => Hook("Bash", new { command }, Worker),
        "claude-powershell" => Hook("PowerShell", new { command }),
        "codex-shell" => Hook("shell_command", new { command }, codex: true),
        "codex-exec" => Hook("exec", new { command = new[] { "bash", "-lc", command } }, codex: true),
        "codex-exec-worker" => Hook("exec", new { command = new[] { "bash", "-lc", command } }, Worker, codex: true),
        "codex-argv" => Hook("local_shell", new { command = command.Split(' ') }, codex: true),
        _ => throw new ArgumentOutOfRangeException(nameof(lane), lane, null),
    };
}

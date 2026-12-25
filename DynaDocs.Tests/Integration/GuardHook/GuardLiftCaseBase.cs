namespace DynaDocs.Tests.Integration.GuardHook;

using DynaDocs.Commands;

/// <summary>
/// A case of <c>dydo guard lift</c> at the hook: a git repository holding a fresh project, the lift the
/// user makes in it, and the record that lift leaves in the git common dir.
/// </summary>
public abstract class GuardLiftCaseBase : GuardHookCaseBase
{
    protected string Record => Path.Combine(TestDir, ".git", "dydo", "guard-lift.log");

    protected string RecordFolder => Path.Combine(TestDir, ".git", "dydo");

    protected async Task InitRepoAsync()
    {
        await InitProjectAsync("none");
        Git(TestDir, "init", "-b", "main");
        Git(TestDir, "config", "user.name", "Test");
        Git(TestDir, "config", "user.email", "test@example.com");
        Git(TestDir, "config", "commit.gpgsign", "false");
        Git(TestDir, "add", "-A");
        Git(TestDir, "commit", "-m", "seed");
    }

    protected static void Git(string directory, params string[] args) => PushedRepository.Git(directory, args);

    /// <summary>Codex's shell call, run in <paramref name="workdir"/>.</summary>
    protected static string CodexShell(string command, string workdir) =>
        Hook("shell_command", new { command, workdir }, codex: true);

    /// <summary>The user's <c>dydo guard lift</c>, at <paramref name="at"/> (now by default).</summary>
    protected async Task LiftAsync(string? path, DateTimeOffset? at = null, int minutes = 30)
    {
        string[] args = path == null ? [$"{minutes}"] : [$"{minutes}", path];
        (await RunAsync(GuardLiftCommand.Create(new FixedClock(at ?? DateTimeOffset.UtcNow)), args)).AssertSuccess();
    }

    protected string Payload(string tool, string target, string? agentId) => tool switch
    {
        "apply_patch" => ApplyPatch(TestDir, agentId, $"*** Update File: {target}", "@@", "-a", "+b"),
        "NotebookEdit" => Hook(tool, new { notebook_path = target, new_source = "x" }, agentId),
        "Grep" => Hook(tool, new { path = target, pattern = "*" }, agentId),
        "Bash" or "PowerShell" => Hook(tool, new { command = target }, agentId),
        "shell_command" => Hook(tool, new { command = target }, agentId, codex: true),
        _ => FileTool(tool, target, agentId),
    };

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}

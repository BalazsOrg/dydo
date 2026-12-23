namespace DynaDocs.Tests.Integration.GuardShell;

using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// A shell command as each caller hands it to <c>dydo guard</c>, for the cases that decide which
/// reading the guard takes (dydo/understand/guard-system-bash.md, PowerShell's reading). A lane is
/// a hook tool name, or one of the callers named below.
/// </summary>
public abstract class ShellReadingCaseBase : GuardHookCaseBase
{
    /// <summary>Claude's Bash tool as Claude Code's installed hook calls it, with <c>--host claude</c>: bash's reading on every platform.</summary>
    protected const string ClaudeBash = "Claude Bash";

    /// <summary>A Codex shell call whose argv envelope runs the script in pwsh: <c>["pwsh", "-Command", script]</c>.</summary>
    protected const string CodexPwsh = "Codex pwsh";

    /// <summary>A Codex shell call whose argv envelope runs the script in bash: <c>["bash", "-lc", script]</c>.</summary>
    protected const string CodexBash = "Codex bash";

    /// <summary>A native sub-agent's Bash call (it carries <c>agent_id</c>), as Claude Code's hook calls it: the worker lane.</summary>
    protected const string WorkerClaudeBash = "Worker Claude Bash";

    /// <summary>A native sub-agent's PowerShell call: the worker lane.</summary>
    protected const string WorkerPowerShell = "Worker PowerShell";

    private const string WorkerId = "wkr-1";

    protected const string BypassRefusal = "bypass patterns";
    protected const string DangerousRefusal = "Dangerous command pattern";

    // On Linux and macOS a Codex call is read by the user's login shell. A Codex row is run under both,
    // so neither the machine's SHELL nor a caller's decides it.
    private static readonly string[] UserShells = ["/bin/bash", "/usr/bin/pwsh"];

    protected Task<CommandResult> CallAsync(string lane, string command) => lane switch
    {
        ClaudeBash => GuardWithStdinAsync(Bash(command), "--host", "claude"),
        WorkerClaudeBash => GuardWithStdinAsync(Bash(command, WorkerId), "--host", "claude"),
        WorkerPowerShell => GuardWithStdinAsync(Hook("PowerShell", new { command }, WorkerId)),
        CodexPwsh => GuardWithStdinAsync(Hook("shell_command", new { command = new[] { "pwsh", "-Command", command } }, codex: true)),
        CodexBash => GuardWithStdinAsync(Hook("shell_command", new { command = new[] { "bash", "-lc", command } }, codex: true)),
        _ => GuardWithStdinAsync(Hook(lane, new { command })),
    };

    /// <summary>The call is refused, and the identical retry too, each time by a refusal that names <paramref name="kind"/>.</summary>
    protected async Task RefusedOnEveryAttemptAsync(string lane, string command, string kind)
    {
        await UnderEachUserShell(lane, async () =>
        {
            for (var attempt = 0; attempt < 2; attempt++)
            {
                var reason = (await CallAsync(lane, command)).AssertPreToolUseDenied();
                Assert.True(reason.Contains(kind, StringComparison.OrdinalIgnoreCase), $"{lane} refused, but not as `{kind}`:\n{reason}");
            }
        });
    }

    protected async Task AllowedAsync(string lane, string command) =>
        await UnderEachUserShell(lane, async () => (await CallAsync(lane, command)).AssertPreToolUseAllowed());

    private static async Task UnderEachUserShell(string lane, Func<Task> act)
    {
        if (lane is not (CodexPwsh or CodexBash))
        {
            await act();
            return;
        }

        var saved = Environment.GetEnvironmentVariable("SHELL");
        try
        {
            foreach (var shell in UserShells)
            {
                Environment.SetEnvironmentVariable("SHELL", shell);
                await act();
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable("SHELL", saved);
        }
    }
}

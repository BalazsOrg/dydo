namespace DynaDocs.Tests.Integration.GuardShell;

using DynaDocs.Tests.Integration.GuardHook;

public abstract class ShellReadingCaseBase : GuardHookCaseBase
{
    protected const string ClaudeBash = "Claude Bash";

    protected const string CodexPwsh = "Codex pwsh";

    protected const string CodexBash = "Codex bash";

    protected const string WorkerClaudeBash = "Worker Claude Bash";

    protected const string WorkerPowerShell = "Worker PowerShell";

    private const string WorkerId = "wkr-1";

    protected const string BypassRefusal = "bypass patterns";
    protected const string DangerousRefusal = "Dangerous command pattern";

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

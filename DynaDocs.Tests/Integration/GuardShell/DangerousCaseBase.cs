namespace DynaDocs.Tests.Integration.GuardShell;

using DynaDocs.Tests.Integration.GuardHook;

public abstract class DangerousCaseBase : GuardHookCaseBase
{
    protected static readonly string[] EveryCaller = ["Bash", "PowerShell", "Codex", "Worker"];

    private const string DangerousWord = "dangerous";

    private const string BashShell = "/opt/dydo-test/bin/bash";

    protected Task<CommandResult> ShellCallAsync(string lane, string command) => lane switch
    {
        "Bash" => GuardWithStdinAsync(Hook("Bash", new { command }), "--host", "claude"),
        "PowerShell" => GuardWithStdinAsync(Hook("PowerShell", new { command })),
        "Codex" => CodexCallAsync(command),
        "Worker" => GuardWithStdinAsync(Hook("Bash", new { command }, agentId: "worker-1"), "--host", "claude"),
        _ => throw new ArgumentOutOfRangeException(nameof(lane), lane, "unknown lane"),
    };

    private async Task<CommandResult> CodexCallAsync(string command)
    {
        var saved = Environment.GetEnvironmentVariable("SHELL");
        Environment.SetEnvironmentVariable("SHELL", BashShell);
        try
        {
            return await GuardWithStdinAsync(Hook("shell_command", new { command }, codex: true));
        }
        finally
        {
            Environment.SetEnvironmentVariable("SHELL", saved);
        }
    }

    protected async Task<string> AssertDangerousRefusalOnEveryAttempt(string lane, string command)
    {
        var reasons = new List<string>();
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var result = await ShellCallAsync(lane, command);
            Assert.False(result.IsPreToolUseAllowed, $"{lane} allowed `{command}` on try {attempt + 1}\nStderr: {result.Stderr}");
            var reason = result.AssertPreToolUseDenied();
            Assert.True(reason.StartsWith("BLOCKED:", StringComparison.Ordinal)
                && reason.Contains(DangerousWord, StringComparison.OrdinalIgnoreCase),
                $"{lane} refused `{command}` on try {attempt + 1}, but not as a dangerous command:\n{reason}");
            reasons.Add(reason);
        }
        Assert.Equal(reasons[0], reasons[1]);
        return reasons[0];
    }

    protected void UseOwnCheckout()
    {
        File.AppendAllText(Path.Combine(TestDir, ".gitignore"), "\n/origin.git/\n");
        PushedRepository.Create(TestDir, Path.Combine(TestDir, "origin.git"));
    }

    protected async Task AssertAllowed(string lane, string command)
    {
        var result = await ShellCallAsync(lane, command);
        Assert.True(result.IsPreToolUseAllowed,
            $"{lane} refused the look-alike `{command}`: exit {result.ExitCode}\nStdout: {result.Stdout}\nStderr: {result.Stderr}");
    }

    protected static TheoryData<string, string> Rows(IEnumerable<string> lanes, params string[] commands)
    {
        var data = new TheoryData<string, string>();
        foreach (var lane in lanes)
            foreach (var command in commands)
                data.Add(lane, command);
        return data;
    }
}

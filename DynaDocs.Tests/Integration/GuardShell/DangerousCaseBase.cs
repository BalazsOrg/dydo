namespace DynaDocs.Tests.Integration.GuardShell;

using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// The dangerous-command rules as an agent's shell call meets them (guard-system-bash.md part 1,
/// guard-system-denylist.md): hook JSON on stdin, the answer read from the exit code, stdout and
/// stderr. A lane is the caller that sends the call:
/// <list type="bullet">
/// <item><c>Bash</c>: Claude's Bash tool through its installed hook (<c>--host claude</c>), read as
/// bash on every platform.</item>
/// <item><c>PowerShell</c>: Claude's PowerShell tool, read as pwsh on every platform.</item>
/// <item><c>Codex</c>: Codex's <c>shell_command</c> tool. Its shell is PowerShell on Windows and
/// the user's shell elsewhere, so the lane pins <c>SHELL</c> to bash for the call; only rows that
/// read alike in both shells use it.</item>
/// <item><c>Worker</c>: the Bash lane from a native sub-agent (<c>agent_id</c>), the guard's other
/// route to the shell rules.</item>
/// </list>
/// </summary>
public abstract class DangerousCaseBase : GuardHookCaseBase
{
    /// <summary>Every caller kind a dangerous rule binds (guard-system-hook.md: every caller, every time).</summary>
    protected static readonly string[] EveryCaller = ["Bash", "PowerShell", "Codex", "Worker"];

    // The spec names the layer "Dangerous pattern detection"; its refusal says so.
    private const string DangerousWord = "dangerous";

    // Not a real login shell path on purpose: the guard reads only its file name.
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

    /// <summary>
    /// The dangerous-command refusal: a deny on the first try and on the identical retry, whose
    /// reason is the dangerous layer's, not a path tier's or a nudge's. Returns the reason.
    /// </summary>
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

    /// <summary>
    /// Makes the case's project a clean checkout pushed to a bare origin inside it. git finds it
    /// before any tree above the project, so no ancestor's origin/HEAD or state decides a push or PR
    /// call the guard reads git for (DYD-3466).
    /// </summary>
    protected void UseOwnCheckout()
    {
        File.AppendAllText(Path.Combine(TestDir, ".gitignore"), "\n/origin.git/\n");
        PushedRepository.Create(TestDir, Path.Combine(TestDir, "origin.git"));
    }

    /// <summary>A look-alike the rules let through: the call is allowed outright.</summary>
    protected async Task AssertAllowed(string lane, string command)
    {
        var result = await ShellCallAsync(lane, command);
        Assert.True(result.IsPreToolUseAllowed,
            $"{lane} refused the look-alike `{command}`: exit {result.ExitCode}\nStdout: {result.Stdout}\nStderr: {result.Stderr}");
    }

    /// <summary>Rows of (lane, command): each command in each lane.</summary>
    protected static TheoryData<string, string> Rows(IEnumerable<string> lanes, params string[] commands)
    {
        var data = new TheoryData<string, string>();
        foreach (var lane in lanes)
            foreach (var command in commands)
                data.Add(lane, command);
        return data;
    }
}

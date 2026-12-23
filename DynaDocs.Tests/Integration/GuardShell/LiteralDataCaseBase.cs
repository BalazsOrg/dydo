namespace DynaDocs.Tests.Integration.GuardShell;

using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// A shell call through the hook, answered as the host reads it, for the bypass rule, the
/// literal-data bodies and the single-quoted <c>sed</c>/<c>printf</c>/<c>echo</c> line relief
/// (dydo/understand/guard-system-bash.md Layer 2 part 4). Each case starts from a fresh
/// <c>dydo init</c> project with scratch homes (<see cref="GuardHookCaseBase"/>).
/// </summary>
public abstract class LiteralDataCaseBase : GuardHookCaseBase
{
    /// <summary>
    /// The call is refused on the first try and again on the identical retry, so the refusal is hard.
    /// Returns the first refusal's reason.
    /// </summary>
    protected async Task<string> AssertRefusedOnEveryAttempt(string payload)
    {
        await InitProjectAsync();

        var reason = (await GuardWithStdinAsync(payload)).AssertPreToolUseDenied();
        (await GuardWithStdinAsync(payload)).AssertPreToolUseDenied();
        return reason;
    }

    protected Task<string> AssertRefusedOnEveryAttempt(string tool, string command, string? agentId = null) =>
        AssertRefusedOnEveryAttempt(Hook(tool, new { command }, agentId));

    /// <summary>
    /// The bypass rule's refusal: the write the call would make cannot be verified (part 4). The
    /// reason names verification and no path tier, so a tier refusal of the same call does not pass.
    /// </summary>
    protected async Task AssertUnverifiableWriteRefused(string payload)
    {
        var reason = await AssertRefusedOnEveryAttempt(payload);

        Assert.Contains("verif", reason, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(ProtectedRefusal, reason);
        Assert.DoesNotContain(OffLimitsRefusal, reason);
    }

    protected Task AssertUnverifiableWriteRefused(string tool, string command, string? agentId = null) =>
        AssertUnverifiableWriteRefused(Hook(tool, new { command }, agentId));

    /// <summary>The call is allowed on the first try, so no warn nudge or refusal met it.</summary>
    protected async Task<CommandResult> AssertAllowed(string payload)
    {
        await InitProjectAsync();

        var result = await GuardWithStdinAsync(payload);

        result.AssertPreToolUseAllowed();
        return result;
    }

    protected Task<CommandResult> AssertAllowed(string tool, string command, string? agentId = null) =>
        AssertAllowed(Hook(tool, new { command }, agentId));

    /// <summary>
    /// Codex's shell tool handing its script to pwsh as an argv envelope, from a caller the guard
    /// reads as bash (#295, DYD-422 split seat D).
    /// </summary>
    protected string PwshEnvelope(string script) =>
        Hook("shell_command", new { command = new[] { "pwsh", "-Command", script }, workdir = TestDir }, cwd: TestDir, codex: true);
}

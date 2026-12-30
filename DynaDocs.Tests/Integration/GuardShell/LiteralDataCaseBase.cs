namespace DynaDocs.Tests.Integration.GuardShell;

using DynaDocs.Tests.Integration.GuardHook;

public abstract class LiteralDataCaseBase : GuardHookCaseBase
{
    protected async Task<string> AssertRefusedOnEveryAttempt(string payload)
    {
        await InitProjectAsync();

        var reason = (await GuardWithStdinAsync(payload)).AssertPreToolUseDenied();
        (await GuardWithStdinAsync(payload)).AssertPreToolUseDenied();
        return reason;
    }

    protected Task<string> AssertRefusedOnEveryAttempt(string tool, string command, string? agentId = null) =>
        AssertRefusedOnEveryAttempt(Hook(tool, new { command }, agentId));

    protected async Task AssertUnverifiableWriteRefused(string payload)
    {
        var reason = await AssertRefusedOnEveryAttempt(payload);

        Assert.Contains("verif", reason, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(ProtectedRefusal, reason);
        Assert.DoesNotContain(OffLimitsRefusal, reason);
    }

    protected Task AssertUnverifiableWriteRefused(string tool, string command, string? agentId = null) =>
        AssertUnverifiableWriteRefused(Hook(tool, new { command }, agentId));

    protected async Task<CommandResult> AssertAllowed(string payload)
    {
        await InitProjectAsync();

        var result = await GuardWithStdinAsync(payload);

        result.AssertPreToolUseAllowed();
        return result;
    }

    protected Task<CommandResult> AssertAllowed(string tool, string command, string? agentId = null) =>
        AssertAllowed(Hook(tool, new { command }, agentId));

    protected string PwshEnvelope(string script) =>
        Hook("shell_command", new { command = new[] { "pwsh", "-Command", script }, workdir = TestDir }, cwd: TestDir, codex: true);
}

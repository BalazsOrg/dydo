namespace DynaDocs.Tests.Integration.GuardShell;

using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// A shell call through the hook, answered as the host reads it, for the bypass rule and the
/// literal-data relief (dydo/understand/guard-system-bash.md Layer 2 part 4). Each case starts from a
/// fresh <c>dydo init</c> project with scratch homes (<see cref="GuardHookCaseBase"/>).
/// </summary>
public abstract class LiteralDataCaseBase : GuardHookCaseBase
{
    /// <summary>
    /// The call is refused on the first try and again on the identical retry, so the refusal is hard.
    /// Returns the first refusal's reason.
    /// </summary>
    protected async Task<string> AssertRefusedOnEveryAttempt(string tool, string command, string? agentId = null)
    {
        await InitProjectAsync();
        var payload = Hook(tool, new { command }, agentId);

        var reason = (await GuardWithStdinAsync(payload)).AssertPreToolUseDenied();
        (await GuardWithStdinAsync(payload)).AssertPreToolUseDenied();
        return reason;
    }

    /// <summary>
    /// The bypass rule's refusal: the write the call would make cannot be verified (part 4). The
    /// reason names verification and no path tier, so a tier refusal of the same call does not pass.
    /// </summary>
    protected async Task AssertUnverifiableWriteRefused(string tool, string command, string? agentId = null)
    {
        var reason = await AssertRefusedOnEveryAttempt(tool, command, agentId);

        Assert.Contains("verif", reason, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(ProtectedRefusal, reason);
        Assert.DoesNotContain(OffLimitsRefusal, reason);
    }

    /// <summary>The call is allowed on the first try, so no warn nudge or refusal met it.</summary>
    protected async Task<CommandResult> AssertAllowed(string tool, string command, string? agentId = null)
    {
        await InitProjectAsync();

        var result = await GuardWithStdinAsync(Hook(tool, new { command }, agentId));

        result.AssertPreToolUseAllowed();
        return result;
    }
}

namespace DynaDocs.Tests.Integration.GuardShell;

using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// Command nudges met through a shell tool call (dydo/understand/guard-system-bash.md part 2;
/// guard-system-nudges.md). Each case configures its own nudges with test-owned patterns and
/// messages, so an expected refusal names text no production file holds.
/// </summary>
public abstract class ShellNudgeCaseBase : GuardHookCaseBase
{
    /// <summary>A warn nudge on the word <c>zap-it</c> wherever it stands.</summary>
    protected const string ZapPattern = @"\bzap-it\b";
    protected const string ZapWarning = "Zap needs a second look.";

    /// <summary>
    /// A Claude shell tool call, Bash or PowerShell. No row sends a Codex shell tool: its dialect
    /// would follow the runner's <c>SHELL</c> (L4 owns that reading).
    /// </summary>
    protected static string Shell(string tool, string command, string? agentId = null) =>
        Hook(tool, new { command }, agentId);

    /// <summary>
    /// The first try and the identical retry of one call: "warned" when the first is refused with
    /// <paramref name="message"/> and the retry passes, "passed" when both pass without it, and
    /// "refused" when both are refused without it. Anything else fails the case with the answers.
    /// </summary>
    protected async Task<string> Meet(string payload, string message, params string[] guardArgs)
    {
        var first = await GuardWithStdinAsync(payload, guardArgs);
        var retry = await GuardWithStdinAsync(payload, guardArgs);
        var named = first.Stderr.Contains(message);
        var namedOnRetry = retry.Stderr.Contains(message);
        var answer = (Decision(first), Decision(retry), named, namedOnRetry) switch
        {
            ("deny", "allow", true, _) => "warned",
            ("allow", "allow", false, false) => "passed",
            ("deny", "deny", false, false) => "refused",
            _ => null
        };
        Assert.True(answer != null,
            $"first {Decision(first)}, retry {Decision(retry)}, message named {named}, on retry {namedOnRetry}\nfirst: {first.Stderr}\nretry: {retry.Stderr}");
        return answer!;
    }

    /// <summary>The names in the folder a warn's pass-through marker lives in (guard-system-nudges.md).</summary>
    protected string[] MarkerFolder()
    {
        var folder = Path.Combine(TestDir, "dydo", "_system", ".local");
        return Directory.Exists(folder)
            ? [.. Directory.EnumerateFileSystemEntries(folder).Select(Path.GetFileName).Order(StringComparer.Ordinal)!]
            : [];
    }
}

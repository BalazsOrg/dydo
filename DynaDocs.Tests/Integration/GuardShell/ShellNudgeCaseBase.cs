namespace DynaDocs.Tests.Integration.GuardShell;

using DynaDocs.Tests.Integration.GuardHook;

public abstract class ShellNudgeCaseBase : GuardHookCaseBase
{
    protected const string ZapPattern = @"\bzap-it\b";
    protected const string ZapWarning = "Zap needs a second look.";

    protected static string Shell(string tool, string command, string? agentId = null) =>
        Hook(tool, new { command }, agentId);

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

    protected string[] MarkerFolder()
    {
        var folder = Path.Combine(TestDir, "dydo", "_system", ".local");
        return Directory.Exists(folder)
            ? [.. Directory.EnumerateFileSystemEntries(folder).Select(Path.GetFileName).Order(StringComparer.Ordinal)!]
            : [];
    }
}

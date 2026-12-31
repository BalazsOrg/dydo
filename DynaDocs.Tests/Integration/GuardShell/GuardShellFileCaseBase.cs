namespace DynaDocs.Tests.Integration.GuardShell;

using DynaDocs.Tests.Integration.GuardHook;

public abstract class GuardShellFileCaseBase : GuardHookCaseBase
{
    protected const string Tiers = """
        # Files Off-Limits

        ## Off-Limits

        ```
        .env*
        **/secrets.json
        **/vault/**
        file?.cs
        Commands/*
        ```

        ## Protected Patterns

        ```
        dydo/index.md
        dydo/files-off-limits.md
        docs/charter.md
        ```

        ## Whitelist

        ```
        .env.example
        **/vault/public/**
        dydo/_system/**
        dydo.json
        ```
        """;

    protected async Task InitWithTiersAsync()
    {
        await InitProjectAsync("none");
        WriteFile("dydo/files-off-limits.md", Tiers);
    }

    protected Task<CommandResult> ShellCallAsync(string tool, string command, string? agentId = null) => tool switch
    {
        "Bash" => GuardWithStdinAsync(Hook("Bash", new { command }, agentId), "--host", "claude"),
        "PowerShell" => GuardWithStdinAsync(Hook("PowerShell", new { command }, agentId)),
        _ => throw new ArgumentException($"No shell tool named {tool}", nameof(tool)),
    };

    protected async Task<string> AssertRefusedTwiceAsync(string tool, string command, string? agentId = null)
    {
        var first = (await ShellCallAsync(tool, command, agentId)).AssertPreToolUseDenied();
        var retry = (await ShellCallAsync(tool, command, agentId)).AssertPreToolUseDenied();
        Assert.Equal(first, retry);
        return first;
    }

    protected static void AssertOffLimits(string reason, string pattern, string? path = null)
    {
        Assert.Contains("off-limits", reason);
        Assert.Contains($"Pattern: {pattern}", reason);
        if (path != null) Assert.Contains($"Path: {path}", reason);
    }

    protected static string BashWord(string path)
    {
        var native = OperatingSystem.IsWindows() ? path.Replace('\\', '/') : path;
        return "'" + native.Replace("'", "'\\''") + "'";
    }
}

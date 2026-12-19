namespace DynaDocs.Tests.Integration.GuardShell;

using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// A shell command as an agent's hook call hands it to <c>dydo guard</c>, against path tiers the case
/// writes itself (dydo/understand/guard-system-bash.md part 5, guard-system-paths.md). A Bash call
/// comes through Claude Code's installed hook, <c>--host claude</c>, so bash's reading decides it on
/// every platform; a PowerShell call is read as PowerShell. A row with an agent id runs in the worker
/// lane, a native sub-agent's call.
/// </summary>
public abstract class GuardShellFileCaseBase : GuardHookCaseBase
{
    /// <summary>
    /// The case's own tiers, so no expected pattern comes from the file dydo ships: five off-limits
    /// patterns, a whitelist that lists a configured pattern and two system paths, and one protected
    /// path of the case's own beside dydo's.
    /// </summary>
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

    /// <summary>A fresh project whose off-limits file holds <see cref="Tiers"/>.</summary>
    protected async Task InitWithTiersAsync()
    {
        await InitProjectAsync("none");
        WriteFile("dydo/files-off-limits.md", Tiers);
    }

    /// <summary>The call a host's shell tool makes: Bash through Claude's hook, or PowerShell.</summary>
    protected Task<CommandResult> ShellCallAsync(string tool, string command, string? agentId = null) => tool switch
    {
        "Bash" => GuardWithStdinAsync(Hook("Bash", new { command }, agentId), "--host", "claude"),
        "PowerShell" => GuardWithStdinAsync(Hook("PowerShell", new { command }, agentId)),
        _ => throw new ArgumentException($"No shell tool named {tool}", nameof(tool)),
    };

    /// <summary>The refusal, asserted hard: the identical retry is refused with the same reason.</summary>
    protected async Task<string> AssertRefusedTwiceAsync(string tool, string command, string? agentId = null)
    {
        var first = (await ShellCallAsync(tool, command, agentId)).AssertPreToolUseDenied();
        var retry = (await ShellCallAsync(tool, command, agentId)).AssertPreToolUseDenied();
        Assert.Equal(first, retry);
        return first;
    }

    /// <summary>
    /// An off-limits refusal in the form guard-system-paths.md gives it: the tier named, the path
    /// and the pattern that matched.
    /// </summary>
    protected static void AssertOffLimits(string reason, string pattern, string? path = null)
    {
        Assert.Contains("off-limits", reason);
        Assert.Contains($"Pattern: {pattern}", reason);
        if (path != null) Assert.Contains($"Path: {path}", reason);
    }

    /// <summary>
    /// <paramref name="path"/> as one word of a bash command line: single-quoted, any quote in it
    /// closed, escaped and reopened, so a temp folder holding a space, a quote or a backslash names
    /// the same path. Off Windows a backslash is a filename character and stays; on Windows it is a
    /// separator and becomes a slash, which the guard reads alike.
    /// </summary>
    protected static string BashWord(string path)
    {
        var native = OperatingSystem.IsWindows() ? path.Replace('\\', '/') : path;
        return "'" + native.Replace("'", "'\\''") + "'";
    }
}

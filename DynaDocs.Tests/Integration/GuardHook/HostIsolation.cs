namespace DynaDocs.Tests.Integration.GuardHook;

using DynaDocs.Services;

/// <summary>
/// Keeps the machine out of a guard case. Outside its project the guard reads the Claude user
/// settings in CLAUDE_CONFIG_DIR (~/.claude when unset), matches paths against the user's home and
/// CODEX_HOME, reads GH_REPO for the repository a PR call names, reads SHELL off Windows for the
/// shell a Codex call runs in (pinned to bash; a case needing another sets its own after these), and runs git, which reads the
/// user's git config (under HOME, or XDG_CONFIG_HOME) and every inherited GIT_* variable. A case
/// gets a fresh scratch folder for its homes, in the parent it is given (<see cref="FixtureRoot.Path"/>
/// for every case), and the rest cleared, so no developer profile, runner environment or root's home
/// decides a row.
/// </summary>
internal sealed class HostIsolation : IDisposable
{
    public HostIsolation(string parent)
    {
        // A backslash is a separator only on Windows; off it, it is a legal character of the path.
        var scratch = FixtureRoot.CreateFolder(parent, "dydo-host-");
        Scratch = OperatingSystem.IsWindows() ? scratch.Replace('\\', '/') : scratch;
        try
        {
            Directory.CreateDirectory(Home);
        }
        catch
        {
            Dispose();
            throw;
        }
        var variables = new Dictionary<string, string?>
        {
            ["HOME"] = Home,
            ["CLAUDE_CONFIG_DIR"] = ClaudeConfigDir,
            ["CODEX_HOME"] = CodexHome,
            ["XDG_CONFIG_HOME"] = null,
            ["GH_REPO"] = null,
        };
        // Off Windows a Codex shell call runs in the user's SHELL; on Windows Codex runs PowerShell whatever it holds.
        if (!OperatingSystem.IsWindows())
            variables["SHELL"] = "/bin/bash";
        foreach (var name in Environment.GetEnvironmentVariables().Keys.Cast<string>())
            if (name.StartsWith("GIT_", StringComparison.OrdinalIgnoreCase))
                variables[name] = null;
        Variables = variables;
    }

    public string Scratch { get; }

    /// <summary>HOME: the user's home off Windows, and git's on every platform.</summary>
    public string Home => $"{Scratch}/home";

    public string ClaudeConfigDir => $"{Scratch}/claude-config";

    public string CodexHome => $"{Scratch}/codex";

    /// <summary>Each variable the case sets, or clears where the value is null.</summary>
    public IReadOnlyDictionary<string, string?> Variables { get; }

    /// <summary>
    /// Deletes the scratch folder. A case may build git repositories in it, whose objects git marks
    /// read-only on Windows, which a recursive Directory.Delete refuses; links are removed, never followed.
    /// </summary>
    public void Dispose() => LinkSafeDelete.DeleteTree(Scratch);
}

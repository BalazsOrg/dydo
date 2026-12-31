namespace DynaDocs.Tests.Integration.GuardHook;

using DynaDocs.Services;

internal sealed class HostIsolation : IDisposable
{
    public HostIsolation(string parent)
    {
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
        if (!OperatingSystem.IsWindows())
            variables["SHELL"] = "/bin/bash";
        foreach (var name in Environment.GetEnvironmentVariables().Keys.Cast<string>())
            if (name.StartsWith("GIT_", StringComparison.OrdinalIgnoreCase))
                variables[name] = null;
        Variables = variables;
    }

    public string Scratch { get; }

    public string Home => $"{Scratch}/home";

    public string ClaudeConfigDir => $"{Scratch}/claude-config";

    public string CodexHome => $"{Scratch}/codex";

    public IReadOnlyDictionary<string, string?> Variables { get; }

    public void Dispose() => LinkSafeDelete.DeleteTree(Scratch);
}

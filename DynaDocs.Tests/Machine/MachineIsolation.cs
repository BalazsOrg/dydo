namespace DynaDocs.Tests.Machine;

using DynaDocs.Services;
using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// A scratch machine for one case of the modes, completions and clean area. Every input those
/// commands read from the user's machine is swapped before anything runs, and restored on dispose
/// and on a failed setup:
/// <list type="bullet">
/// <item><c>HOME</c> is a scratch folder, so the machine mode store (local application data, which is
/// <c>~/.local/share</c> off Windows once <c>XDG_DATA_HOME</c> is cleared), the shell profiles init
/// writes and T3's worktree root <c>~/.t3/worktrees</c> all land in scratch;</item>
/// <item>every <c>XDG_*</c> base folder and every <c>GIT_*</c> variable is cleared, git reads an empty
/// global config in scratch and no system config;</item>
/// <item><c>SHELL</c> names no shell unless a case picks one, so init detects no profile.</item>
/// </list>
/// The scratch folder is allocated under <see cref="FixtureRoot"/>, which refuses a temp folder
/// below a dydo.json. Windows keeps local application data and the user profile in known folders no
/// variable moves, so a case that would reach them there takes the explicit root instead.
/// </summary>
internal sealed class MachineIsolation : IDisposable
{
    public const string NoShell = "dydo-test-no-shell";

    // BASH_ENV and ENV name a startup file a non-interactive bash or sh runs, --norc or not.
    private static readonly string[] Cleared =
        ["XDG_DATA_HOME", "XDG_CONFIG_HOME", "XDG_STATE_HOME", "XDG_CACHE_HOME", "XDG_RUNTIME_DIR", "BASH_ENV", "ENV"];

    private readonly Dictionary<string, string?> _saved =
        new(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
    private readonly string _directory = Environment.CurrentDirectory;

    public MachineIsolation(string prefix)
    {
        Scratch = FixtureRoot.CreateFolder(prefix);
        Home = Path.Combine(Scratch, "home");
        GlobalConfig = Path.Combine(Scratch, "gitconfig");
        try
        {
            Directory.CreateDirectory(Home);
            File.WriteAllText(GlobalConfig, "");
            foreach (var name in Environment.GetEnvironmentVariables().Keys.Cast<string>()
                         .Where(name => name.StartsWith("GIT_", StringComparison.OrdinalIgnoreCase)))
                Set(name, null);
            foreach (var name in Cleared)
                Set(name, null);
            Set("HOME", Home);
            Set("SHELL", NoShell);
            Set("GIT_CONFIG_GLOBAL", GlobalConfig);
            Set("GIT_CONFIG_NOSYSTEM", "1");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public string Scratch { get; }

    public string Home { get; }

    public string GlobalConfig { get; }

    /// <summary>Sets a variable for the rest of the case; dispose restores its value from before the case.</summary>
    public void Set(string name, string? value)
    {
        _saved.TryAdd(name, Environment.GetEnvironmentVariable(name));
        Environment.SetEnvironmentVariable(name, value);
    }

    public string Folder(string name) => Directory.CreateDirectory(Path.Combine(Scratch, name)).FullName;

    /// <summary>
    /// Runs a test class's own setup after this isolation is in force. xUnit disposes no instance
    /// whose constructor threw, so a setup that throws disposes the isolation before rethrowing.
    /// </summary>
    public void Setup(Action setup)
    {
        try
        {
            setup();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        Environment.CurrentDirectory = _directory;
        foreach (var (name, value) in _saved)
            Environment.SetEnvironmentVariable(name, value);
        _saved.Clear();
        LinkSafeDelete.DeleteTree(Scratch);
    }
}

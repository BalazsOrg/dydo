namespace DynaDocs.Tests.Machine;

using DynaDocs.Services;
using DynaDocs.Tests.Integration.GuardHook;

internal sealed class MachineIsolation : IDisposable
{
    public const string NoShell = "dydo-test-no-shell";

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

    public void Set(string name, string? value)
    {
        _saved.TryAdd(name, Environment.GetEnvironmentVariable(name));
        Environment.SetEnvironmentVariable(name, value);
    }

    public string Folder(string name) => Directory.CreateDirectory(Path.Combine(Scratch, name)).FullName;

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

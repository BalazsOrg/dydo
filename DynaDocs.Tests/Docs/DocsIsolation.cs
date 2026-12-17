namespace DynaDocs.Tests.Docs;

using DynaDocs.Services;

internal sealed class DocsIsolation : IDisposable
{
    public const string NoShell = "dydo-test-no-shell";

    private readonly Dictionary<string, string?> _saved = [];

    public DocsIsolation(string scratch)
    {
        Home = Directory.CreateDirectory(Path.Combine(scratch, "home")).FullName;
        GlobalConfig = Path.Combine(scratch, "gitconfig");
        File.WriteAllText(GlobalConfig, "");
        Git = new Dictionary<string, string>
        {
            ["GIT_CONFIG_GLOBAL"] = GlobalConfig,
            ["GIT_CONFIG_NOSYSTEM"] = "1",
        };
        try
        {
            foreach (var name in Environment.GetEnvironmentVariables().Keys.Cast<string>()
                         .Where(name => name.StartsWith("GIT_", StringComparison.OrdinalIgnoreCase)))
                Set(name, null);
            Set("XDG_CONFIG_HOME", null);
            Set("HOME", Home);
            Set("SHELL", NoShell);
            foreach (var (name, value) in Git)
                Set(name, value);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public string Home { get; }

    public string GlobalConfig { get; }

    public IReadOnlyDictionary<string, string> Git { get; }

    public GitResult Run(string directory, params string[] args)
    {
        var result = GitRunner.RunIsolated(directory, Git, args);
        Assert.True(result.Ok, $"git {string.Join(' ', args)}: {result.Error}");
        return result;
    }

    public void Dispose()
    {
        foreach (var (name, value) in _saved)
            Environment.SetEnvironmentVariable(name, value);
        _saved.Clear();
    }

    private void Set(string name, string? value)
    {
        _saved.TryAdd(name, Environment.GetEnvironmentVariable(name));
        Environment.SetEnvironmentVariable(name, value);
    }
}

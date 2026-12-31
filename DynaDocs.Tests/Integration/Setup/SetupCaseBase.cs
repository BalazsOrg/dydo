namespace DynaDocs.Tests.Integration.Setup;

using System.Text;
using System.Text.Json.Nodes;
using DynaDocs.Commands;
using DynaDocs.Tests.Integration.GuardHook;

public abstract class SetupCaseBase : IntegrationTestBase, IAsyncLifetime
{
    protected const string NoShell = "dydo-test-no-shell";

    private readonly Dictionary<string, string?> _saved = [];
    private HostIsolation? _host;

    protected SetupCaseBase() : base(FixtureRoot.Path)
    {
    }

    protected string Home => (_host ?? throw new InvalidOperationException("The case has not started.")).Home;

    protected string ProjectName => Path.GetFileName(TestDir);

    public Task InitializeAsync()
    {
        var foreign = FixtureRoot.ConfigsDeciding(TestDir).Union(FixtureRoot.ConfigsDeciding(Environment.CurrentDirectory)).ToList();
        Assert.True(foreign.Count == 0, $"A dydo.json above the case's project would decide it: {string.Join(", ", foreign)}");

        _host = new HostIsolation(FixtureRoot.Path);
        foreach (var (name, value) in _host.Variables)
            SetVariable(name, value);
        SetVariable("SHELL", NoShell);
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        if (Directory.Exists(TestDir))
            Environment.CurrentDirectory = TestDir;
        foreach (var (name, value) in _saved)
            Environment.SetEnvironmentVariable(name, value);
        _host?.Dispose();
        return Task.CompletedTask;
    }

    protected void SetVariable(string name, string? value)
    {
        _saved.TryAdd(name, Environment.GetEnvironmentVariable(name));
        Environment.SetEnvironmentVariable(name, value);
    }

    protected Task<CommandResult> DydoAsync(params string[] args) => RunAsync(DydoRootCommand.Create(), args);

    protected async Task<CommandResult> InitAsync(string integration, params string[] extra)
    {
        var result = await DydoAsync(["init", integration, .. extra]);
        result.AssertSuccess();
        return result;
    }

    protected string PathOf(string relative) => Path.Combine(TestDir, relative);

    protected bool Exists(string relative) => File.Exists(PathOf(relative)) || Directory.Exists(PathOf(relative));

    protected byte[] Bytes(string relative) => File.ReadAllBytes(PathOf(relative));

    protected JsonNode Json(string relative) =>
        JsonNode.Parse(ReadFile(relative)) ?? throw new InvalidOperationException($"{relative} holds JSON null");

    protected void WriteText(string relative, string content) => WriteBytes(relative, new UTF8Encoding(false).GetBytes(content));

    protected void WriteBytes(string relative, byte[] content)
    {
        var path = PathOf(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
    }

    protected Dictionary<string, byte[]> Snapshot() =>
        Directory.EnumerateFiles(TestDir, "*", SearchOption.AllDirectories)
            .ToDictionary(f => Path.GetRelativePath(TestDir, f).Replace('\\', '/'), File.ReadAllBytes);

    protected void AssertUnchanged(Dictionary<string, byte[]> before, CommandResult result)
    {
        var after = Snapshot();
        var changed = before.Keys.Union(after.Keys)
            .Where(k => !before.TryGetValue(k, out var b) || !after.TryGetValue(k, out var a) || !a.AsSpan().SequenceEqual(b))
            .ToList();
        Assert.True(changed.Count == 0,
            $"Expected the project unchanged; changed: {string.Join(", ", changed)}\nexit {result.ExitCode}\n{result.Stdout}\n{result.Stderr}");
    }

    protected static List<string> HookCommands(JsonNode settings, string eventName) =>
        settings["hooks"]?[eventName]?.AsArray()
            .Select(entry => string.Join(" + ", entry!["hooks"]!.AsArray().Select(h => (string?)h!["command"])))
            .ToList() ?? [];

    protected static string? MatcherOf(JsonNode settings, string eventName, string command) =>
        settings["hooks"]?[eventName]?.AsArray()
            .FirstOrDefault(entry => entry!["hooks"]!.AsArray().Any(h => (string?)h!["command"] == command))?["matcher"]?.GetValue<string>();

    protected async Task<string> RunningVersionAsync()
    {
        var result = await DydoAsync("version");
        result.AssertSuccess();
        var match = System.Text.RegularExpressions.Regex.Match(result.Stdout, @"\d+\.\d+\.\d+(?:-[0-9A-Za-z.]+)?");
        Assert.True(match.Success, $"dydo version printed no release: {result.Stdout}");
        return match.Value;
    }
}

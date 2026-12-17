namespace DynaDocs.Tests.Integration.Setup;

using System.Text;
using System.Text.Json.Nodes;
using DynaDocs.Commands;
using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// Project setup as a user meets it: <c>dydo init</c>, <c>adopt</c>, <c>validate</c> and
/// <c>version</c> through the root command, the answer read from the exit code, the output and the
/// files left in the project. Each case gets its own empty project under <see cref="FixtureRoot"/>
/// (no <c>dydo.json</c> above it), scratch homes (<see cref="HostIsolation"/>), and a <c>SHELL</c>
/// no profile detection knows, so init's completion step writes no profile outside the case.
/// </summary>
public abstract class SetupCaseBase : IntegrationTestBase, IAsyncLifetime
{
    /// <summary>A SHELL value naming no shell dydo knows: init appends no completion line.</summary>
    protected const string NoShell = "dydo-test-no-shell";

    private readonly Dictionary<string, string?> _saved = [];
    private HostIsolation? _host;

    // A temp folder FixtureRoot refuses throws in this argument, before anything is allocated.
    protected SetupCaseBase() : base(FixtureRoot.Path)
    {
    }

    /// <summary>The scratch HOME, outside the project.</summary>
    protected string Home => (_host ?? throw new InvalidOperationException("The case has not started.")).Home;

    /// <summary>The project folder's name, which init substitutes into the entry point.</summary>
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
        // A row may leave the process in its scratch HOME, which Windows will not delete while it is
        // the working directory; the project folder stays until the base disposal restores the original.
        if (Directory.Exists(TestDir))
            Environment.CurrentDirectory = TestDir;
        foreach (var (name, value) in _saved)
            Environment.SetEnvironmentVariable(name, value);
        _host?.Dispose();
        return Task.CompletedTask;
    }

    /// <summary>Sets a process variable for this case; disposal restores its value from before the case.</summary>
    protected void SetVariable(string name, string? value)
    {
        _saved.TryAdd(name, Environment.GetEnvironmentVariable(name));
        Environment.SetEnvironmentVariable(name, value);
    }

    /// <summary>Runs <c>dydo &lt;args&gt;</c> in the project.</summary>
    protected Task<CommandResult> DydoAsync(params string[] args) => RunAsync(DydoRootCommand.Create(), args);

    /// <summary><c>dydo init &lt;integration&gt;</c>, which must succeed: a failed init stops the case at setup.</summary>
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

    /// <summary>Writes UTF-8 without a byte-order mark, creating the folder.</summary>
    protected void WriteText(string relative, string content) => WriteBytes(relative, new UTF8Encoding(false).GetBytes(content));

    protected void WriteBytes(string relative, byte[] content)
    {
        var path = PathOf(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
    }

    /// <summary>Every file under the project, relative and with forward slashes, with its bytes.</summary>
    protected Dictionary<string, byte[]> Snapshot() =>
        Directory.EnumerateFiles(TestDir, "*", SearchOption.AllDirectories)
            .ToDictionary(f => Path.GetRelativePath(TestDir, f).Replace('\\', '/'), File.ReadAllBytes);

    /// <summary>Asserts the project holds exactly <paramref name="before"/>, byte for byte.</summary>
    protected void AssertUnchanged(Dictionary<string, byte[]> before, CommandResult result)
    {
        var after = Snapshot();
        var changed = before.Keys.Union(after.Keys)
            .Where(k => !before.TryGetValue(k, out var b) || !after.TryGetValue(k, out var a) || !a.AsSpan().SequenceEqual(b))
            .ToList();
        Assert.True(changed.Count == 0,
            $"Expected the project unchanged; changed: {string.Join(", ", changed)}\nexit {result.ExitCode}\n{result.Stdout}\n{result.Stderr}");
    }

    /// <summary>The commands of every hook entry under <paramref name="eventName"/>, in order, one string per entry.</summary>
    protected static List<string> HookCommands(JsonNode settings, string eventName) =>
        settings["hooks"]?[eventName]?.AsArray()
            .Select(entry => string.Join(" + ", entry!["hooks"]!.AsArray().Select(h => (string?)h!["command"])))
            .ToList() ?? [];

    /// <summary>The matcher of the entry under <paramref name="eventName"/> that runs <paramref name="command"/>.</summary>
    protected static string? MatcherOf(JsonNode settings, string eventName, string command) =>
        settings["hooks"]?[eventName]?.AsArray()
            .FirstOrDefault(entry => entry!["hooks"]!.AsArray().Any(h => (string?)h!["command"] == command))?["matcher"]?.GetValue<string>();

    /// <summary>The release <c>dydo version</c> prints, read the way a user reads it.</summary>
    protected async Task<string> RunningVersionAsync()
    {
        var result = await DydoAsync("version");
        result.AssertSuccess();
        var match = System.Text.RegularExpressions.Regex.Match(result.Stdout, @"\d+\.\d+\.\d+(?:-[0-9A-Za-z.]+)?");
        Assert.True(match.Success, $"dydo version printed no release: {result.Stdout}");
        return match.Value;
    }
}

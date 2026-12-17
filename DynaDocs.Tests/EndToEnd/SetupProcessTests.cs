namespace DynaDocs.Tests.EndToEnd;

using System.Diagnostics;
using System.Text.Json.Nodes;
using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// Project setup through the built CLI, the way a user runs it: <c>dotnet dydo.dll</c> in a fresh
/// folder, the answer read from the process exit code and streams (getting-started.md steps 1, 2
/// and 8; dydo-commands-utilities.md Exit Codes). The process gets scratch homes and a SHELL no
/// profile detection knows, and its project sits under <see cref="FixtureRoot"/>.
/// </summary>
[Collection("EndToEnd")]
public sealed class SetupProcessTests : IDisposable
{
    private readonly string _projectDir;
    private readonly string _dllPath;
    private readonly HostIsolation _host = new(FixtureRoot.Path);

    public SetupProcessTests(EndToEndFixture fixture)
    {
        _dllPath = fixture.DllPath;
        try
        {
            _projectDir = FixtureRoot.CreateFolder("dydo-e2e-setup-");
            var foreign = FixtureRoot.ConfigsDeciding(_projectDir).ToList();
            Assert.True(foreign.Count == 0, $"A dydo.json above the case's project would decide it: {string.Join(", ", foreign)}");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        try { if (_projectDir != null) Directory.Delete(_projectDir, true); }
        catch (IOException) { /* a temp directory another process still holds is left for the OS */ }
        _host.Dispose();
        GC.SuppressFinalize(this);
    }

    private (int ExitCode, string Stdout, string Stderr) Run(params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = _projectDir,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var (name, value) in _host.Variables)
            if (value == null) start.Environment.Remove(name);
            else start.Environment[name] = value;
        start.Environment["SHELL"] = "dydo-test-no-shell";
        start.ArgumentList.Add(_dllPath);
        foreach (var argument in arguments) start.ArgumentList.Add(argument);

        using var process = Process.Start(start)!;
        process.StandardInput.Close();
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        return (process.ExitCode, stdout.Result, stderr.Result);
    }

    private static void AssertExit(int expected, (int ExitCode, string Stdout, string Stderr) result, string step) =>
        Assert.True(result.ExitCode == expected, $"{step}: exit {result.ExitCode}, expected {expected}\n{result.Stdout}\n{result.Stderr}");

    [Fact]
    [Trait("Job", "contract: getting-started.md steps 1-2: a fresh dydo init claude records the release dydo version prints, wires the committed guard, and validates clean")]
    public void FreshInstall_InitsValidatesAndRecordsTheRelease()
    {
        var version = Run("version");
        AssertExit(0, version, "dydo version");
        var release = System.Text.RegularExpressions.Regex.Match(version.Stdout, @"\d+\.\d+\.\d+(?:-[0-9A-Za-z.]+)?").Value;

        AssertExit(0, Run("init", "claude"), "dydo init claude");
        var validate = Run("validate");

        AssertExit(0, validate, "dydo validate");
        Assert.DoesNotContain("Warnings", validate.Stderr);
        var config = JsonNode.Parse(File.ReadAllText(Path.Combine(_projectDir, "dydo.json")))!;
        Assert.Equal(release, (string?)config["dydoVersion"]);
        Assert.True(File.Exists(Path.Combine(_projectDir, ".claude", "settings.json")), "no committed Claude settings");
    }

    [Theory]
    [InlineData("--help")]
    [InlineData("init", "--help")]
    [InlineData("adopt", "--help")]
    [InlineData("check", "--help")]
    [InlineData("guard", "--help")]
    [InlineData("fix", "--help")]
    [InlineData("index", "--help")]
    [InlineData("graph", "--help")]
    [Trait("Job", "edge: the built CLI starts and builds every command's options, which only a real process start reaches: help exits 0 (from CliEndToEndTests, cut to setup by the docs rebuild)")]
    public void Help_StartsAndExitsZero(params string[] arguments)
    {
        var result = Run(arguments);

        AssertExit(0, result, "dydo " + string.Join(' ', arguments));
        Assert.Contains("dydo", result.Stdout);
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-utilities.md Exit Codes: validation errors exit 1, a tool error exits 2, through the process")]
    public void ExitCodes_ReachTheShell()
    {
        AssertExit(0, Run("init", "none"), "dydo init none");
        var path = Path.Combine(_projectDir, "dydo.json");
        var config = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        config["nudges"] = new JsonArray(new JsonObject { ["pattern"] = "x", ["message"] = "m", ["severity"] = "loud" });
        File.WriteAllText(path, config.ToJsonString());

        AssertExit(1, Run("validate"), "dydo validate with a bad nudge");
        AssertExit(2, Run("adopt", "latest"), "dydo adopt latest");
        var reinit = Run("init", "none");
        Assert.True(reinit.ExitCode != 0, $"dydo init on an initialized project: exit 0\n{reinit.Stdout}\n{reinit.Stderr}");
    }
}

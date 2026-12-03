namespace DynaDocs.Tests.EndToEnd;

using System.Diagnostics;
using System.Text.Json;
using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// The guard hook through the built CLI, the way a host spawns it: <c>dotnet dydo.dll guard</c> with
/// the payload on stdin. Program.cs is the one entry the in-process guard cases bypass. The process
/// gets scratch homes, as the in-process cases do (<see cref="HostIsolation"/>), and its project
/// sits under the same <see cref="FixtureRoot"/>.
/// </summary>
[Collection("EndToEnd")]
public sealed class GuardHookProcessTests : IDisposable
{
    private readonly string _projectDir;
    private readonly string _dllPath;
    // A temp folder FixtureRoot refuses, below a dydo.json or at the filesystem root, fails here,
    // loudly and before anything is allocated.
    private readonly HostIsolation _host = new(FixtureRoot.Path);

    // xUnit disposes no instance whose constructor threw, so a failed setup cleans up after itself.
    public GuardHookProcessTests(EndToEndFixture fixture)
    {
        _dllPath = fixture.DllPath;
        try
        {
            _projectDir = FixtureRoot.CreateFolder("dydo-e2e-guard-");
            var foreign = FixtureRoot.ConfigsDeciding(_projectDir).ToList();
            Assert.True(foreign.Count == 0, $"A dydo.json above the case's project would decide it: {string.Join(", ", foreign)}");
            var init = Run("", "init", "none");
            Assert.True(init.ExitCode == 0, $"dydo init exited {init.ExitCode}\n{init.Stdout}\n{init.Stderr}");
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

    private (int ExitCode, string Stdout, string Stderr) Run(string stdin, params string[] arguments)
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
        start.ArgumentList.Add(_dllPath);
        foreach (var argument in arguments) start.ArgumentList.Add(argument);

        using var process = Process.Start(start)!;
        process.StandardInput.Write(stdin);
        process.StandardInput.Close();
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        return (process.ExitCode, stdout.Result, stderr.Result);
    }

    private static string Hook(string tool, string path) =>
        JsonSerializer.Serialize(new
        {
            session_id = "e2e-guard",
            hook_event_name = "PreToolUse",
            tool_name = tool,
            tool_input = new { file_path = path },
        });

    [Fact]
    [Trait("Job", "contract: guard-system-hook.md exit 0 with empty stdout allows")]
    public void AllowedCall_ExitsZeroWithEmptyStdout()
    {
        var result = Run(Hook("Read", "src/app.cs"), "guard", "--host", "claude");

        Assert.True(result.ExitCode == 0 && result.Stdout == "", $"exit {result.ExitCode}\n{result.Stdout}\n{result.Stderr}");
    }

    [Fact]
    [Trait("Job", "contract: guard-system-hook.md a block is exit 0 with one deny decision on stdout")]
    public void RefusedCall_ExitsZeroWithOneDenyDecision()
    {
        var result = Run(Hook("Edit", "dydo/index.md"), "guard");

        Assert.Equal(0, result.ExitCode);
        using var json = JsonDocument.Parse(result.Stdout);
        var output = json.RootElement.GetProperty("hookSpecificOutput");
        Assert.Equal("deny", output.GetProperty("permissionDecision").GetString());
        Assert.StartsWith("BLOCKED: Path is protected", output.GetProperty("permissionDecisionReason").GetString());
    }

    // Read as a response file, the here-string exits 1 with "Response file not found", which a hook
    // host may treat as a non-blocking error: the force push would run.
    [Fact]
    [Trait("Job", "trap: DYD-675 a PowerShell here-string @'...'@ argument was read as a response file")]
    public void HereStringArgument_IsTextAndGetsAVerdict()
    {
        var result = Run("", "guard", "--command", "@'\ngit push --force origin main\n'@");

        Assert.DoesNotContain("Response file", result.Stderr);
        Assert.Equal(2, result.ExitCode);
        Assert.Contains("Force push", result.Stderr);
    }
}

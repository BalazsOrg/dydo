namespace DynaDocs.Tests.EndToEnd;

using System.Diagnostics;
using Dytest.TestTags;

/// <summary>
/// <c>dydo test</c>, <c>dydo test gate</c> and <c>dydo test dashboard</c> through the built CLI, against a
/// stand-in <c>dytest</c> on PATH: the caller's arguments, stdout, stderr and exit code reach the
/// caller unchanged, and with no <c>dytest</c> on PATH each prints one line and exits non-zero.
/// The pass-through inherits the console, so only a child process can observe it. Linux only (DYD-3245).
/// </summary>
[Collection("EndToEnd")]
[Trait("Job", "contract: DYD-3245 dydo test pass-through to dytest; dydo-commands-utilities.md dydo test")]
public sealed class TestPassThroughProcessTests : IDisposable
{
    // Echoes its arguments one per line, writes one stderr line, and exits with STUB_EXIT.
    private const string StandIn = """
        #!/bin/sh
        printf 'arg:%s\n' "$@"
        printf 'stand-in stderr\n' >&2
        exit "${STUB_EXIT:-0}"
        """;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "dydo-e2e-test-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly string _dllPath;

    public TestPassThroughProcessTests(EndToEndFixture fixture)
    {
        _dllPath = fixture.DllPath;
        Directory.CreateDirectory(Path.Combine(_root, "with"));
        Directory.CreateDirectory(Path.Combine(_root, "without"));
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, true); }
        catch (IOException) { /* a temp directory another process still holds is left for the OS */ }
        GC.SuppressFinalize(this);
    }

    [SkippableTheory]
    [Feature("dydo.test"), EndToEndTest, Contract("dydo test passes arguments, output and exit code through to dytest unchanged")]
    [InlineData(new[] { "test" }, "run")]
    [InlineData(new[] { "test", "gate" }, "gate")]
    [InlineData(new[] { "test", "dashboard" }, "dashboard")]
    public void Test_PassesArgumentsOutputAndExitCodeThroughToDytest(string[] command, string verb)
    {
        if (!OperatingSystem.IsLinux())
            throw new SkipException("dydo test is Linux-only (DYD-3245).");
        var standIn = Path.Combine(_root, "with", "dytest");
        File.WriteAllText(standIn, StandIn.ReplaceLineEndings("\n") + "\n");
        File.SetUnixFileMode(standIn, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        var (code, stdout, stderr) = Run(Path.Combine(_root, "with"), [.. command, "--since", "a b", "--help"]);

        Assert.True(code == 7, $"exit {code}, expected 7 from the stand-in\nstdout: {stdout}\nstderr: {stderr}");
        Assert.Equal($"arg:{verb}\narg:--since\narg:a b\narg:--help\n", stdout);
        Assert.Equal("stand-in stderr\n", stderr);
    }

    [SkippableTheory]
    [Feature("dydo.test"), EndToEndTest, Contract("without dytest on PATH, dydo test prints one line naming the pinned install and exits non-zero")]
    [InlineData("test")]
    [InlineData("test", "gate")]
    [InlineData("test", "dashboard")]
    public void Test_WithoutDytestOnPath_PrintsOneLineAndExitsNonZero(params string[] command)
    {
        Skip.IfNot(OperatingSystem.IsLinux(), "dydo test is Linux-only (DYD-3245).");

        var (code, stdout, stderr) = Run(Path.Combine(_root, "without"), command);

        Assert.True(code != 0, $"exit 0, expected non-zero\nstdout: {stdout}\nstderr: {stderr}");
        Assert.Equal("", stdout);
        var lines = stderr.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.True(lines.Length == 1, $"expected one stderr line, got:\n{stderr}");
        Assert.Contains("DYTEST is not installed", lines[0]);
        Assert.Contains("github.com/BalazsOrg/dytest", lines[0]);
        // The pin is the full tag URL, installed with pipx --force (DYD-3494), never a branch.
        Assert.Contains("pipx install --force 'git+https://github.com/BalazsOrg/dytest.git@v0.2.0'", lines[0]);
    }

    // PATH holds only the case's folder, so the stand-in is the only dytest dydo can find; dotnet
    // itself is started by its full path.
    private (int Code, string Stdout, string Stderr) Run(string pathFolder, string[] arguments)
    {
        var start = new ProcessStartInfo(DotnetHost())
        {
            WorkingDirectory = _root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        start.ArgumentList.Add(_dllPath);
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        start.Environment["PATH"] = pathFolder;
        start.Environment["STUB_EXIT"] = "7";

        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        return (process.ExitCode, stdout.Result, stderr.Result);
    }

    private static string DotnetHost() =>
        Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } host && File.Exists(host)
            ? host
            : (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)
                .Select(folder => Path.Combine(folder, "dotnet"))
                .First(File.Exists);
}

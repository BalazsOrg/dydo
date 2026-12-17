namespace DynaDocs.Tests.EndToEnd;

using System.Diagnostics;
using System.Text.Json.Nodes;
using DynaDocs.Tests.Integration.GuardHook;
using DynaDocs.Tests.Integration.Setup;

/// <summary>
/// <c>dydo gap-check</c> through the built CLI, the way a user runs it (dydo-commands-utilities.md,
/// dydo gap-check). The project's <c>testing.runner</c> is a stand-in shell script that records its
/// working directory, its arguments and its process id, then exits as the case says. The process gets
/// scratch homes, and its project sits under <see cref="FixtureRoot"/>. The stand-in is a POSIX
/// script, so every row is <see cref="PosixFactAttribute"/>: Windows is not tested (Balazs, 16 Dec).
/// </summary>
[Collection("EndToEnd")]
public sealed class GapCheckProcessTests : IDisposable
{
    private readonly string _projectDir;
    private readonly string _dllPath;
    private readonly HostIsolation _host = new(FixtureRoot.Path);

    public GapCheckProcessTests(EndToEndFixture fixture)
    {
        _dllPath = fixture.DllPath;
        try
        {
            _projectDir = FixtureRoot.CreateFolder("dydo-e2e-gapcheck-");
            var foreign = FixtureRoot.ConfigsDeciding(_projectDir).ToList();
            Assert.True(foreign.Count == 0, $"A dydo.json above the case's project would decide it: {string.Join(", ", foreign)}");
            Directory.CreateDirectory(Path.Combine(_projectDir, "nested", "deeper"));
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

    private string Seen => Path.Combine(_projectDir, "seen.txt");

    private string Pid => Path.Combine(_projectDir, "runner.pid");

    private void WriteRunner(int exitCode, bool hang = false)
    {
        var path = Path.Combine(_projectDir, "run.sh");
        File.WriteAllText(path,
            "#!/bin/sh\n" +
            $"echo $$ > '{Pid}'\n" +
            $"pwd -P > '{Seen}'\n" +
            $"for argument in \"$@\"; do printf '%s\\n' \"$argument\" >> '{Seen}'; done\n" +
            (hang ? $"sleep 600 &\necho $! > '{Pid}.child'\nwait\n" : "") +
            $"exit {exitCode}\n");
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path,UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private void WriteConfig(JsonNode? runner)
    {
        var config = new JsonObject { ["testing"] = new JsonObject { ["runner"] = runner } };
        File.WriteAllText(Path.Combine(_projectDir, "dydo.json"), config.ToJsonString());
    }

    private Process Start(string workingDirectory, params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = workingDirectory,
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
        start.ArgumentList.Add("gap-check");
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        var process = Process.Start(start)!;
        process.StandardInput.Close();
        return process;
    }

    private (int ExitCode, string Stdout, string Stderr) Run(string workingDirectory, params string[] arguments)
    {
        using var process = Start(workingDirectory, arguments);
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        Assert.True(process.WaitForExit(120_000), "dydo gap-check did not exit within 120 s");
        return (process.ExitCode, stdout.Result, stderr.Result);
    }

    [PosixFact]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo gap-check, starts the runner directly in the configuration directory with its fixed arguments, then every caller argument exactly as supplied")]
    public void GapCheck_StartsTheRunnerInTheConfigDirectoryWithFixedThenCallerArguments()
    {
        WriteRunner(0);
        WriteConfig(new JsonArray("./run.sh", "fixed one", "--quiet"));

        var result = Run(Path.Combine(_projectDir, "nested", "deeper"), "--force-run", "a b", "$(touch pwned)", "*", "");

        Assert.True(result.ExitCode == 0, $"exit {result.ExitCode}\n{result.Stdout}\n{result.Stderr}");
        var seen = File.ReadAllText(Seen).Split('\n');
        Assert.Equal(Path.GetFullPath(_projectDir), seen[0]);
        Assert.Equal(["fixed one", "--quiet", "--force-run", "a b", "$(touch pwned)", "*", "", ""], seen[1..]);
        Assert.False(File.Exists(Path.Combine(_projectDir, "pwned")));
        Assert.False(File.Exists(Path.Combine(_projectDir, "nested", "deeper", "pwned")));
    }

    [PosixFact]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo gap-check, its exit code is the runner's exit code")]
    public void GapCheck_ExitsWithTheRunnersExitCode()
    {
        foreach (var code in new[] { 0, 1, 2, 7, 130 })
        {
            WriteRunner(code);
            WriteConfig(new JsonArray("./run.sh"));

            var result = Run(_projectDir);

            Assert.True(result.ExitCode == code, $"runner exit {code}: dydo exit {result.ExitCode}\n{result.Stderr}");
        }
    }

    [PosixFact]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo gap-check, a bare runner name is found on the platform search path, and an absolute one is used as given")]
    public void GapCheck_ResolvesABareOrAbsoluteRunner()
    {
        WriteRunner(0);
        var absolute = Path.Combine(_projectDir, "run.sh");
        foreach (var runner in new[] { absolute, "sh" })
        {
            File.Delete(Seen);
            WriteConfig(runner == "sh" ? new JsonArray("sh", absolute, "x") : new JsonArray(runner, "x"));

            var result = Run(_projectDir);

            Assert.True(result.ExitCode == 0, $"{runner}: exit {result.ExitCode}\n{result.Stderr}");
            Assert.Equal("x", File.ReadAllText(Seen).Split('\n')[1]);
        }
    }

    public static TheoryData<string, string> BrokenConfigurations => new()
    {
        { "no dydo.json", "" },
        { "no testing section", "{}" },
        { "no runner", """{"testing":{}}""" },
        { "a null runner", """{"testing":{"runner":null}}""" },
        { "an empty runner", """{"testing":{"runner":[]}}""" },
        { "a runner that is a string", """{"testing":{"runner":"./run.sh"}}""" },
        { "a number in the runner", """{"testing":{"runner":["./run.sh",1]}}""" },
        { "an empty executable", """{"testing":{"runner":[""]}}""" },
        { "a missing executable", """{"testing":{"runner":["./missing.sh"]}}""" },
        { "a missing bare executable", """{"testing":{"runner":["dydo-no-such-runner"]}}""" },
        { "unparsable JSON", """{"testing":""" },
    };

    [Theory]
    [MemberData(nameof(BrokenConfigurations))]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo gap-check, a configuration or startup failure exits 2 and starts no runner")]
    public void GapCheck_ConfigurationOrStartupFailure_ExitsTwoAndStartsNothing(string name, string config)
    {
        if (config.Length > 0) File.WriteAllText(Path.Combine(_projectDir, "dydo.json"), config);

        var result = Run(_projectDir, "--force-run");

        Assert.True(result.ExitCode == 2, $"{name}: exit {result.ExitCode}\n{result.Stdout}\n{result.Stderr}");
        Assert.False(File.Exists(Seen), $"{name}: the runner started");
        Assert.Contains("gap-check:", result.Stderr);
    }

    [PosixFact]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo gap-check, a cancelled run exits 2, and the cancel ends the runner and the processes it started")]
    public void GapCheck_Cancelled_EndsTheRunnerAndExitsTwo()
    {
        WriteRunner(0, hang: true);
        WriteConfig(new JsonArray("./run.sh"));
        using var process = Start(_projectDir);
        var stderr = process.StandardError.ReadToEndAsync();
        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (!(File.Exists(Pid + ".child") && File.ReadAllText(Pid + ".child").Trim().Length > 0) && DateTime.UtcNow < deadline)
            Thread.Sleep(50);
        var runner = ReadPid(Pid);
        var child = ReadPid(Pid + ".child");

        try
        {
            using (var signal = Process.Start(new ProcessStartInfo("kill") { ArgumentList = { "-INT", process.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) }, UseShellExecute = false })!)
                signal.WaitForExit();
            Assert.True(process.WaitForExit(60_000), "dydo gap-check did not exit after the interrupt");

            Assert.True(process.ExitCode == 2, $"exit {process.ExitCode}\n{stderr.Result}");
            Assert.False(Alive(runner), "the runner outlived the cancelled gap-check");
            Assert.False(Alive(child), "a process the runner started outlived the cancelled gap-check");
        }
        finally
        {
            foreach (var pid in new[] { runner, child })
                if (Alive(pid)) Process.GetProcessById(pid).Kill();
        }
    }

    private static int ReadPid(string path) =>
        int.Parse(File.ReadAllText(path).Trim(), System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Running and not a zombie; a process that ends while it is read is not alive.</summary>
    private static bool Alive(int pid)
    {
        try
        {
            return !File.ReadAllText($"/proc/{pid}/stat").Contains(") Z", StringComparison.Ordinal);
        }
        catch (IOException)
        {
            return false;
        }
    }
}

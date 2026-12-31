namespace DynaDocs.Tests.EndToEnd;

using System.Diagnostics;
using System.Text.Json.Nodes;
using DynaDocs.Tests.Integration.GuardHook;
using DynaDocs.Tests.Integration.Setup;
using Dytest.TestTags;

[Collection("EndToEnd")]
public sealed class CodeCheckProcessTests : IDisposable
{
    private const string ProjectName = "it's a b";
    private const string Canonical = "code-check";
    private const string Alias = "gap-check";
    private static readonly string[] Sentinels = ["it", "its a b", "s a b"];
    private readonly string _caseDir;
    private readonly string _projectDir;
    private readonly string _dllPath;
    private readonly HostIsolation _host = new(FixtureRoot.Path);

    public CodeCheckProcessTests(EndToEndFixture fixture)
    {
        _dllPath = fixture.DllPath;
        try
        {
            _caseDir = FixtureRoot.CreateFolder("dydo-e2e-codecheck-");
            _projectDir = Path.Combine(_caseDir, ProjectName);
            Directory.CreateDirectory(Path.Combine(_projectDir, "nested", "deeper"));
            foreach (var sentinel in Sentinels)
                File.WriteAllText(Path.Combine(_caseDir, sentinel), "sentinel");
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
        try { if (_caseDir != null) Directory.Delete(_caseDir, true); }
        catch (IOException) { }
        _host.Dispose();
        GC.SuppressFinalize(this);
    }

    private string Seen => Path.Combine(_projectDir, "seen.txt");

    private string Pid => Path.Combine(_projectDir, "runner.pid");

    private string ChildPid => Path.Combine(_projectDir, "child.pid");

    private void WriteRunner(int exitCode, bool hang = false)
    {
        var path = Path.Combine(_projectDir, "run.sh");
        File.WriteAllText(path,
            "#!/bin/sh\n" +
            "echo $$ > runner.pid\n" +
            "pwd -P > seen.txt\n" +
            "echo to-stdout\necho to-stderr >&2\n" +
            "for argument in \"$@\"; do printf '%s\\n' \"$argument\" >> seen.txt; done\n" +
            (hang ? "sleep 600 </dev/null >/dev/null 2>&1 &\necho $! > child.pid\nwait\n" : "") +
            $"exit {exitCode}\n");
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path,UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private void WriteConfig(JsonNode? runner)
    {
        var config = new JsonObject { ["testing"] = new JsonObject { ["runner"] = runner } };
        File.WriteAllText(Path.Combine(_projectDir, "dydo.json"), config.ToJsonString());
    }

    private Process Start(string spelling, string workingDirectory, params string[] arguments)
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
        start.ArgumentList.Add(spelling);
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        var process = Process.Start(start)!;
        process.StandardInput.Close();
        return process;
    }

    private (int ExitCode, string Stdout, string Stderr) Run(string workingDirectory, params string[] arguments) =>
        RunAs(Canonical, workingDirectory, arguments);

    private (int ExitCode, string Stdout, string Stderr) RunAs(string spelling, string workingDirectory, params string[] arguments)
    {
        using var process = Start(spelling, workingDirectory, arguments);
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        Assert.True(process.WaitForExit(120_000), $"dydo {spelling} did not exit within 120 s");
        return (process.ExitCode, stdout.Result, stderr.Result);
    }

    [PosixFact]
    [Feature("dydo.assurance"), EndToEndTest, Contract("dydo-commands-utilities.md dydo code-check, starts the runner directly in the configuration directory with its fixed arguments, then every caller argument exactly as supplied")]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo code-check, starts the runner directly in the configuration directory with its fixed arguments, then every caller argument exactly as supplied")]
    public void CodeCheck_StartsTheRunnerInTheConfigDirectoryWithFixedThenCallerArguments()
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
    [Feature("dydo.assurance"), EndToEndTest, Contract("dydo-commands-utilities.md dydo code-check, its exit code is the runner's exit code")]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo code-check, its exit code is the runner's exit code")]
    public void CodeCheck_ExitsWithTheRunnersExitCode()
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
    [Feature("dydo.assurance"), EndToEndTest, Contract("dydo-commands-utilities.md dydo code-check, a bare runner name is found on the platform search path, and an absolute one is used as given")]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo code-check, a bare runner name is found on the platform search path, and an absolute one is used as given")]
    public void CodeCheck_ResolvesABareOrAbsoluteRunner()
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

    private const string Required = "dydo.json testing.runner is required in ";
    private const string Invalid = "dydo.json testing.runner is invalid in ";
    private const string CouldNotStart = "dydo.json testing.runner could not start ";

    public static TheoryData<string, string, string> BrokenConfigurations => new()
    {
        { "no dydo.json", "", "dydo.json testing.runner is required; no dydo.json was found from " },
        { "no testing section", "{}", Required },
        { "no runner", """{"testing":{}}""", Invalid },
        { "a null runner", """{"testing":{"runner":null}}""", Invalid },
        { "an empty runner", """{"testing":{"runner":[]}}""", Invalid },
        { "a runner that is a string", """{"testing":{"runner":"./run.sh"}}""", Invalid },
        { "a number in the runner", """{"testing":{"runner":["./run.sh",1]}}""", Invalid },
        { "an empty executable", """{"testing":{"runner":[""]}}""", Invalid },
        { "a null executable", """{"testing":{"runner":[null]}}""", Invalid },
        { "a null argument", """{"testing":{"runner":["./run.sh",null]}}""", Invalid },
        { "a missing executable", """{"testing":{"runner":["./missing.sh"]}}""", CouldNotStart },
        { "a missing bare executable", """{"testing":{"runner":["dydo-no-such-runner"]}}""", CouldNotStart },
        { "unparsable JSON", """{"testing":""", Invalid },
    };

    [Theory]
    [Feature("dydo.assurance"), EndToEndTest, Contract("dydo-commands-utilities.md dydo code-check, a configuration or startup failure exits 2 and starts no runner; both spellings fail alike, each naming the command the caller typed, so scripted dydo gap-check output is unchanged")]
    [MemberData(nameof(BrokenConfigurations))]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo code-check, a configuration or startup failure exits 2 and starts no runner; DYD-1373 both spellings fail alike, each naming the command the caller typed, so scripted dydo gap-check output is unchanged")]
    public void CodeCheck_ConfigurationOrStartupFailure_ExitsTwoAndStartsNothing(string name, string config, string says)
    {
        WriteRunner(0);
        if (config.Length > 0) File.WriteAllText(Path.Combine(_projectDir, "dydo.json"), config);

        var said = new[] { Canonical, Alias }.Select(spelling =>
        {
            var result = RunAs(spelling, _projectDir, "--force-run");

            Assert.True(result.ExitCode == 2, $"{name}, dydo {spelling}: exit {result.ExitCode}\n{result.Stdout}\n{result.Stderr}");
            Assert.False(File.Exists(Seen), $"{name}, dydo {spelling}: the runner started");
            Assert.Equal("", result.Stdout);
            Assert.StartsWith($"{spelling}: {says}", result.Stderr);
            return result.Stderr[spelling.Length..];
        }).ToArray();

        Assert.Equal(said[0], said[1]);
    }

    [PosixFact]
    [Feature("dydo.assurance"), EndToEndTest, Contract("dydo gap-check is a compatibility alias through 4.0.0: the same project runner, once, with the same arguments, streams and exit status")]
    [Trait("Job", "contract: DYD-1373 dydo gap-check is a compatibility alias through 4.0.0: the same project runner, once, with the same arguments, streams and exit status")]
    public void GapCheckAlias_RunsTheSameRunnerWithTheSameOutcome()
    {
        WriteRunner(7);
        WriteConfig(new JsonArray("./run.sh", "fixed one"));
        string[] arguments = ["--help", "a b", "--", "", "*"];

        var canonical = RunAs(Canonical, _projectDir, arguments);
        var canonicalSeen = File.ReadAllText(Seen);
        File.Delete(Seen);
        var alias = RunAs(Alias, _projectDir, arguments);

        Assert.Equal((7, "to-stdout\n", "to-stderr\n"), canonical);
        Assert.Equal(canonical, alias);
        Assert.Equal(["fixed one", .. arguments, ""], canonicalSeen.Split('\n')[1..]);
        Assert.Equal(canonicalSeen, File.ReadAllText(Seen));
    }

    [Fact]
    [Feature("dydo.assurance"), EndToEndTest, Contract("help and completion offer dydo code-check and never the compatibility alias")]
    [Trait("Job", "contract: DYD-1373 help and completion offer dydo code-check and never the compatibility alias")]
    public void Discovery_OffersOnlyTheCanonicalName()
    {
        foreach (var (command, arguments) in new[] { ("help", Array.Empty<string>()), ("--help", []), ("_complete", ["1", "dydo", ""]) })
        {
            var result = RunAs(command, _projectDir, arguments);

            Assert.True(result.ExitCode == 0, $"dydo {command}: exit {result.ExitCode}\n{result.Stderr}");
            Assert.Contains(Canonical, result.Stdout);
            Assert.DoesNotContain(Alias, result.Stdout);
        }
    }

    [PosixFact]
    [Feature("dydo.assurance"), EndToEndTest, Contract("dydo-commands-utilities.md dydo code-check, a cancelled run exits 2 under either spelling, and the cancel ends the runner and the processes it started")]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo code-check, a cancelled run exits 2 under either spelling, and the cancel ends the runner and the processes it started")]
    public void CodeCheck_Cancelled_EndsTheRunnerAndExitsTwo()
    {
        foreach (var spelling in new[] { Canonical, Alias })
        {
            File.Delete(ChildPid);
            CancelEndsTheRunner(spelling);
        }
    }

    private void CancelEndsTheRunner(string spelling)
    {
        WriteRunner(0, hang: true);
        WriteConfig(new JsonArray("./run.sh"));
        using var process = Start(spelling, _projectDir);
        var stderr = process.StandardError.ReadToEndAsync();
        int? runner = null, child = null;
        try
        {
            var deadline = DateTime.UtcNow.AddSeconds(60);
            while (!(File.Exists(ChildPid) && File.ReadAllText(ChildPid).Trim().Length > 0) && DateTime.UtcNow < deadline)
                Thread.Sleep(50);
            runner = ReadPid(Pid);
            child = ReadPid(ChildPid);

            using (var signal = Process.Start(new ProcessStartInfo("kill") { ArgumentList = { "-INT", process.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) }, UseShellExecute = false })!)
                signal.WaitForExit();
            var exited = process.WaitForExit(60_000);
            var survivors = (Runner: Alive(runner.Value), Child: Alive(child.Value));

            Assert.True(exited, $"dydo {spelling} did not exit after the interrupt");
            Assert.False(survivors.Runner, "the runner outlived the cancelled run");
            Assert.False(survivors.Child, "a process the runner started outlived the cancelled run");
            var error = stderr.Wait(TimeSpan.FromSeconds(10)) ? stderr.Result : "(stderr still open after 10 s)";
            Assert.True(process.ExitCode == 2, $"exit {process.ExitCode}\n{error}");
            Assert.Contains($"\n{spelling}: dydo.json testing.runner was cancelled ", "\n" + error);
        }
        finally
        {
            foreach (var pid in new[] { runner, child })
                if (pid is int live && Alive(live)) Process.GetProcessById(live).Kill();
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
    }

    [PosixFact]
    [Feature("dydo.assurance"), EndToEndTest, Trap("a project whose folder name holds an apostrophe and spaces keeps every runner write inside it and its sibling sentinels untouched")]
    [Trait("Job", "trap: DYD-3413 B2, a project whose folder name holds an apostrophe and spaces keeps every runner write inside it and its sibling sentinels untouched")]
    public void CodeCheck_AProjectNamedWithAnApostrophe_KeepsItsSiblingsUntouched()
    {
        WriteRunner(0);
        WriteConfig(new JsonArray("./run.sh", "x"));

        var result = Run(_projectDir);

        Assert.True(result.ExitCode == 0, $"exit {result.ExitCode}\n{result.Stderr}");
        Assert.Equal(Path.GetFullPath(_projectDir), File.ReadAllText(Seen).Split('\n')[0]);
        Assert.Equal(
            Sentinels.Append(ProjectName).Order(StringComparer.Ordinal),
            Directory.EnumerateFileSystemEntries(_caseDir).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        foreach (var sentinel in Sentinels)
            Assert.Equal("sentinel", File.ReadAllText(Path.Combine(_caseDir, sentinel)));
    }

    private static int ReadPid(string path) =>
        int.Parse(File.ReadAllText(path).Trim(), System.Globalization.CultureInfo.InvariantCulture);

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

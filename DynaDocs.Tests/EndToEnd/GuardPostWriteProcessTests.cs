namespace DynaDocs.Tests.EndToEnd;

using System.Diagnostics;
using System.Text.Json;
using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// The post-write hook (DYD-1885) as a host spawns it, <c>dotnet dydo.dll guard --post-write</c>, for
/// the traps an in-process case cannot hold safely: a FIFO that would block a read, a working
/// directory deleted under the process, a payload that arrives late. Each run is bounded and killed
/// past its bound, so a regression fails its case and never wedges the run.
/// </summary>
[Collection("EndToEnd")]
public sealed class GuardPostWriteProcessTests : IDisposable
{
    private const string Credit = "<!-- Adapted from someone/skills grill at 0123456 (MIT). -->";
    private static readonly TimeSpan Bound = TimeSpan.FromSeconds(30);

    private readonly string _dllPath;
    private readonly List<string> _folders = [];
    private readonly HostIsolation _host = new(FixtureRoot.Path);

    public GuardPostWriteProcessTests(EndToEndFixture fixture) => _dllPath = fixture.DllPath;

    public void Dispose()
    {
        foreach (var folder in _folders)
        {
            try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
            catch (IOException) { /* a folder another process still holds is left for the OS */ }
        }
        _host.Dispose();
    }

    [SkippableFact]
    [Trait("Job", "trap: DYD-1898 the wired hook aborted at CLI startup when its working directory had been deleted")]
    public void FromADeletedWorkingDirectory_TheHookExitsZero_AndStillNudges()
    {
        SkipWithoutPosixTools();
        var project = Project();
        var skill = Write(project, "skills/grill/SKILL.md", $"# Grill\n{Credit}\n");
        var gone = Folder("dydo-e2e-gone-");

        var result = Run(PostWrite(skill, project), TimeSpan.Zero,
            "sh", "-c", "cd \"$1\" && rmdir \"$1\" && exec dotnet \"$2\" guard --host claude --post-write", "sh", gone, _dllPath);

        Assert.True(result.ExitCode == 0, $"exit {result.ExitCode}\n{result.Stderr}");
        Assert.Contains("skills/grill/SKILL.md:2:", Context(result));
    }

    [SkippableFact]
    [Trait("Job", "trap: DYD-1892 a FIFO under skills/ hung the hook in its read")]
    public void AFifoUnderSkills_IsNotRead()
    {
        SkipWithoutPosixTools();
        var project = Project();
        var fifo = Fifo(Path.Combine(project, "skills", "grill", "PIPE.md"));

        var result = Run(PostWrite(fifo, project), TimeSpan.Zero, "dotnet", _dllPath, "guard", "--post-write");

        Assert.Equal(0, result.ExitCode);
        Assert.Null(Context(result));
        Assert.True(result.Elapsed < TimeSpan.FromSeconds(4), $"took {result.Elapsed}");
    }

    [SkippableFact]
    [Trait("Job", "trap: DYD-1895/DYD-1898 a FIFO at a second project's dydo.json hung the check, and its timeout spent the first file's marker unseen")]
    public void ACheckPastItsDeadline_ShowsWhatItFound_AndSpendsNoOtherMarker()
    {
        SkipWithoutPosixTools();
        var good = Project();
        var goodSkill = Write(good, "skills/grill/SKILL.md", $"# Grill\n{Credit}\n");
        var stuck = Project();
        var stuckSkill = Write(stuck, "skills/tdd/SKILL.md", $"# TDD\n{Credit}\n");
        File.Delete(Path.Combine(stuck, "dydo.json"));
        Fifo(Path.Combine(stuck, "dydo.json"));
        var payload = JsonSerializer.Serialize(new
        {
            session_id = "e2e", hook_event_name = "PostToolUse", tool_name = "apply_patch", turn_id = "t",
            cwd = good,
            tool_input = new { command = $"*** Begin Patch\n*** Update File: {goodSkill}\n@@\n+x\n*** Update File: {stuckSkill}\n@@\n+x\n*** End Patch\n" },
        });

        var result = Run(payload, TimeSpan.Zero, "dotnet", _dllPath, "guard", "--post-write");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("ran past its deadline", result.Stderr);
        Assert.Contains("skills/grill/SKILL.md:2:", Context(result));
        Assert.True(result.Elapsed < TimeSpan.FromSeconds(15), $"took {result.Elapsed}");
    }

    [Fact]
    [Trait("Job", "trap: DYD-1900 a marker that could not be written in one project cost another project's credit its notice, its marker spent")]
    public void AMarkerFailure_CostsNoOtherCreditItsNotice()
    {
        var good = Project();
        var goodSkill = Write(good, "skills/grill/SKILL.md", $"# Grill\n{Credit}\n");
        var broken = Project();
        var brokenSkill = Write(broken, "skills/tdd/SKILL.md", $"# TDD\n{Credit}\n");
        // Where broken's markers go is a file, so no marker can be written there.
        var markers = Path.Combine(broken, "dydo", "_system", ".local");
        if (Directory.Exists(markers)) Directory.Delete(markers, recursive: true);
        File.WriteAllText(markers, "not a directory");
        var payload = JsonSerializer.Serialize(new
        {
            session_id = "e2e", hook_event_name = "PostToolUse", tool_name = "apply_patch", turn_id = "t",
            cwd = good,
            tool_input = new { command = $"*** Begin Patch\n*** Update File: {goodSkill}\n@@\n+x\n*** Update File: {brokenSkill}\n@@\n+x\n*** End Patch\n" },
        });

        var result = Run(payload, TimeSpan.Zero, "dotnet", _dllPath, "guard", "--post-write");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("skills/grill/SKILL.md:2:", Context(result));
        Assert.DoesNotContain("skills/tdd/SKILL.md", Context(result));
    }

    [Fact]
    [Trait("Job", "trap: DYD-1898 a payload arriving after the guard's 500 ms stdin wait dropped the nudge")]
    public void APayloadThatArrivesLate_IsStillRead()
    {
        var project = Project();
        var skill = Write(project, "skills/grill/SKILL.md", $"# Grill\n{Credit}\n");

        var result = Run(PostWrite(skill, project), TimeSpan.FromMilliseconds(1500), "dotnet", _dllPath, "guard", "--post-write");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("skills/grill/SKILL.md:2:", Context(result));
    }

    private static void SkipWithoutPosixTools() =>
        Skip.If(OperatingSystem.IsWindows(), "FIFOs and a deletable working directory need a POSIX host");

    private string Folder(string prefix)
    {
        var folder = FixtureRoot.CreateFolder(prefix);
        _folders.Add(folder);
        return folder;
    }

    // A dydo project made by dydo init none.
    private string Project()
    {
        var project = Folder("dydo-e2e-postwrite-");
        var init = RunIn(project, "", TimeSpan.Zero, "dotnet", _dllPath, "init", "none");
        Assert.True(init.ExitCode == 0, $"dydo init exited {init.ExitCode}\n{init.Stderr}");
        return project;
    }

    private static string Write(string project, string relative, string text)
    {
        var path = Path.Combine(project, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    private static string Fifo(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using (var mkfifo = Process.Start("mkfifo", [path]))
        {
            if (!mkfifo.WaitForExit(TimeSpan.FromSeconds(10)))
            {
                mkfifo.Kill();
                Assert.Fail("mkfifo ran past 10 s");
            }
        }
        Skip.IfNot(File.Exists(path), "mkfifo is not available");
        return path;
    }

    private static string PostWrite(string path, string cwd) =>
        JsonSerializer.Serialize(new
        {
            session_id = "e2e", hook_event_name = "PostToolUse", tool_name = "Write", cwd,
            tool_input = new { file_path = path },
        });

    private static string? Context(Outcome result)
    {
        if (result.Stdout.Trim().Length == 0)
            return null;
        using var json = JsonDocument.Parse(result.Stdout);
        return json.RootElement.GetProperty("hookSpecificOutput").GetProperty("additionalContext").GetString();
    }

    private sealed record Outcome(int ExitCode, string Stdout, string Stderr, TimeSpan Elapsed);

    private Outcome Run(string stdin, TimeSpan delay, string file, params string[] arguments) =>
        RunIn(null, stdin, delay, file, arguments);

    // Runs the process in workingDirectory with stdin written after delay; killed, and the case
    // failed, past Bound.
    private Outcome RunIn(string? workingDirectory, string stdin, TimeSpan delay, string file, params string[] arguments)
    {
        var start = new ProcessStartInfo(file)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        if (workingDirectory != null) start.WorkingDirectory = workingDirectory;
        foreach (var (name, value) in _host.Variables)
            if (value == null) start.Environment.Remove(name);
            else start.Environment[name] = value;
        foreach (var argument in arguments) start.ArgumentList.Add(argument);

        var watch = Stopwatch.StartNew();
        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        // The payload is written aside, so the bound below covers a process that never reads it.
        _ = Task.Run(async () =>
        {
            await Task.Delay(delay);
            try
            {
                await process.StandardInput.WriteAsync(stdin);
                process.StandardInput.Close();
            }
            catch (Exception e) when (e is IOException or InvalidOperationException) { /* the process is gone */ }
        });
        if (!process.WaitForExit(Bound))
        {
            process.Kill(entireProcessTree: true);
            Assert.Fail($"{file} {string.Join(' ', arguments)} ran past {Bound}");
        }
        watch.Stop();
        return new Outcome(process.ExitCode, stdout.Result, stderr.Result, watch.Elapsed);
    }
}

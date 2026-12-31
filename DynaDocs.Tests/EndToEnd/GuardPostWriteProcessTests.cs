namespace DynaDocs.Tests.EndToEnd;

using System.Diagnostics;
using System.Text.Json;
using DynaDocs.Commands;
using DynaDocs.Tests.Integration.GuardHook;
using Dytest.TestTags;

[Collection("EndToEnd")]
public sealed class GuardPostWriteProcessTests : IDisposable
{
    private const string Credit = "<!-- Adapted from someone/skills grill at 0123456 (MIT). -->";
    private static readonly TimeSpan Bound = TimeSpan.FromSeconds(30);
    private static readonly string[] Claude = ["guard", "--host", "claude", "--post-write"];
    private static readonly string[] Codex = ["guard", "--post-write"];

    private readonly string _dllPath;
    private readonly List<string> _folders = [];
    private readonly HostIsolation _host = new(FixtureRoot.Path);

    public GuardPostWriteProcessTests(EndToEndFixture fixture) => _dllPath = fixture.DllPath;

    public void Dispose()
    {
        foreach (var folder in _folders)
        {
            try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
            catch (IOException) { }
        }
        _host.Dispose();
    }

    [Theory]
    [Feature("dydo.guard"), EndToEndTest, Trap("the post-write hook was parsed with the whole guard command, subcommands included; on Claude's and Codex's argv it needs none to give its notices, and is silent otherwise")]
    [Trait("Job", "trap: DYD-4705 the post-write hook was parsed with the whole guard command, subcommands included; on Claude's and Codex's argv it needs none to give its notices, and is silent otherwise")]
    [InlineData("claude")]
    [InlineData("codex")]
    public void ThePostWriteHook_HasNoSubcommand_AndGivesItsNotices(string host)
    {
        Assert.Empty(GuardCommand.CreatePostWrite().Subcommands);

        var project = Project();
        var skill = Write(project, "skills/grill/SKILL.md", $"# Grill\n{Credit}\n<!-- a note -->\n{new string('x', 20_000)}\n");
        var plain = Write(project, "skills/tdd/SKILL.md", "# TDD\n");
        var arguments = Dydo(host == "claude" ? Claude : Codex);

        var noticed = RunIn(project, PostWrite("Write", skill, project), TimeSpan.Zero, "dotnet", arguments);
        var silent = RunIn(project, PostWrite("Write", plain, project), TimeSpan.Zero, "dotnet", arguments);

        Assert.True(noticed.ExitCode == 0, $"exit {noticed.ExitCode}\n{noticed.Stderr}");
        var context = Context(noticed);
        Assert.Contains("A skill file carries a credit comment.", context);
        Assert.Contains("A skill file carries a comment.", context);
        Assert.DoesNotContain("fails CI", context);
        Assert.Contains("A file you wrote is past the token limit", context);
        Assert.Contains("tokenLimit.ignoreFile", context);
        Assert.Contains("token-limit.ignore", context);
        Assert.True(silent is { ExitCode: 0, Stdout: "", Stderr: "" }, $"exit {silent.ExitCode}\n{silent.Stdout}{silent.Stderr}");
    }

    [Fact]
    [Feature("dydo.guard"), EndToEndTest, Trap("the post-write hook parsed with the whole guard command again would take that command's options, and its subcommands with them, and no test told")]
    [Trait("Job", "trap: DYD-4723 the post-write hook parsed with the whole guard command again would take that command's options, and its subcommands with them, and no test told")]
    public void ThePostWriteHook_RefusesAnOptionOfTheGuardCommand()
    {
        var project = Project();
        var plain = Write(project, "skills/tdd/SKILL.md", "# TDD\n");

        var result = RunIn(project, PostWrite("Write", plain, project), TimeSpan.Zero, "dotnet", Dydo([.. Codex, "--action", "read"]));

        Assert.True(result.ExitCode != 0 && result.Stderr.Contains("'--action'"), $"exit {result.ExitCode}\n{result.Stdout}{result.Stderr}");
    }

    [SkippableTheory]
    [Feature("dydo.guard"), EndToEndTest, Trap("the wired hook aborted at CLI startup when its working directory had been deleted; on Claude's and Codex's argv it must exit 0 and still nudge")]
    [Trait("Job", "trap: DYD-1898 the wired hook aborted at CLI startup when its working directory had been deleted; on Claude's and Codex's argv it must exit 0 and still nudge")]
    [InlineData("claude")]
    [InlineData("codex")]
    public void FromADeletedWorkingDirectory_ExitsZeroAndStillNudges(string host)
    {
        SkipWithoutPosixTools();
        var project = Project();
        var skill = Write(project, "skills/grill/SKILL.md", $"# Grill\n{Credit}\n");
        var gone = Folder("dydo-e2e-gone-");

        var result = RunIn(project, PostWrite("Write", skill, project), TimeSpan.Zero, "sh",
            ["-c", "cd \"$1\" && rmdir \"$1\" && shift && exec dotnet \"$@\"", "sh", gone, .. Dydo(host == "claude" ? Claude : Codex)]);

        Assert.True(result.ExitCode == 0, $"exit {result.ExitCode}\n{result.Stderr}");
        var context = Context(result);
        Assert.Contains("skills/grill/SKILL.md:2:", context);
        Assert.Contains("third-party-notices/", context);
    }

    [Theory]
    [Feature("dydo.guard"), EndToEndTest, Contract("guard-system-hook.md the post-write hook waits up to 4 seconds for its payload, on Claude's and Codex's argv; trap: a payload arriving after the guard's 500 ms stdin wait dropped the nudge")]
    [Trait("Job", "contract: guard-system-hook.md the post-write hook waits up to 4 seconds for its payload, on Claude's and Codex's argv; trap: DYD-1898 a payload arriving after the guard's 500 ms stdin wait dropped the nudge")]
    [InlineData("claude")]
    [InlineData("codex")]
    public void APayloadThatArrivesLate_IsStillRead(string host)
    {
        var project = Project();
        var skill = Write(project, "skills/grill/SKILL.md", $"# Grill\n{Credit}\n");

        var result = RunIn(project, PostWrite("Write", skill, project), TimeSpan.FromMilliseconds(3500), "dotnet", Dydo(host == "claude" ? Claude : Codex));

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("skills/grill/SKILL.md:2:", Context(result));
    }

    [Theory]
    [Feature("dydo.guard"), EndToEndTest, Contract("guard-system-hook.md the post-write hook waits at most 4 seconds for its payload, inside the 5-second deadline: with stdin held open and no payload it exits 0 with no notice and no deadline warning, on Claude's and Codex's argv")]
    [Trait("Job", "contract: guard-system-hook.md the post-write hook waits at most 4 seconds for its payload, inside the 5-second deadline: with stdin held open and no payload it exits 0 with no notice and no deadline warning, on Claude's and Codex's argv")]
    [InlineData("claude")]
    [InlineData("codex")]
    public void AnOpenStdinWithNoPayload_EndsTheWaitBeforeTheDeadline(string host)
    {
        var project = Project();

        var result = RunIn(project, "", Bound, "dotnet", Dydo(host == "claude" ? Claude : Codex));

        Assert.True(result.ExitCode == 0, $"exit {result.ExitCode}\n{result.Stderr}");
        Assert.Null(Context(result));
        Assert.DoesNotContain("deadline", result.Stderr);
    }

    [Fact]
    [Feature("dydo.guard"), EndToEndTest, Trap("a late hook payload was called a missing session")]
    [Trait("Job", "trap: DYD-4850 a late hook payload was called a missing session")]
    public void PreToolUse_OpenStdin_RefusesWithRetryAdvice()
    {
        var result = RunIn(Project(), "", Bound, "dotnet", Dydo(["guard", "--host", "claude"]));
        Assert.Equal(0, result.ExitCode);
        using var json = JsonDocument.Parse(result.Stdout);
        var output = json.RootElement.GetProperty("hookSpecificOutput");
        Assert.Equal("deny", output.GetProperty("permissionDecision").GetString());
        var reason = output.GetProperty("permissionDecisionReason").GetString();
        Assert.Contains("timed out", reason);
        Assert.Contains("again", reason);
    }

    [SkippableFact]
    [Feature("dydo.guard"), EndToEndTest, Contract("guard-system-hook.md a written file with no length, such as a FIFO, is not read; trap: a FIFO under skills/ hung the hook in its read")]
    [Trait("Job", "contract: guard-system-hook.md a written file with no length, such as a FIFO, is not read; trap: DYD-1892 a FIFO under skills/ hung the hook in its read")]
    public void AFifoUnderSkills_IsNotRead()
    {
        SkipWithoutPosixTools();
        var project = Project();
        var fifo = Fifo(Path.Combine(project, "skills", "grill", "PIPE.md"));

        var result = RunIn(project, PostWrite("Write", fifo, project), TimeSpan.Zero, "dotnet", Dydo(Codex));

        Assert.Equal(0, result.ExitCode);
        Assert.Null(Context(result));
        Assert.True(result.Elapsed < TimeSpan.FromSeconds(4), $"took {result.Elapsed}");
    }

    [SkippableFact]
    [Feature("dydo.guard"), EndToEndTest, Contract("guard-system-hook.md the check runs under a 5-second deadline, past which it is abandoned with a warning and still shows each comment whose marker it claimed; trap: / a FIFO at a second project's dydo.json hung the check, and its timeout spent the first file's marker unseen")]
    [Trait("Job", "contract: guard-system-hook.md the check runs under a 5-second deadline, past which it is abandoned with a warning and still shows each comment whose marker it claimed; trap: DYD-1895/DYD-1898 a FIFO at a second project's dydo.json hung the check, and its timeout spent the first file's marker unseen")]
    public void ACheckPastItsDeadline_ShowsWhatItFound()
    {
        SkipWithoutPosixTools();
        var good = Project();
        var goodSkill = Write(good, "skills/grill/SKILL.md", $"# Grill\n{Credit}\n");
        var stuck = Project();
        var stuckSkill = Write(stuck, "skills/tdd/SKILL.md", $"# TDD\n{Credit}\n");
        File.Delete(Path.Combine(stuck, "dydo.json"));
        Fifo(Path.Combine(stuck, "dydo.json"));

        var result = RunIn(good, Patch(good, goodSkill, stuckSkill), TimeSpan.Zero, "dotnet", Dydo(Codex));

        Assert.Equal(0, result.ExitCode);
        Assert.StartsWith("WARNING:", result.Stderr);
        Assert.Contains("deadline", result.Stderr);
        Assert.Contains("skills/grill/SKILL.md:2:", Context(result));
        Assert.True(result.Elapsed >= TimeSpan.FromSeconds(5) && result.Elapsed < TimeSpan.FromSeconds(8.5), $"took {result.Elapsed}");
    }

    [Fact]
    [Feature("dydo.guard"), EndToEndTest, Trap("a marker that could not be written in one project cost another project's comment its notice")]
    [Trait("Job", "trap: DYD-1900 a marker that could not be written in one project cost another project's comment its notice")]
    public void AMarkerThatCannotBeWritten_CostsNoOtherCommentItsNotice()
    {
        var good = Project();
        var goodSkill = Write(good, "skills/grill/SKILL.md", $"# Grill\n{Credit}\n");
        var broken = Project();
        var brokenSkill = Write(broken, "skills/tdd/SKILL.md", $"# TDD\n{Credit}\n");
        var markers = Path.Combine(broken, "dydo", "_system", ".local");
        if (Directory.Exists(markers)) Directory.Delete(markers, recursive: true);
        File.WriteAllText(markers, "not a directory");

        var result = RunIn(good, Patch(good, goodSkill, brokenSkill), TimeSpan.Zero, "dotnet", Dydo(Codex));

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("skills/grill/SKILL.md:2:", Context(result));
        Assert.DoesNotContain("skills/tdd/SKILL.md", Context(result));
    }

    [Theory]
    [Feature("dydo.guard"), EndToEndTest, Contract("guard-system-hook.md --post-write chooses the lane before the payload is read, so no payload, however malformed or deeply nested, leads it into a refusal: every outcome is exit 0 with no decision")]
    [Trait("Job", "contract: guard-system-hook.md --post-write chooses the lane before the payload is read, so no payload, however malformed or deeply nested, leads it into a refusal: every outcome is exit 0 with no decision")]
    [InlineData("claude", "offlimits")]
    [InlineData("codex", "pretooluse")]
    [InlineData("claude", "malformed")]
    [InlineData("codex", "deep")]
    public void ThePostWriteHook_NeverRefuses(string host, string payload)
    {
        var project = Project();
        var stdin = payload switch
        {
            "offlimits" => PostWrite("Write", Path.Combine(project, ".env"), project),
            "pretooluse" => JsonSerializer.Serialize(new
            {
                session_id = "e2e", hook_event_name = "PreToolUse", tool_name = "Edit", cwd = project,
                tool_input = new { file_path = Path.Combine(project, "dydo", "index.md") },
            }),
            "malformed" => "{\"session_id\":\"e2e\",\"tool_name\":",
            _ => new string('[', 100_000) + new string(']', 100_000),
        };

        var result = RunIn(project, stdin, TimeSpan.Zero, "dotnet", Dydo(host == "claude" ? Claude : Codex));

        Assert.True(result.ExitCode == 0, $"exit {result.ExitCode}\n{result.Stderr}");
        Assert.DoesNotContain("permissionDecision", result.Stdout);
        Assert.DoesNotContain("BLOCKED", result.Stdout + result.Stderr);
    }

    private static void SkipWithoutPosixTools() =>
        Skip.If(OperatingSystem.IsWindows(), "FIFOs and a deletable working directory need a POSIX host");

    private string[] Dydo(string[] arguments) => [_dllPath, .. arguments];

    private string Folder(string prefix)
    {
        var folder = FixtureRoot.CreateFolder(prefix);
        _folders.Add(folder);
        return folder;
    }

    private string Project()
    {
        var project = Folder("dydo-e2e-postwrite-");
        var foreign = FixtureRoot.ConfigsDeciding(project).ToList();
        Assert.True(foreign.Count == 0, $"A dydo.json above the case's project would decide it: {string.Join(", ", foreign)}");
        var init = RunIn(project, "", TimeSpan.Zero, "dotnet", Dydo(["init", "none"]));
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

    private static string PostWrite(string tool, string path, string cwd) =>
        JsonSerializer.Serialize(new
        {
            session_id = "e2e", hook_event_name = "PostToolUse", tool_name = tool, cwd,
            tool_input = new { file_path = path },
        });

    private static string Patch(string cwd, string first, string second) =>
        JsonSerializer.Serialize(new
        {
            session_id = "e2e", hook_event_name = "PostToolUse", tool_name = "apply_patch", turn_id = "t", cwd,
            tool_input = new { command = $"*** Begin Patch\n*** Update File: {first}\n@@\n+x\n*** Update File: {second}\n@@\n+x\n*** End Patch\n" },
        });

    private static string? Context(Outcome result)
    {
        if (result.Stdout.Trim().Length == 0)
            return null;
        using var json = JsonDocument.Parse(result.Stdout);
        var output = json.RootElement.GetProperty("hookSpecificOutput");
        Assert.Equal("PostToolUse", output.GetProperty("hookEventName").GetString());
        return output.GetProperty("additionalContext").GetString();
    }

    private sealed record Outcome(int ExitCode, string Stdout, string Stderr, TimeSpan Elapsed);

    private Outcome RunIn(string workingDirectory, string stdin, TimeSpan delay, string file, string[] arguments)
    {
        var start = new ProcessStartInfo(file)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = workingDirectory,
        };
        foreach (var (name, value) in _host.Variables)
            if (value == null) start.Environment.Remove(name);
            else start.Environment[name] = value;
        foreach (var argument in arguments) start.ArgumentList.Add(argument);

        var watch = Stopwatch.StartNew();
        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        _ = Task.Run(async () =>
        {
            await Task.Delay(delay);
            try
            {
                await process.StandardInput.WriteAsync(stdin);
                process.StandardInput.Close();
            }
            catch (Exception e) when (e is IOException or InvalidOperationException) { }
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

namespace DynaDocs.Tests.Integration.GuardHook;

using System.Text.Json;
using DynaDocs.Commands;

/// <summary>
/// The skill-credit nudge (DYD-1885): the PostToolUse hook reads a landed file under skills/ from disk
/// and tells the agent once, through additionalContext, to move each credit comment to
/// third-party-notices/. It never denies (dydo/understand/guard-system-hook.md).
/// </summary>
[Collection("Integration")]
public sealed class GuardHookSkillCreditTests : GuardHookCaseBase
{
    private const string Credit = "<!-- Adapted from someone/skills grill at 0123456 (MIT). -->";

    private static string PostWrite(string toolName, string path) =>
        Hook(toolName, new Dictionary<string, string> { ["file_path"] = path }, hookEvent: "PostToolUse");

    // The hook as dydo init wires it: the --post-write marker picks the lane before the payload is read.
    private Task<CommandResult> AfterWriteAsync(string payload) => GuardWithStdinAsync(payload, "--post-write");

    // The additionalContext of the one PostToolUse object on stdout, or null when stdout is empty.
    private static string? Context(CommandResult result)
    {
        Assert.True(result.ExitCode == 0, $"exit {result.ExitCode}, stderr: {result.Stderr}");
        if (result.Stdout.Length == 0)
            return null;
        using var json = JsonDocument.Parse(result.Stdout.Trim());
        var output = json.RootElement.GetProperty("hookSpecificOutput");
        Assert.Equal("PostToolUse", output.GetProperty("hookEventName").GetString());
        return output.GetProperty("additionalContext").GetString();
    }

    [Theory]
    [Trait("Job", "contract: DYD-1885 a Write, Edit or MultiEdit that lands a credit comment in a skill file is told once to move it to third-party-notices/")]
    [InlineData("Write")]
    [InlineData("Edit")]
    [InlineData("MultiEdit")]
    public async Task ALandedCredit_IsShownOnce(string tool)
    {
        await InitProjectAsync("none");
        WriteFile("skills/grill/SKILL.md", $"# Grill\n\n{Credit}\n");
        var path = Path.Combine(TestDir, "skills", "grill", "SKILL.md");

        var first = Context(await AfterWriteAsync(PostWrite(tool, path)));
        var again = Context(await AfterWriteAsync(PostWrite(tool, path)));

        Assert.NotNull(first);
        Assert.Contains("third-party-notices/", first);
        Assert.Contains($"skills/grill/SKILL.md:3: {Credit}", first);
        Assert.Null(again);
    }

    [Fact]
    [Trait("Job", "contract: DYD-1885 a second credit in the same skill file is shown, the one already shown is not")]
    public async Task ANewCredit_IsShown_TheShownOneIsNot()
    {
        await InitProjectAsync("none");
        var path = Path.Combine(TestDir, "skills", "grill", "SKILL.md");
        WriteFile("skills/grill/SKILL.md", $"# Grill\n{Credit}\n");
        await AfterWriteAsync(PostWrite("Write", path));
        WriteFile("skills/grill/SKILL.md", $"# Grill\n{Credit}\n<!-- Credit: Dex Horthy -->\n");

        var context = Context(await AfterWriteAsync(PostWrite("Edit", path)));

        Assert.NotNull(context);
        Assert.Contains("skills/grill/SKILL.md:3: <!-- Credit: Dex Horthy -->", context);
        Assert.DoesNotContain(Credit, context);
    }

    [Theory]
    [Trait("Job", "contract: DYD-1885 no nudge on an ordinary write: a skill without a credit, a credit outside skills/, a file over 8 MiB, a deleted file")]
    [InlineData("skills/grill/SKILL.md", "# Grill\n\n<!-- Updated timeout from 5 to 10 seconds. -->\n")]
    [InlineData("docs/notes.md", "# Notes\n\n" + Credit + "\n")]
    [InlineData("other/skills/grill/SKILL.md", "# Grill\n\n" + Credit + "\n")]
    [InlineData("skills/grill/BIG.md", null)]
    [InlineData("skills/grill/GONE.md", "")]
    public async Task AnOrdinaryWrite_GetsNoNudge(string relative, string? text)
    {
        await InitProjectAsync("none");
        var path = Path.Combine(TestDir, relative);
        if (text == null)
            WriteFile(relative, Credit + "\n" + new string('x', (int)GuardCommand.SkillCreditMaxFileBytes));
        else if (text.Length > 0)
            WriteFile(relative, text);

        var result = await AfterWriteAsync(PostWrite("Write", path));

        Assert.Null(Context(result));
    }

    [Fact]
    [Trait("Job", "contract: DYD-1885 a Codex apply_patch is judged by the files it landed, a relative path resolving at the hook's cwd")]
    public async Task ACodexPatch_IsJudgedByTheLandedFiles()
    {
        await InitProjectAsync("none");
        WriteFile("skills/grill/SKILL.md", $"# Grill\n{Credit}\n");
        WriteFile("skills/tdd/SKILL.md", "# TDD\n");
        var payload = Hook("apply_patch", new
        {
            command = "*** Begin Patch\n*** Update File: skills/grill/SKILL.md\n@@\n+" + Credit + "\n*** Update File: skills/tdd/SKILL.md\n@@\n+x\n*** End Patch\n"
        }, cwd: TestDir, codex: true, hookEvent: "PostToolUse");

        var context = Context(await AfterWriteAsync(payload));

        Assert.NotNull(context);
        Assert.Contains($"skills/grill/SKILL.md:2: {Credit}", context);
        Assert.DoesNotContain("skills/tdd", context);
    }

    [SkippableFact]
    [Trait("Job", "contract: DYD-1885 a write through a host's skill projection (.claude/skills/<name>, a relative link) is judged where it landed, under skills/")]
    public async Task AWriteThroughTheProjection_IsJudgedUnderSkills()
    {
        await InitProjectAsync("none");
        WriteFile("skills/engineering/grill/SKILL.md", $"# Grill\n{Credit}\n");
        Directory.CreateDirectory(Path.Combine(TestDir, ".claude", "skills"));
        var link = Path.Combine(TestDir, ".claude", "skills", "grill");
        try { Directory.CreateSymbolicLink(link, Path.Combine("..", "..", "skills", "engineering", "grill")); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Skip.If(true, $"no symbolic links here: {e.Message}"); }

        var context = Context(await AfterWriteAsync(PostWrite("Edit", Path.Combine(link, "SKILL.md"))));

        Assert.NotNull(context);
        Assert.Contains($"skills/engineering/grill/SKILL.md:2: {Credit}", context);
    }

    [Fact]
    [Trait("Job", "trap: DYD-1892 a PostToolUse payload whose typed reading failed lost its event and was denied as a PreToolUse call")]
    public async Task AMalformedPostToolUsePayload_IsNeverDenied()
    {
        await InitProjectAsync("none");
        const string payload = """{"session_id":"s","hook_event_name":"PostToolUse","tool_name":"Write","tool_input":{"file_path":7}}""";

        var wired = await AfterWriteAsync(payload);
        var unmarked = await GuardWithStdinAsync(payload);

        Assert.Null(Context(wired));
        Assert.Null(Context(unmarked));
        Assert.Contains("WARNING: Failed to parse hook input", unmarked.Stderr);
    }

    [Fact]
    [Trait("Job", "trap: DYD-1895 a payload too deep for either parser lost its PostToolUse event and was denied as a PreToolUse call")]
    public async Task APayloadTooDeepToParse_IsNeverDenied_OnTheWiredHook()
    {
        await InitProjectAsync("none");
        var nested = new string('[', 70) + new string(']', 70);
        var payload = $$"""{"session_id":"s","hook_event_name":"PostToolUse","tool_name":"Write","tool_input":{"file_path":"x"},"tool_response":{{nested}}}""";

        var result = await AfterWriteAsync(payload);

        Assert.Null(Context(result));
    }

    [SkippableFact]
    [Trait("Job", "trap: DYD-1895 a FIFO at dydo.json hung the nudge in its config read; the lane abandons any check past its deadline")]
    public async Task ACheckPastItsDeadline_IsAbandoned_AndTheHookExitsZero()
    {
        Skip.If(OperatingSystem.IsWindows(), "no FIFOs on Windows");
        await InitProjectAsync("none");
        WriteFile("skills/grill/SKILL.md", $"# Grill\n{Credit}\n");
        var config = Path.Combine(TestDir, "dydo.json");
        File.Delete(config);
        using (var mkfifo = System.Diagnostics.Process.Start("mkfifo", [config]))
            await mkfifo.WaitForExitAsync();
        Skip.IfNot(File.Exists(config), "mkfifo is not available");

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var result = await AfterWriteAsync(PostWrite("Write", Path.Combine(TestDir, "skills", "grill", "SKILL.md")));
        watch.Stop();
        // Release the abandoned reader: a writer that opens and closes the FIFO gives it end of file.
        // The open waits for a reader, so it runs aside and the case never waits on it.
        var release = Task.Run(() => { using var writer = new FileStream(config, FileMode.Open, FileAccess.Write); });
        await Task.WhenAny(release, Task.Delay(TimeSpan.FromSeconds(2)));

        Assert.Null(Context(result));
        Assert.Contains("ran past its deadline", result.Stderr);
        Assert.True(watch.Elapsed < GuardCommand.PostWriteDeadline + TimeSpan.FromSeconds(10), $"took {watch.Elapsed}");
    }

    [Fact]
    [Trait("Job", "trap: DYD-1895 a working directory that cannot resolve could throw out of the hook")]
    public async Task AnUnresolvableWorkingDirectory_StillExitsZero()
    {
        await InitProjectAsync("none");
        var payload = Hook("Write", new Dictionary<string, string> { ["file_path"] = "skills/x.md" },
            cwd: "relative\0bad", hookEvent: "PostToolUse");

        var result = await AfterWriteAsync(payload);

        Assert.Null(Context(result));
    }

    [SkippableFact]
    [Trait("Job", "trap: DYD-1892 a FIFO under skills/ hung the PostToolUse hook in its read")]
    public async Task AFifoUnderSkills_DoesNotHangTheHook()
    {
        Skip.If(OperatingSystem.IsWindows(), "no FIFOs on Windows");
        await InitProjectAsync("none");
        Directory.CreateDirectory(Path.Combine(TestDir, "skills", "grill"));
        var fifo = Path.Combine(TestDir, "skills", "grill", "PIPE.md");
        using (var mkfifo = System.Diagnostics.Process.Start("mkfifo", [fifo]))
            await mkfifo.WaitForExitAsync();
        Skip.IfNot(File.Exists(fifo), "mkfifo is not available");

        var run = Task.Run(() => AfterWriteAsync(PostWrite("Write", fifo)));
        var finished = await Task.WhenAny(run, Task.Delay(TimeSpan.FromSeconds(20)));

        Assert.True(finished == run, "the hook hung on a FIFO");
        Assert.Null(Context(await run));
    }

    [Fact]
    [Trait("Job", "trap: DYD-1892 an unreadable target dropped the notice of another file in the same patch, whose marker was already written")]
    public async Task AnUnreadableTarget_CostsNoOtherFileItsNotice()
    {
        await InitProjectAsync("none");
        WriteFile("skills/grill/GOOD.md", $"# Good\n{Credit}\n");
        WriteFile("skills/grill/BAD.md", "x");
        using var holder = MakeUnopenable(Path.Combine(TestDir, "skills", "grill", "BAD.md"));
        var payload = Hook("apply_patch", new
        {
            command = "*** Begin Patch\n*** Update File: skills/grill/GOOD.md\n@@\n+x\n*** Update File: skills/grill/BAD.md\n@@\n+x\n*** End Patch\n"
        }, cwd: TestDir, codex: true, hookEvent: "PostToolUse");

        var context = Context(await AfterWriteAsync(payload));

        Assert.NotNull(context);
        Assert.Contains($"skills/grill/GOOD.md:2: {Credit}", context);
    }

    [SkippableFact]
    [Trait("Job", "trap: DYD-1892 on Linux the root-level file 'skills\\outside.md' was read as skills/outside.md")]
    public async Task ABackslashInAFileName_IsNoSeparator()
    {
        Skip.If(OperatingSystem.IsWindows(), "a backslash is a separator on Windows");
        await InitProjectAsync("none");
        WriteFile("skills\\outside.md", $"# Outside\n{Credit}\n");

        var result = await AfterWriteAsync(PostWrite("Write", Path.Combine(TestDir, "skills\\outside.md")));

        Assert.Null(Context(result));
    }

    [Fact]
    [Trait("Job", "contract: DYD-1885 the PostToolUse hook never denies: a write to an off-limits path, or an unreadable skill file, still exits 0 with no decision")]
    public async Task ThePostToolUseHook_NeverDenies()
    {
        await InitProjectAsync("none");
        WriteFile("skills/grill/SKILL.md", "x");
        using var holder = MakeUnopenable(Path.Combine(TestDir, "skills", "grill", "SKILL.md"));

        var offLimits = await AfterWriteAsync(PostWrite("Edit", Path.Combine(TestDir, ".env")));
        var unreadable = await AfterWriteAsync(PostWrite("Edit", Path.Combine(TestDir, "skills", "grill", "SKILL.md")));

        Assert.Null(Context(offLimits));
        Assert.Null(Context(unreadable));
    }
}

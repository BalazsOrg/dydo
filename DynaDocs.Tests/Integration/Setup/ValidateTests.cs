namespace DynaDocs.Tests.Integration.Setup;

using System.Text.Json.Nodes;

/// <summary>
/// <c>dydo validate</c> as a user runs it (dydo-commands-utilities.md "dydo validate" and Exit Codes;
/// configuration.md Nudges): errors exit 1, a missing Claude guard is one warning and exit 0.
/// </summary>
[Collection("Integration")]
public sealed class ValidateTests : SetupCaseBase
{
    private const string Settings = ".claude/settings.json";

    private void AddNudge(JsonObject nudge)
    {
        var config = Json("dydo.json").AsObject();
        if (config["nudges"] is not JsonArray nudges) config["nudges"] = nudges = [];
        nudges.Add(nudge);
        WriteText("dydo.json", config.ToJsonString());
    }

    private static JsonObject Nudge(string pattern = "rm -rf", string message = "Ask first.", string severity = "warn") =>
        new() { ["pattern"] = pattern, ["message"] = message, ["severity"] = severity };

    private static void AssertPasses(CommandResult result) =>
        Assert.True(result.ExitCode == 0 && !result.Stderr.Contains("Errors") && !result.Stderr.Contains("Warnings"),
            $"exit {result.ExitCode}, expected a clean pass\n{result.Stdout}\n{result.Stderr}");

    private static void AssertOneGuardWarning(CommandResult result)
    {
        Assert.True(result.ExitCode == 0, $"exit {result.ExitCode}, expected 0: a warning alone keeps the exit code\n{result.Stderr}");
        Assert.Contains("Warnings (1):", result.Stderr);
        Assert.Contains($"{Settings}:", result.Stderr);
        Assert.DoesNotContain("Errors", result.Stderr);
    }

    [Theory]
    [InlineData("none")]
    [InlineData("claude")]
    [InlineData("codex")]
    [InlineData("all")]
    [Trait("Job", "trap: DYD-1734 carried: a fresh init validates with no Claude warning, with or without Claude settings")]
    public async Task FreshInit_Validates(string integration)
    {
        await InitAsync(integration);

        AssertPasses(await DydoAsync("validate"));
    }

    [Theory]
    [InlineData("command")]
    [InlineData("new-file")]
    [InlineData(null)]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo validate: a well-formed nudge with match absent, command or new-file passes")]
    public async Task AWellFormedNudge_Passes(string? match)
    {
        await InitAsync("none");
        var nudge = Nudge();
        if (match != null) nudge["match"] = match;
        AddNudge(nudge);

        AssertPasses(await DydoAsync("validate"));
    }

    [Theory]
    [InlineData("pattern", "(unclosed")]
    [InlineData("pattern", "")]
    [InlineData("message", "")]
    [InlineData("severity", "loud")]
    [InlineData("audience", "nobody-at-all")]
    [InlineData("match", "file")]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo validate and Exit Codes: a bad nudge pattern, message, severity, audience or match is an error, exit 1")]
    public async Task ABadNudgeField_IsAnError(string field, string value)
    {
        await InitAsync("none");
        var nudge = Nudge();
        nudge[field] = value;
        AddNudge(nudge);

        var result = await DydoAsync("validate");

        Assert.True(result.ExitCode == 1, $"exit {result.ExitCode}, expected 1\n{result.Stdout}\n{result.Stderr}");
        Assert.Contains("dydo.json:", result.Stderr);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("no guard")]
    [InlineData("bare dydo guard")]
    [InlineData("guard only in settings.local.json")]
    [InlineData("not valid JSON")]
    [InlineData("not an object")]
    [InlineData("hooks not an object")]
    [InlineData("PreToolUse not an array")]
    [InlineData("cannot be opened")]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo validate: with integrations.claude, settings that do not run dydo guard --host claude give one warning against .claude/settings.json, exit 0")]
    public async Task AClaudeProjectWithoutItsCommittedGuard_GetsOneWarning(string shape)
    {
        await InitAsync("claude");
        const string Guard = """{ "hooks": { "PreToolUse": [ { "matcher": "Bash", "hooks": [ { "type": "command", "command": "dydo guard --host claude" } ] } ] } }""";
        switch (shape)
        {
            case "missing": File.Delete(PathOf(Settings)); break;
            case "no guard": WriteText(Settings, """{ "hooks": { "PreToolUse": [] } }"""); break;
            case "bare dydo guard": WriteText(Settings, Guard.Replace(" --host claude", "")); break;
            case "guard only in settings.local.json":
                WriteText(Settings, "{}");
                WriteText(".claude/settings.local.json", Guard);
                break;
            case "not valid JSON": WriteText(Settings, "{ \"hooks\": "); break;
            case "not an object": WriteText(Settings, "[]"); break;
            case "hooks not an object": WriteText(Settings, """{ "hooks": [] }"""); break;
            case "PreToolUse not an array": WriteText(Settings, """{ "hooks": { "PreToolUse": {} } }"""); break;
            case "cannot be opened": MakeUnopenable(); break;
        }

        AssertOneGuardWarning(await DydoAsync("validate"));
    }

    // A file that exists and cannot be opened, for root too: off Windows a link to itself; on
    // Windows a handle with no sharing, held until the case ends.
    private FileStream? _holder;

    private void MakeUnopenable()
    {
        var path = PathOf(Settings);
        File.Delete(path);
        if (OperatingSystem.IsWindows())
        {
            File.WriteAllText(path, "{}");
            _holder = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        else
        {
            File.CreateSymbolicLink(path, path);
        }
        Assert.True(File.Exists(path) || new FileInfo(path).LinkTarget != null, "the unopenable fixture does not exist");
        Assert.ThrowsAny<IOException>(() => File.ReadAllText(path));
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo validate: the guard counts whatever its matcher")]
    public async Task TheGuardUnderAnyMatcher_Counts()
    {
        await InitAsync("claude");
        WriteText(Settings, """{ "hooks": { "PreToolUse": [ { "matcher": "Read", "hooks": [ { "type": "command", "command": "dydo guard --host claude" } ] } ] } }""");

        AssertPasses(await DydoAsync("validate"));
        _holder?.Dispose();
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo validate: the Claude check runs only when dydo.json records integrations.claude")]
    public async Task WithoutTheClaudeIntegration_NoSettingsAreChecked()
    {
        await InitAsync("codex");
        WriteText(Settings, "{ \"hooks\": ");

        AssertPasses(await DydoAsync("validate"));
    }

    [Fact]
    [Trait("Job", "trap: DYD-1734 carried: rejoining Claude clears the reported missing guard, as the warning's fix says")]
    public async Task RejoiningClaude_ClearsTheWarning()
    {
        await InitAsync("claude");
        WriteText(Settings, "{}");
        AssertOneGuardWarning(await DydoAsync("validate"));

        await InitAsync("claude", "--join");

        AssertPasses(await DydoAsync("validate"));
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo validate --root: validates the project containing the given folder, not the current one")]
    public async Task Root_ValidatesTheNamedProject()
    {
        await InitAsync("none");
        AddNudge(Nudge(severity: "loud"));
        Environment.CurrentDirectory = Home;

        var named = await DydoAsync("validate", "--root", PathOf("dydo/guides"));

        Assert.True(named.ExitCode == 1, $"exit {named.ExitCode}, expected the named project's error\n{named.Stderr}");
        Assert.Contains("loud", named.Stderr);
    }
}

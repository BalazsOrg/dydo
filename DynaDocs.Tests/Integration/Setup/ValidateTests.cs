namespace DynaDocs.Tests.Integration.Setup;

using System.Text.Json.Nodes;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class ValidateTests : SetupCaseBase
{
    private const string Settings = ".claude/settings.json";
    private const string Guard = "dydo guard --host claude";

    private void AddNudge(JsonObject nudge)
    {
        var config = Json("dydo.json").AsObject();
        if (config["nudges"] is not JsonArray nudges) config["nudges"] = nudges = [];
        nudges.Add(nudge);
        WriteText("dydo.json", config.ToJsonString());
    }

    private static JsonObject Nudge(string pattern = "rm -rf", string message = "Ask first.", string severity = "warn") =>
        new() { ["pattern"] = pattern, ["message"] = message, ["severity"] = severity };

    private static string Entry(string matcher, params string[] commands) =>
        $$"""{ "matcher": "{{matcher}}", "hooks": [ {{string.Join(", ", commands.Select(c => $$"""{ "type": "command", "command": "{{c}}" }"""))}} ] }""";

    private static void AssertPasses(CommandResult result) =>
        Assert.True(result.ExitCode == 0 && !result.Stderr.Contains("Errors") && !result.Stderr.Contains("Warnings"),
            $"exit {result.ExitCode}, expected a clean pass\n{result.Stdout}\n{result.Stderr}");

    private static void AssertOneGuardWarning(CommandResult result, string? firstStep = null)
    {
        Assert.True(result.ExitCode == 0, $"exit {result.ExitCode}, expected 0: a warning alone keeps the exit code\n{result.Stderr}");
        Assert.Contains("Warnings (1):", result.Stderr);
        Assert.DoesNotContain("Errors", result.Stderr);
        var line = result.Stderr.Split('\n').FirstOrDefault(l => l.Contains($"{Settings}:", StringComparison.Ordinal));
        Assert.True(line != null, $"No warning against {Settings}:\n{result.Stderr}");
        Assert.Contains("Cannot confirm the dydo guard", line);
        Assert.Contains("dydo init claude --join", line);
        if (firstStep != null) Assert.Contains(firstStep, line);
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Trap("carried: a fresh init validates with no Claude warning, with or without Claude settings")]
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

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Trap("init and validate silently passed when Git would omit both hosts' hooks from a clone")]
    [Trait("Job", "trap: DYD-4372: init and validate silently passed when Git would omit both hosts' hooks from a clone")]
    public async Task IgnoredHooksWarnUntilTracked()
    {
        PushedRepository.Git(TestDir, "init");
        WriteText(".gitignore", ".claude/\r\n.codex/\r\n");
        const string Codex = ".codex/hooks.json";

        var init = await InitAsync("all");
        var validation = await DydoAsync("validate", "--root", PathOf("dydo"));

        validation.AssertSuccess();
        foreach (var output in new[] { init.Stdout, validation.Stderr })
            foreach (var file in new[] { Settings, Codex })
                Assert.Contains(output.Split('\n'), line => line.Contains(file) &&
                    line.Contains("ignor", StringComparison.OrdinalIgnoreCase) && line.Contains("clone"));

        PushedRepository.Git(TestDir, "add", "-f", "--", Settings, Codex);
        AssertPasses(await DydoAsync("validate"));
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-utilities.md dydo validate and Exit Codes: validate checks dydo.json; without one it is an error, exit 1")]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo validate and Exit Codes: validate checks dydo.json; without one it is an error, exit 1")]
    public async Task WithoutADydoJson_ValidateReportsAnError()
    {
        var result = await DydoAsync("validate");

        Assert.True(result.ExitCode == 1, $"exit {result.ExitCode}, expected 1\n{result.Stdout}\n{result.Stderr}");
        Assert.Contains("dydo.json", result.Stderr);
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-utilities.md dydo validate: a well-formed nudge with match absent, command or new-file passes")]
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
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-utilities.md dydo validate and Exit Codes: a bad nudge pattern, message, severity, audience or match is an error, exit 1")]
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
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-utilities.md dydo validate: with integrations.claude, settings that do not run dydo guard --host claude under PreToolUse give one warning against .claude/settings.json naming the fix, exit 0")]
    [InlineData("missing", null)]
    [InlineData("no guard", null)]
    [InlineData("bare dydo guard", null)]
    [InlineData("guard only in settings.local.json", "Local settings were not checked")]
    [InlineData("guard only under PostToolUse", null)]
    [InlineData("not valid JSON", "Fix the JSON")]
    [InlineData("not an object", "Fix the JSON")]
    [InlineData("hooks not an object", "Fix the JSON")]
    [InlineData("PreToolUse not an array", "Fix the JSON")]
    [InlineData("cannot be opened", "readable")]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo validate: with integrations.claude, settings that do not run dydo guard --host claude under PreToolUse give one warning against .claude/settings.json naming the fix, exit 0")]
    public async Task AClaudeProjectWithoutItsCommittedGuard_GetsOneWarning(string shape, string? firstStep)
    {
        await InitAsync("claude");
        var guarded = $$"""{ "hooks": { "PreToolUse": [ {{Entry("Bash", Guard)}} ] } }""";
        FileStream? holder = null;
        switch (shape)
        {
            case "missing": File.Delete(PathOf(Settings)); break;
            case "no guard": WriteText(Settings, """{ "hooks": { "PreToolUse": [] } }"""); break;
            case "bare dydo guard": WriteText(Settings, guarded.Replace(" --host claude", "")); break;
            case "guard only in settings.local.json":
                WriteText(Settings, "{}");
                WriteText(".claude/settings.local.json", guarded);
                break;
            case "guard only under PostToolUse": WriteText(Settings, guarded.Replace("PreToolUse", "PostToolUse")); break;
            case "not valid JSON": WriteText(Settings, "{ \"hooks\": "); break;
            case "not an object": WriteText(Settings, "[]"); break;
            case "hooks not an object": WriteText(Settings, """{ "hooks": [] }"""); break;
            case "PreToolUse not an array": WriteText(Settings, """{ "hooks": { "PreToolUse": {} } }"""); break;
            case "cannot be opened": holder = MakeUnopenable(PathOf(Settings)); break;
        }

        try
        {
            AssertOneGuardWarning(await DydoAsync("validate"), firstStep);
        }
        finally
        {
            holder?.Dispose();
        }
    }

    private static FileStream? MakeUnopenable(string path)
    {
        File.Delete(path);
        FileStream? holder = null;
        if (OperatingSystem.IsWindows())
        {
            File.WriteAllText(path, "{}");
            holder = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        else
        {
            File.CreateSymbolicLink(path, path);
        }
        try
        {
            Assert.True(File.Exists(path) || new FileInfo(path).LinkTarget != null, "the unopenable fixture does not exist");
            Assert.ThrowsAny<IOException>(() => File.ReadAllText(path));
            return holder;
        }
        catch
        {
            holder?.Dispose();
            throw;
        }
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-utilities.md dydo validate: some PreToolUse hook running the guard counts, whatever its matcher and wherever it stands")]
    [InlineData("Read")]
    [InlineData("Bash|Edit")]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo validate: some PreToolUse hook running the guard counts, whatever its matcher and wherever it stands")]
    public async Task TheGuardAnywhereUnderPreToolUse_Counts(string matcher)
    {
        await InitAsync("claude");
        WriteText(Settings, $$"""{ "hooks": { "PreToolUse": [ {{Entry("Bash", "team-lint")}}, {{Entry(matcher, "team-audit", Guard)}} ] } }""");

        AssertPasses(await DydoAsync("validate"));
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-utilities.md dydo validate: the Claude check runs only when dydo.json records integrations.claude")]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo validate: the Claude check runs only when dydo.json records integrations.claude")]
    public async Task WithoutTheClaudeIntegration_NoSettingsAreChecked()
    {
        await InitAsync("codex");
        WriteText(Settings, "{ \"hooks\": ");

        AssertPasses(await DydoAsync("validate"));
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Trap("carried (claude-guard-wiring.feature): the warning names the fix, and running it, dydo init claude --join, clears the warning")]
    [Trait("Job", "trap: DYD-1734 carried (claude-guard-wiring.feature): the warning names the fix, and running it, dydo init claude --join, clears the warning")]
    public async Task RejoiningClaude_ClearsTheWarning()
    {
        await InitAsync("claude");
        WriteText(Settings, "{}");
        AssertOneGuardWarning(await DydoAsync("validate"));

        await InitAsync("claude", "--join");

        AssertPasses(await DydoAsync("validate"));
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-utilities.md dydo validate --root: validates the project containing the given folder, not the current one")]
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

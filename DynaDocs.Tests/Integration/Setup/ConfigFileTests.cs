namespace DynaDocs.Tests.Integration.Setup;

using System.Text;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class ConfigFileTests : SetupCaseBase
{
    private const string Valid = """{ "version": 1, "structure": { "root": "dydo" }, "nudges": [] }""";

    public static TheoryData<string, byte[]> Malformed() => new()
    {
        { "bytes not valid UTF-8", [.. Encoding.ASCII.GetBytes("{ \"version\": 1, \"scanExclude\": [\""), 0xC3, 0x28, .. Encoding.ASCII.GetBytes("\"] }")] },
        { "does not parse", Utf8("{ \"version\": 1,") },
        { "nudges of the wrong type", Utf8("""{ "version": 1, "nudges": "rm -rf" }""") },
        { "root of the wrong type", Utf8("""{ "version": 1, "structure": { "root": 5 } }""") },
        { "structure null", Utf8("""{ "version": 1, "structure": null }""") },
        { "structure.root null", Utf8("""{ "version": 1, "structure": { "root": null } }""") },
        { "nudges null", Utf8("""{ "version": 1, "nudges": null }""") },
        { "a nudge null", Utf8("""{ "version": 1, "nudges": [ null ] }""") },
        { "a scanExclude entry null", Utf8("""{ "version": 1, "scanExclude": [ null ] }""") },
        { "root holding a character no path can", Utf8("""{ "version": 1, "structure": { "root": "do\u0000cs" } }""") },
        { "root part longer than a file name", Utf8($$"""{ "version": 1, "structure": { "root": "{{new string('d', 256)}}" } }""") },
        { "root running through a file", Utf8("""{ "version": 1, "structure": { "root": "a-file/docs" } }""") },
    };

    public static TheoryData<string, byte[]> WellFormed() => new()
    {
        { "UTF-8 with a byte-order mark", [.. Encoding.UTF8.GetPreamble(), .. Utf8(Valid)] },
        { "UTF-16 LE marked", [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes(Valid)] },
        { "UTF-16 BE marked", [.. Encoding.BigEndianUnicode.GetPreamble(), .. Encoding.BigEndianUnicode.GetBytes(Valid)] },
        { "UTF-32 LE marked", [.. Encoding.UTF32.GetPreamble(), .. Encoding.UTF32.GetBytes(Valid)] },
        { "UTF-32 BE marked", [.. new UTF32Encoding(true, true).GetPreamble(), .. new UTF32Encoding(true, false).GetBytes(Valid)] },
        { "an empty root, meaning dydo", Utf8("""{ "version": 1, "structure": { "root": "" } }""") },
        { "a root whose folder does not exist", Utf8("""{ "version": 1, "structure": { "root": "not-made-yet" } }""") },
    };

    private static byte[] Utf8(string text) => new UTF8Encoding(false).GetBytes(text);

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Contract("configuration.md dydo.json: a malformed dydo.json is an error, never a default: validate reports it, exit 1")]
    [MemberData(nameof(Malformed))]
    [Trait("Job", "contract: configuration.md dydo.json: a malformed dydo.json is an error, never a default: validate reports it, exit 1")]
    public async Task AMalformedConfig_IsAValidationError(string shape, byte[] config)
    {
        WriteText("a-file", "not a folder\n");
        WriteBytes("dydo.json", config);

        var result = await DydoAsync("validate");

        Assert.True(result.ExitCode == 1, $"{shape}: exit {result.ExitCode}, expected 1\n{result.Stdout}\n{result.Stderr}");
        Assert.Contains("dydo.json", result.Stderr);
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Contract("configuration.md dydo.json: dydo check stops with an error naming dydo.json when it is malformed")]
    [MemberData(nameof(Malformed))]
    [Trait("Job", "contract: configuration.md dydo.json: dydo check stops with an error naming dydo.json when it is malformed")]
    public async Task AMalformedConfig_StopsCheck(string shape, byte[] config)
    {
        WriteText("a-file", "not a folder\n");
        WriteBytes("dydo.json", config);

        var result = await DydoAsync("check");

        Assert.True(result.ExitCode != 0, $"{shape}: exit 0, expected an error\n{result.Stdout}\n{result.Stderr}");
        Assert.Contains("dydo.json", result.Stdout + result.Stderr);
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Contract("configuration.md dydo.json: UTF-8 with or without a mark, marked UTF-16 or UTF-32, an empty root and a root not yet made are not malformed")]
    [MemberData(nameof(WellFormed))]
    [Trait("Job", "contract: configuration.md dydo.json: UTF-8 with or without a mark, marked UTF-16 or UTF-32, an empty root and a root not yet made are not malformed")]
    public async Task AWellFormedConfig_Validates(string shape, byte[] config)
    {
        await InitAsync("none");
        WriteBytes("dydo.json", config);

        var result = await DydoAsync("validate");

        Assert.True(result.ExitCode == 0 && !result.Stderr.Contains("Errors"), $"{shape}: exit {result.ExitCode}\n{result.Stdout}\n{result.Stderr}");
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Contract("configuration.md Fields: 2.x fields (work paths, skills, frameworkHashes) are unknown properties the runtime ignores safely")]
    [Trait("Job", "contract: configuration.md Fields: 2.x fields (work paths, skills, frameworkHashes) are unknown properties the runtime ignores safely")]
    public async Task A2xConfig_StillValidates()
    {
        await InitAsync("none");
        WriteText("dydo.json", """
            {
              "version": 1,
              "name": "legacy-project",
              "structure": { "root": "dydo", "tasks": "custom/tasks" },
              "integrations": { "claude": false, "codex": false },
              "paths": { "source": ["Commands/**"], "pathSets": { "backend": ["Services/**"] } },
              "skills": { "reviewer": true },
              "models": { "tiers": { "anthropic": { "strong": "claude-opus-4" } } },
              "scanExclude": ["node_modules"],
              "nudges": [ { "pattern": "rm -rf", "message": "Ask first.", "severity": "block", "tools": ["Bash"] } ],
              "frameworkHashes": { "reference/dydo-commands.md": "0123456789abcdef" }
            }
            """);

        var result = await DydoAsync("validate");

        Assert.True(result.ExitCode == 0 && !result.Stderr.Contains("Errors"), $"exit {result.ExitCode}\n{result.Stdout}\n{result.Stderr}");
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-utilities.md dydo validate --root: the project containing the folder is the nearest dydo.json above it")]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo validate --root: the project containing the folder is the nearest dydo.json above it")]
    public async Task TheNearestConfig_IsTheOneRead()
    {
        await InitAsync("none");
        WriteText("inner/dydo.json", """{ "version": 1, "nudges": [ { "pattern": "x", "message": "m", "severity": "loud" } ] }""");
        Directory.CreateDirectory(PathOf("inner/deeper"));

        var inner = await DydoAsync("validate", "--root", PathOf("inner/deeper"));
        var outer = await DydoAsync("validate", "--root", PathOf("dydo"));

        Assert.True(inner.ExitCode == 1 && inner.Stderr.Contains("loud"), $"inner: exit {inner.ExitCode}\n{inner.Stderr}");
        Assert.True(outer.ExitCode == 0, $"outer: exit {outer.ExitCode}\n{outer.Stderr}");
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Trap("de501340: a worktree inside the project resolved the main project's dydo root, not its own; the guard reads the worktree's own off-limits file")]
    [Trait("Job", "trap: de501340: a worktree inside the project resolved the main project's dydo root, not its own; the guard reads the worktree's own off-limits file")]
    public async Task AWorktreeInsideTheProject_ReadsItsOwnTree()
    {
        await InitAsync("none");
        const string Worktree = ".claude/worktrees/my-wt";
        WriteText($"{Worktree}/dydo.json", """{ "version": 1, "structure": { "root": "dydo" } }""");
        WriteText($"{Worktree}/dydo/files-off-limits.md", "# Files Off-Limits\n\n```\nworktree-only-secret/**\n```\n");

        var inMain = await GuardReadAsync(PathOf("worktree-only-secret/a.txt"));
        Environment.CurrentDirectory = PathOf(Worktree);
        var inWorktree = await GuardReadAsync(PathOf($"{Worktree}/worktree-only-secret/a.txt"));
        var ordinaryInWorktree = await GuardReadAsync(PathOf($"{Worktree}/src/app.cs"));

        inMain.AssertPreToolUseAllowed();
        Assert.Contains("off-limits", inWorktree.AssertPreToolUseDenied());
        ordinaryInWorktree.AssertPreToolUseAllowed();
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Trap("de501340: a worktree in dydo/_system/.local/worktrees resolved the main project's dydo root; a warn nudge's pass-through marker lands under the worktree's own root")]
    [Trait("Job", "trap: de501340: a worktree in dydo/_system/.local/worktrees resolved the main project's dydo root; a warn nudge's pass-through marker lands under the worktree's own root")]
    public async Task AWorktreeInTheMainProjectsSystemFolder_KeepsItsOwnWarnMarker()
    {
        await InitAsync("none");
        const string Worktree = "dydo/_system/.local/worktrees/my-wt";
        WriteText($"{Worktree}/dydo.json", """
            { "version": 1, "structure": { "root": "dydo" },
              "nudges": [ { "pattern": "worktree-warned-command", "message": "Ask first.", "severity": "warn" } ] }
            """);
        Directory.CreateDirectory(PathOf($"{Worktree}/dydo/_system/.local"));
        var mainLocal = PathOf("dydo/_system/.local");
        Directory.CreateDirectory(mainLocal);
        var mainBefore = Directory.GetFiles(mainLocal).ToHashSet();
        Environment.CurrentDirectory = PathOf(Worktree);

        var warned = await GuardWithStdinAsync(System.Text.Json.JsonSerializer.Serialize(new
        {
            session_id = "setup-worktree",
            hook_event_name = "PreToolUse",
            tool_name = "Bash",
            tool_input = new { command = "worktree-warned-command" },
        }));

        Assert.Contains("Ask first.", warned.AssertPreToolUseDenied());
        var mainNew = Directory.GetFiles(mainLocal).Where(f => !mainBefore.Contains(f)).ToList();
        Assert.True(mainNew.Count == 0, $"The main project's dydo/_system/.local gained: {string.Join(", ", mainNew)}");
        var worktreeLocal = Directory.GetFiles(PathOf($"{Worktree}/dydo/_system/.local")).Select(Path.GetFileName).ToList();
        Assert.True(worktreeLocal.Any(f => f != "last-validation"), $"No warn marker under the worktree's own root: {string.Join(", ", worktreeLocal)}");
    }

    private Task<CommandResult> GuardReadAsync(string path) => GuardWithStdinAsync(System.Text.Json.JsonSerializer.Serialize(new
    {
        session_id = "setup-worktree",
        hook_event_name = "PreToolUse",
        tool_name = "Read",
        tool_input = new { file_path = path },
    }));
}

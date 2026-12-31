namespace DynaDocs.Tests.Integration.Setup;

using System.Text;
using System.Text.Json.Nodes;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class DownstreamJoinTests : SetupCaseBase
{
    private const string ClaudeSettings = ".claude/settings.json";
    private const string ClaudeLocal = ".claude/settings.local.json";
    private const string CodexHooks = ".codex/hooks.json";
    private const string CodexConfig = ".codex/config.toml";

    private const string OldClaudeMatcher =
        "Edit|Write|Read|Bash|Glob|Grep|Agent|EnterPlanMode|ExitPlanMode|PowerShell|NotebookEdit|AskUserQuestion";
    private const string OldCodexMatcher = OldClaudeMatcher + "|apply_patch|shell_command|exec|local_shell|unified_exec";

    private static readonly DateTime Stamp = new(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly string Fixture = Path.Combine(AppContext.BaseDirectory, "TestData", "downstream-lc");

    public static TheoryData<string> BomEncodings => ["utf-16le", "utf-8", "utf-16be", "utf-32le", "utf-32be"];

    private void CopyFixture()
    {
        File.Copy(Path.Combine(Fixture, "dydo.json"), PathOf("dydo.json"));
        WriteBytes(ClaudeSettings, File.ReadAllBytes(Path.Combine(Fixture, "claude-settings.json")));
        WriteBytes(CodexHooks, File.ReadAllBytes(Path.Combine(Fixture, "codex-hooks.json")));
        WriteBytes(CodexConfig, File.ReadAllBytes(Path.Combine(Fixture, "codex-config.toml")));
    }

    private string Text(string relative) => PreservedText.Read(PathOf(relative));

    private static JsonObject Parse(string text) => JsonNode.Parse(text.TrimStart('\uFEFF'))!.AsObject();

    private static void AssertForeignHookLinesIdentical(string original, string result)
    {
        var foreign = original.Split('\n').Where(line => line.Contains("node -e", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, foreign.Count);
        var lines = result.Split('\n');
        Assert.All(foreign, line => Assert.Contains(line, lines));
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Trap("join rewrote a downstream project's committed Claude settings; it changes only dydo's lines, keeps the BOM and the project's own hooks byte for byte, and adds no machine allow list (DR 056 §2)")]
    [InlineData("claude")]
    [InlineData("all")]
    [Trait("Job", "trap: DYD-392: join rewrote a downstream project's committed Claude settings; it changes only dydo's lines, keeps the BOM and the project's own hooks byte for byte, and adds no machine allow list (DR 056 §2)")]
    public async Task JoinClaude_ChangesOnlyDydosLinesOfTheCommittedSettings(string integration)
    {
        CopyFixture();
        var original = Text(ClaudeSettings);
        var allowBefore = Parse(original)["permissions"]!["allow"]!.ToJsonString();

        await InitAsync(integration, "--join");

        var result = Text(ClaudeSettings);
        Assert.True(PreservedText.HasBom(PathOf(ClaudeSettings)), "the BOM was dropped");
        AssertForeignHookLinesIdentical(original, result);
        Assert.Contains("\"disableClaudeAiConnectors\": true", result);
        var settings = Parse(result);
        Assert.Equal(1, HookTestAssertions.Count(settings["hooks"]!["PreToolUse"]!.AsArray(), "dydo guard --host claude"));
        Assert.Equal(0, HookTestAssertions.Count(settings["hooks"]!["PreToolUse"]!.AsArray(), "dydo guard"));
        Assert.DoesNotContain("--stop", result);
        Assert.Equal(allowBefore, settings["permissions"]!["allow"]!.ToJsonString());
        var local = Parse(Text(ClaudeLocal));
        Assert.Null(local["hooks"]);
        Assert.Contains(local["permissions"]!["allow"]!.AsArray(), e => (string?)e == "Bash(dydo:*)");
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Trap("join rewrote a downstream project's Codex files; it adds memories = false to the BOM config and changes only dydo's hook lines")]
    [InlineData("codex")]
    [InlineData("all")]
    [Trait("Job", "trap: DYD-392: join rewrote a downstream project's Codex files; it adds memories = false to the BOM config and changes only dydo's hook lines")]
    public async Task JoinCodex_ChangesOnlyDydosLinesOfTheCodexFiles(string integration)
    {
        CopyFixture();
        var hooks = Text(CodexHooks);
        var config = Text(CodexConfig);

        await InitAsync(integration, "--join");

        Assert.Equal(config + "\n[features]\nmemories = false\n", Text(CodexConfig));
        var result = Text(CodexHooks);
        AssertForeignHookLinesIdentical(hooks, result);
        Assert.DoesNotContain(OldCodexMatcher, result);
        Assert.Equal(1, HookTestAssertions.Count(Parse(result)["hooks"]!["PreToolUse"]!.AsArray(), "dydo guard"));
        Assert.DoesNotContain("--stop", result);
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Trap("a second join and adopt rewrote files with nothing to change; every file stays byte-identical")]
    [Trait("Job", "trap: DYD-392: a second join and adopt rewrote files with nothing to change; every file stays byte-identical")]
    public async Task RepeatedJoinAndAdopt_LeaveEveryFileByteIdentical()
    {
        CopyFixture();
        await InitAsync("all", "--join");
        (await DydoAsync("adopt", "3.5.0")).AssertSuccess();
        string[] files = [ClaudeSettings, ClaudeLocal, CodexHooks, CodexConfig, "dydo.json"];
        foreach (var file in files) File.SetLastWriteTimeUtc(PathOf(file), Stamp);
        var before = Snapshot();

        await InitAsync("all", "--join");
        var adopt = await DydoAsync("adopt", "3.5.0");

        adopt.AssertSuccess();
        AssertUnchanged(before, adopt);
        var written = files.Where(f => File.GetLastWriteTimeUtc(PathOf(f)) != Stamp).ToList();
        Assert.True(written.Count == 0, $"Written with nothing to change: {string.Join(", ", written)}");
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md dydo adopt and configuration.md dydoVersion: the first adoption inserts dydoVersion and keeps every other line, in order")]
    [Trait("Job", "contract: dydo-commands-core.md dydo adopt and configuration.md dydoVersion: the first adoption inserts dydoVersion and keeps every other line, in order")]
    public async Task FirstAdoption_InsertsTheVersion_KeepingEveryLine()
    {
        CopyFixture();
        var original = Text("dydo.json");

        (await DydoAsync("adopt", "3.5.0")).AssertSuccess();

        var result = Text("dydo.json");
        PreservedText.AssertLinesKeptInOrder(original, result);
        var adopted = Parse(result);
        Assert.Equal("3.5.0", (string?)adopted["dydoVersion"]);
        var before = Parse(original);
        var nudgesBefore = before["nudges"]!.AsArray().Select(n => n!.ToJsonString()).ToList();
        Assert.Equal(nudgesBefore, adopted["nudges"]!.AsArray().Take(nudgesBefore.Count).Select(n => n!.ToJsonString()));
        foreach (var key in new[] { "dydoVersion", "nudges" }) { adopted.Remove(key); before.Remove(key); }
        Assert.True(JsonNode.DeepEquals(before, adopted), "adopt changed more than dydoVersion and the nudges after the project's own");
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Contract("configuration.md dydo.json and dydo-commands-core.md dydo adopt: a marked config that already records the release is not written")]
    [MemberData(nameof(BomEncodings))]
    [Trait("Job", "contract: configuration.md dydo.json and dydo-commands-core.md dydo adopt: a marked config that already records the release is not written")]
    public async Task AdoptingTheRecordedRelease_LeavesAMarkedConfigByteIdentical(string encoding)
    {
        var bytes = Encode(encoding, "{\"version\":1,\"dydoVersion\":\"3.5.0\",\"projectTag\":\"keep\"}\r\n");
        WriteBytes("dydo.json", bytes);
        File.SetLastWriteTimeUtc(PathOf("dydo.json"), Stamp);

        (await DydoAsync("adopt", "3.5.0")).AssertSuccess();

        Assert.Equal(bytes, Bytes("dydo.json"));
        Assert.True(File.GetLastWriteTimeUtc(PathOf("dydo.json")) == Stamp, "dydo.json was written with nothing to change");
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Trap("adopt rewrote a marked config out of its encoding; an upgrade keeps the encoding, the mark, the order and the unknown keys")]
    [MemberData(nameof(BomEncodings))]
    [Trait("Job", "trap: DYD-392: adopt rewrote a marked config out of its encoding; an upgrade keeps the encoding, the mark, the order and the unknown keys")]
    public async Task AdoptingAnUpgrade_KeepsTheEncodingAndUnknownKeys(string encoding)
    {
        WriteBytes("dydo.json", Encode(encoding, "{\"version\":1,\"dydoVersion\":\"3.4.0\",\"projectTag\":\"keep\"}\r\n"));

        (await DydoAsync("adopt", "3.5.0")).AssertSuccess();

        var result = Decode(encoding, Bytes("dydo.json"));
        Assert.StartsWith("{\"version\":1,\"dydoVersion\":\"3.5.0\",\"projectTag\":\"keep\"", result);
        Assert.EndsWith("}\r\n", result);
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Trap("join rewrote UTF-16 hook files; they keep their encoding, mark and foreign content")]
    [Trait("Job", "trap: DYD-392: join rewrote UTF-16 hook files; they keep their encoding, mark and foreign content")]
    public async Task JoinAll_KeepsUtf16HookFiles()
    {
        CopyFixture();
        var settings = Text(ClaudeSettings).TrimStart('\uFEFF');
        var hooks = Text(CodexHooks);
        WriteBytes(ClaudeSettings, Encode("utf-16le", settings));
        WriteBytes(CodexHooks, Encode("utf-16le", hooks));
        WriteBytes(ClaudeLocal, Encode("utf-16le", "{\r\n  \"foreign\": \"keep\"\r\n}\r\n"));

        await InitAsync("all", "--join");

        AssertForeignHookLinesIdentical(settings, Decode("utf-16le", Bytes(ClaudeSettings)));
        AssertForeignHookLinesIdentical(hooks, Decode("utf-16le", Bytes(CodexHooks)));
        var local = Decode("utf-16le", Bytes(ClaudeLocal));
        Assert.StartsWith("{\r\n  \"foreign\": \"keep\",", local);
        Assert.Contains("Bash(dydo:*)", local);
    }

    private static Encoding Named(string encoding) => encoding switch
    {
        "utf-8" => new UTF8Encoding(false),
        "utf-16le" => new UnicodeEncoding(bigEndian: false, byteOrderMark: false),
        "utf-16be" => new UnicodeEncoding(bigEndian: true, byteOrderMark: false),
        "utf-32le" => new UTF32Encoding(bigEndian: false, byteOrderMark: false),
        _ => new UTF32Encoding(bigEndian: true, byteOrderMark: false),
    };

    private static byte[] Encode(string encoding, string text) => Named(encoding).GetBytes("\uFEFF" + text);

    private static string Decode(string encoding, byte[] bytes)
    {
        var mark = Named(encoding).GetBytes("\uFEFF");
        Assert.True(bytes.AsSpan().StartsWith(mark), $"the {encoding} mark is gone");
        return Named(encoding).GetString(bytes, mark.Length, bytes.Length - mark.Length);
    }
}

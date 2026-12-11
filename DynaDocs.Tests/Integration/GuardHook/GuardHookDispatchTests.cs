namespace DynaDocs.Tests.Integration.GuardHook;

using System.Text.Json.Nodes;

/// <summary>
/// The guard dispatches a project's hooks (DR 075 §5 to §7, DYD-2396): which hooks a call meets, the
/// JSON they read, and how each host is shown what they answer.
/// </summary>
[Collection("Integration")]
public sealed class GuardHookDispatchTests : GuardHookDispatchCaseBase
{
    private const string AsDeny = "deny";
    private const string AsContext = "context";

    public static TheoryData<string, string, string, string, string> EverySeverityOnBothEventsFromBothHosts()
    {
        var data = new TheoryData<string, string, string, string, string>();
        foreach (var host in new[] { Claude, Codex })
        {
            data.Add("block", Pre, host, AsDeny, "BLOCKED: mind the gap");
            data.Add("warn", Pre, host, AsDeny, "WARNING: mind the gap\n" + WarnRetryHint);
            data.Add("notice", Pre, host, AsContext, "NOTICE: mind the gap");
            data.Add("block", Post, host, AsContext, "BLOCKED: mind the gap");
            data.Add("warn", Post, host, AsContext, "WARNING: mind the gap");
            data.Add("notice", Post, host, AsContext, "NOTICE: mind the gap");
        }
        return data;
    }

    [SkippableTheory]
    [Trait("Job", "contract: DR 075 §5 and DYD-2396 item 6, each severity reaches the agent on both events from both hosts: a PreToolUse block or warn is the deny decision, and every other answer is additionalContext, since a PostToolUse call has already run")]
    [MemberData(nameof(EverySeverityOnBothEventsFromBothHosts))]
    public async Task EachSeverity_ReachesTheAgent_OnBothEventsFromBothHosts(
        string severity, string hookEvent, string host, string answer, string shown)
    {
        await InitProjectAsync("none");
        DeclareHook("speaks", Answering(severity, "mind the gap"), events: hookEvent);

        var result = await CallAsync(host, hookEvent);

        Assert.Equal(shown, answer == AsDeny ? result.AssertPreToolUseDenied() : Context(result, hookEvent));
    }

    [SkippableTheory]
    [Trait("Job", "contract: DR 075 §6 a hook that names one host is skipped on the other, and one that names none runs on both")]
    [InlineData(Claude, Claude, true)]
    [InlineData(Claude, Codex, false)]
    [InlineData(Codex, Codex, true)]
    [InlineData(Codex, Claude, false)]
    [InlineData(null, Claude, true)]
    [InlineData(null, Codex, true)]
    public async Task AHookNamingAHost_RunsOnThatHostOnly(string? named, string caller, bool runs)
    {
        await InitProjectAsync("none");
        DeclareHook("hosted", Answering("notice", "on my host"), host: named);

        var context = Context(await CallAsync(caller), Pre);

        Assert.Equal(runs ? "NOTICE: on my host" : null, context);
    }

    [SkippableFact]
    [Trait("Job", "contract: DR 075 §5 when several hooks answer one call, the strongest severity wins and every message is shown, strongest first")]
    public async Task TheStrongestSeverityWins_AndEveryMessageIsShown()
    {
        await InitProjectAsync("none");
        DeclareHook("a-notice", Answering("notice", "a note"));
        DeclareHook("b-warn", Answering("warn", "think twice"));
        DeclareHook("c-block", Answering("block", "stop here"));

        var reason = (await CallAsync(Claude)).AssertPreToolUseDenied();

        Assert.Equal("BLOCKED: stop here\nWARNING: think twice\nNOTICE: a note", reason);
    }

    [SkippableFact]
    [Trait("Job", "contract: DR 075 §6 and DYD-2396 item 3, hooks/common/ and every hooks/<stack>/ folder that exists are adopted, common first; a script no declaration names never runs")]
    public async Task EveryStackFolder_IsAdopted_CommonFirst()
    {
        await InitProjectAsync("none");
        DeclareHook("note", Answering("notice", "from python"), folder: "python");
        DeclareHook("note", Answering("notice", "from common"), folder: "common");
        DeclareHook("note", Answering("notice", "from dotnet"), folder: "dotnet");
        WriteFile("hooks/common/helper.sh", "#!/bin/sh\n" + Leaving("helper-ran") + "\n");

        var context = Context(await CallAsync(Codex), Pre);

        Assert.Equal("NOTICE: from common\nNOTICE: from dotnet\nNOTICE: from python", context);
        Assert.False(File.Exists(LeftBy("helper-ran")), "a script no declaration names ran");
    }

    [SkippableTheory]
    [Trait("Job", "contract: DYD-2396 item 3, a matcher names the tools a hook handles: the whole tool name, in any case, as the hosts' own matchers read it")]
    [InlineData("Bash", true)]
    [InlineData("write|BASH", true)]
    [InlineData("Write", false)]
    [InlineData("Bas", false)]
    public async Task AMatcher_NamesTheToolsAHookHandles(string matcher, bool runs)
    {
        await InitProjectAsync("none");
        DeclareHook("picky", Answering("notice", "matched"), matcher: matcher);

        var context = Context(await CallAsync(Claude), Pre);

        Assert.Equal(runs ? "NOTICE: matched" : null, context);
    }

    [SkippableFact]
    [Trait("Job", "contract: DYD-2396 item 4, a hook reads one documented, versioned JSON on stdin, the same shape from both hosts")]
    public async Task AHook_ReadsTheNormalizedJson_FromBothHosts()
    {
        await InitProjectAsync("none");
        DeclareHook("reader", "cat > \"$(dirname \"$0\")/input.json\"");

        await SendAsync(Hook("Bash", new { command = "ls -la" }), Claude);
        var claude = JsonNode.Parse(File.ReadAllText(LeftBy("input.json")));
        await SendAsync(ApplyPatch(TestDir, null, "*** Add File: notes/a.md", "+hello"), Codex);
        var codex = JsonNode.Parse(File.ReadAllText(LeftBy("input.json")));

        AssertJson(Normalized("claude", "bash", "execute", [], "ls -la", new JsonObject { ["command"] = "ls -la" }), claude);
        AssertJson(Normalized("codex", "apply_patch", "edit", [Path.Combine(TestDir, "notes", "a.md")], null,
            new JsonObject { ["command"] = "*** Begin Patch\n*** Add File: notes/a.md\n+hello\n*** End Patch\n" }), codex);
    }

    public static TheoryData<string, string, string, string?> EverySupportedTool() => new()
    {
        { Claude, "Write", "{\"file_path\": \"notes/a.md\", \"content\": \"x\"}", "write" },
        { Claude, "Edit", "{\"file_path\": \"notes/a.md\", \"old_string\": \"a\", \"new_string\": \"b\"}", "edit" },
        { Claude, "MultiEdit", "{\"file_path\": \"notes/a.md\", \"edits\": [{\"old_string\": \"a\", \"new_string\": \"b\"}]}", "edit" },
        { Claude, "NotebookEdit", "{\"notebook_path\": \"notes/a.ipynb\", \"new_source\": \"x\"}", "edit" },
        { Codex, "apply_patch", "{\"command\": \"*** Begin Patch\\n*** Add File: notes/a.md\\n+x\\n*** End Patch\\n\"}", "edit" },
        { Claude, "Read", "{\"file_path\": \"notes/a.md\"}", "read" },
        { Claude, "Grep", "{\"pattern\": \"x\"}", "read" },
        { Claude, "Glob", "{\"pattern\": \"*.md\"}", "read" },
        { Claude, "Bash", "{\"command\": \"ls\"}", "execute" },
        { Codex, "shell_command", "{\"command\": \"ls\"}", "execute" },
        { Claude, "WebFetch", "{\"url\": \"https://example.com\"}", null },
    };

    [SkippableTheory]
    [Trait("Job", "contract: DYD-2396 item 4, each tool names its action in the payload; trap: DYD-2410 blocker 5, MultiEdit's edit read as no action")]
    [MemberData(nameof(EverySupportedTool))]
    public async Task EachTool_NamesItsAction(string host, string tool, string input, string? action)
    {
        await InitProjectAsync("none");
        DeclareHook("reader", "cat > \"$(dirname \"$0\")/input.json\"", events: Post);

        await SendAsync(Hook(tool, JsonNode.Parse(input)!, codex: host == Codex, hookEvent: Post), host, Post);

        Assert.Equal(action, (string?)JsonNode.Parse(File.ReadAllText(LeftBy("input.json")))!["action"]);
    }

    [SkippableFact]
    [Trait("Job", "trap: DYD-2410 blocker 3, a process hook runs where the call runs, the cwd its payload names, when a Codex call's workdir is not the guard's own directory")]
    public async Task AProcessHook_RunsWhereTheCallRuns()
    {
        await InitProjectAsync("none");
        var workdir = Directory.CreateDirectory(Path.Combine(TestDir, "src", "app")).FullName;
        DeclareHook("where", "pwd -P > \"$(dirname \"$0\")/pwd.txt\"\ncat > \"$(dirname \"$0\")/input.json\"");

        await SendAsync(Hook("shell_command", new { command = "ls", workdir }, codex: true), Codex);

        Assert.Equal(workdir, File.ReadAllText(LeftBy("pwd.txt")).Trim());
        Assert.Equal(workdir, (string?)JsonNode.Parse(File.ReadAllText(LeftBy("input.json")))!["cwd"]);
    }

    [SkippableFact]
    [Trait("Job", "trap: DYD-2410 blocker 1, a stack folder that cannot be listed is a broken hook of its own, and every other hook still runs")]
    public async Task AFolderThatCannotBeListed_IsBrokenOnItsOwn_AndTheOtherHooksRun()
    {
        await InitProjectAsync("none");
        DeclareHook("note", Answering("notice", "from common"));
        DeclareHook("note", Answering("notice", "from dotnet"), folder: "dotnet");
        var dotnet = Path.Combine(TestDir, "hooks", "dotnet");

        await WithFolderUnlistable(dotnet, async () =>
        {
            var context = Context(await CallAsync(Claude), Pre);

            Assert.StartsWith($"NOTICE: from common\nNOTICE: hook dotnet/* is broken, so the guard skipped it: {dotnet} cannot be listed: ", context);
        });
    }

    [SkippableFact]
    [Trait("Job", "contract: DYD-2414, an empty argument in run reaches the program as written")]
    public async Task AnEmptyArgument_ReachesTheProgramAsWritten()
    {
        await InitProjectAsync("none");
        DeclareHook("arguments", "printf '{\"severity\":\"notice\",\"message\":\"%s, [%s]\"}' \"$#\" \"$1\"");
        WriteFile("hooks/common/arguments.hook.json", "{\"run\": [\"sh\", \"arguments.sh\", \"\"], \"events\": [\"PreToolUse\"]}");

        Assert.Equal("NOTICE: 1, []", Context(await CallAsync(Claude), Pre));
    }

    public static TheoryData<string, string, bool> CallsTheSafetyLayersJudge() => new()
    {
        { "an off-limits read", Hook("Read", new { file_path = ".env" }), false },
        { "a dangerous command", Hook("Bash", new { command = "rm -rf /" }), false },
        { "a harmless command", Hook("Bash", new { command = "echo hi" }), true },
    };

    [SkippableTheory]
    [Trait("Job", "trap: DYD-2396 item 1, a safety-layer refusal is final and no hook runs after it; twin: a call the layers allow meets the hooks")]
    [MemberData(nameof(CallsTheSafetyLayersJudge))]
    public async Task ASafetyLayerRefusal_IsFinal_AndNoHookRuns(string call, string payload, bool meetsHooks)
    {
        await InitProjectAsync("none");
        DeclareHook("witness", Leaving("ran") + "\n" + Answering("block", "a hook refused"));

        var reason = (await SendAsync(payload, Claude)).AssertPreToolUseDenied();

        Assert.True(meetsHooks == File.Exists(LeftBy("ran")), $"{call}: the hook ran {!meetsHooks}, expected {meetsHooks}");
        Assert.True(meetsHooks == reason.Contains("a hook refused"), $"{call}: refused with {reason}");
    }

    private JsonObject Normalized(string host, string tool, string action, string[] paths, string? command, JsonObject toolInput) => new()
    {
        ["toolInput"] = toolInput,
        ["version"] = 1,
        ["event"] = Pre,
        ["host"] = host,
        ["session"] = TestSessionId,
        ["tool"] = tool,
        ["action"] = action,
        ["paths"] = new JsonArray([.. paths.Select(path => (JsonNode)path)]),
        ["command"] = command,
        ["cwd"] = TestDir,
        ["projectRoot"] = TestDir,
    };

    private static void AssertJson(JsonNode expected, JsonNode? actual) =>
        Assert.True(JsonNode.DeepEquals(expected, actual), $"expected {expected.ToJsonString()}\n but read {actual?.ToJsonString()}");
}

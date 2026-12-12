namespace DynaDocs.Tests.Integration.GuardHook;

using System.Diagnostics;

/// <summary>
/// A broken hook fails open, loudly (DR 075 §7, DYD-2396 item 8): the call goes on, and the agent is
/// told on every call until the hook is fixed. A hook past its budget is killed first.
/// </summary>
[Collection("Integration")]
public sealed class GuardHookBrokenTests : GuardHookDispatchCaseBase
{
    private const string Skipped = "NOTICE: hook common/flaky is broken, so the guard skipped it: ";

    [SkippableTheory]
    [Trait("Job", "contract: DR 075 §7 and DYD-2396 item 8, a hook that crashes, exits badly, writes malformed output or answers an unknown severity fails open with a notice on every call")]
    [InlineData("echo boom >&2; exit 3", "it exited 3: boom")]
    [InlineData("echo not json", "its output is not {\"severity\", \"message\"} JSON: not json")]
    [InlineData("printf '%s' '{\"message\":\"no severity\"}'", "its output is not {\"severity\", \"message\"} JSON: {\"message\":\"no severity\"}")]
    [InlineData("printf '%s' '{\"severity\":\"shout\",\"message\":\"x\"}'", "it answered the unknown severity 'shout'; a severity is notice, warn or block")]
    [InlineData("kill -9 $$", "it exited 137")]
    public async Task ABrokenHook_FailsOpen_WithANoticeOnEveryCall(string script, string reason)
    {
        await InitProjectAsync("none");
        DeclareHook("flaky", script, events: Pre + "," + Post);

        foreach (var hookEvent in new[] { Pre, Pre, Post, Post })
            Assert.Equal(Skipped + reason, Context(await CallAsync(Codex, hookEvent), hookEvent));
    }

    [SkippableFact]
    [Trait("Job", "contract: DYD-2396 item 8, a program that cannot start is a broken hook, which fails open")]
    public async Task AHookWhoseProgramCannotStart_FailsOpen()
    {
        await InitProjectAsync("none");
        Skip.If(OperatingSystem.IsWindows(), "the message is the platform's own");
        WriteFile("hooks/common/flaky.hook.json", "{\"run\": [\"dydo-no-such-program\"], \"events\": [\"PreToolUse\"]}");

        var context = Context(await CallAsync(Claude), Pre);

        Assert.StartsWith(Skipped + "it could not start: ", context);
    }

    [SkippableFact]
    [Trait("Job", "contract: DR 075 §7 and DYD-2396 item 8, a hook past its budget is killed, with every process it started, before the call returns, and fails open with the notice")]
    public async Task AHookPastItsBudget_IsKilledWithItsChildren_AndFailsOpen()
    {
        await InitProjectAsync("none");
        DeclareHook("flaky", "sleep 60 &\necho $! > \"$(dirname \"$0\")/child.pid\"\nwait", timeout: 0.5);

        var started = Stopwatch.GetTimestamp();
        var context = Context(await CallAsync(Claude), Pre);
        var took = Stopwatch.GetElapsedTime(started);

        Assert.Equal(Skipped + "it ran past its 0.5 s budget, so it was stopped", context);
        Assert.True(took < TimeSpan.FromSeconds(20), $"the call took {took}");
        var child = int.Parse(File.ReadAllText(LeftBy("child.pid")).Trim());
        Assert.True(Terminates(child), $"the hook's child {child} outlived the call");
    }

    [Theory]
    [Trait("Job", "contract: DYD-2396 item 3 and DYD-2519 item 1, a declaration the guard cannot read, a process hook's or a C# plugin's, is a broken hook, with a notice on every call, whatever its event or host")]
    [InlineData("{\"run\": [\"sh\", \"x.sh\"], \"event\": [\"PreToolUse\"]}", "'event' is no declaration key")]
    [InlineData("{\"run\": [\"sh\", \"x.sh\"], \"events\": [\"Stop\"]}", "'Stop' is no event")]
    [InlineData("{\"run\": [], \"events\": [\"PreToolUse\"]}", "'run' names no program")]
    [InlineData("{\"run\": [\"x\"], \"events\": [\"PreToolUse\"], \"host\": \"cursor\"}", "'cursor' is no host")]
    [InlineData("{\"run\": [\"x\"], \"events\": [\"PreToolUse\"], \"timeout\": 0}", "'timeout' must be a positive number of seconds")]
    [InlineData("{\"run\": [\"x\"], \"events\": [\"PreToolUse\"], \"timeout\": 1e10}", "'timeout' must be a positive number of seconds, at most 2147483")]
    [InlineData("{\"run\": [\"\", \"x\"], \"events\": [\"PreToolUse\"]}", "'run' names no program")]
    [InlineData("{\"run\": [\"\\uD800\"], \"events\": [\"PreToolUse\"]}", "is not a hook declaration")]
    [InlineData("{\"run\": [\"x\"], \"events\": [\"PreToolUse\"], \"matcher\": \"(\"}", "'matcher' is no regular expression")]
    [InlineData("{\"run\": [\"x\"], \"plugin\": \"Hooks.Check\", \"events\": [\"PreToolUse\"]}", "'run' and 'plugin' each say what runs the hook; a declaration names one")]
    [InlineData("{\"plugin\": \" \", \"events\": [\"PreToolUse\"]}", "'plugin' must name the hook's class in its folder's C# library")]
    [InlineData("run = sh", "is not a hook declaration")]
    public async Task AnUnreadableDeclaration_IsABrokenHook(string declaration, string reason)
    {
        await InitProjectAsync("none");
        WriteFile("hooks/common/flaky.hook.json", declaration);

        foreach (var (host, hookEvent) in new[] { (Claude, Pre), (Codex, Post) })
        {
            var context = Context(await CallAsync(host, hookEvent), hookEvent);
            Assert.True(context != null && context.StartsWith(Skipped, StringComparison.Ordinal) && context.Contains(reason),
                $"{host} {hookEvent}: {context}");
        }
    }

    [Theory]
    [Trait("Job", "trap: DYD-2547, a process hook's declaration that names an unknown key is told the process hook's keys, its whole answer byte for byte as before C# plugins; a plugin's is told its own")]
    [InlineData("{\"run\": [\"sh\", \"x.sh\"], \"event\": [\"PreToolUse\"]}", "run, events, host, matcher, timeout")]
    [InlineData("{\"plugin\": \"Hooks.Check\", \"event\": [\"PreToolUse\"]}", "plugin, events, host, matcher, timeout")]
    public async Task AnUnknownDeclarationKey_IsAnsweredWithTheKeysOfItsKind(string declaration, string keys)
    {
        await InitProjectAsync("none");
        WriteFile("hooks/common/flaky.hook.json", declaration);
        var notice = Skipped + $"{Path.Combine(TestDir, "hooks", "common", "flaky.hook.json")} is not a hook declaration: "
            + $"'event' is no declaration key; the keys are {keys}";

        var result = await CallAsync(Claude);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("{\"hookSpecificOutput\":{\"hookEventName\":\"PreToolUse\",\"additionalContext\":\"" + JsonText(notice) + "\"}}"
            + Environment.NewLine, result.Stdout);
        Assert.Equal(notice + Environment.NewLine, result.Stderr);
    }

    // A string as a JSON string's body, by RFC 8259 with the HTML-safe escapes the guard's writer uses: quotes, the
    // backslash and the apostrophe escaped, as the base wrote them.
    private static string JsonText(string text) =>
        text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal).Replace("'", "\\u0027", StringComparison.Ordinal);

    // The killed child is reaped by whoever adopted it, a moment after the kill.
    private static bool Terminates(int pid)
    {
        var until = Stopwatch.GetTimestamp() + Stopwatch.Frequency * 10;
        while (!ProcessLiveness.HasTerminated(pid))
        {
            if (Stopwatch.GetTimestamp() > until)
                return false;
            Thread.Sleep(50);
        }
        return true;
    }
}

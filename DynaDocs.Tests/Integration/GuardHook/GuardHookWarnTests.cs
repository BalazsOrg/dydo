namespace DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// A hook's warn (DR 075 §5, DYD-2396 item 7): the first attempt is refused with the message and the
/// identical retry passes, keyed by session, hook and normalized input, in a register on disk that a
/// plain <c>dydo guard</c> and the guard daemon share.
/// </summary>
[Collection("Integration")]
public sealed class GuardHookWarnTests : GuardHookDispatchCaseBase
{
    private const string Warning = "WARNING: think twice";

    private string StrictDeclaration => Path.Combine(TestDir, "hooks", "common", "strict.hook.json");

    [SkippableTheory]
    [Trait("Job", "contract: DR 075 §5 a warn refuses the first attempt and lets the identical retry through, and the attempt after that is a first attempt again; a PostToolUse call, which already ran, is told once and its retry is silent")]
    [InlineData(Pre)]
    [InlineData(Post)]
    public async Task AWarn_RefusesTheFirstAttempt_AndLetsTheIdenticalRetryThrough(string hookEvent)
    {
        await InitProjectAsync("none");
        DeclareHook("careful", Answering("warn", "think twice"), events: hookEvent);

        var first = await CallAsync(Claude, hookEvent);
        var retry = await CallAsync(Claude, hookEvent);
        var third = await CallAsync(Claude, hookEvent);

        if (hookEvent == Pre)
        {
            Assert.Equal(Warning + "\n" + WarnRetryHint, first.AssertPreToolUseDenied());
            retry.AssertPreToolUseAllowed();
            Assert.Equal(Warning + "\n" + WarnRetryHint, third.AssertPreToolUseDenied());
        }
        else
        {
            Assert.Equal(new[] { Warning, null, Warning }, new[] { Context(first, Post), Context(retry, Post), Context(third, Post) });
        }
    }

    [SkippableTheory]
    [Trait("Job", "contract: DR 075 §5 the warn register is keyed by session, hook and normalized input: a retry that differs in any of them is a first attempt")]
    [InlineData("session")]
    [InlineData("hook")]
    [InlineData("input")]
    public async Task ARetryFromAnotherSessionHookOrInput_IsRefusedAgain(string differs)
    {
        await InitProjectAsync("none");
        DeclareHook("careful", Answering("warn", "think twice"));
        (await CallAsync(Claude)).AssertPreToolUseDenied();
        if (differs == "hook")
        {
            File.Delete(Path.Combine(TestDir, "hooks", "common", "careful.hook.json"));
            DeclareHook("wary", Answering("warn", "think twice"));
        }

        var retry = differs switch
        {
            "session" => await CallAsync(Claude, session: "another-session"),
            "input" => await CallAsync(Claude, command: "echo bye"),
            _ => await CallAsync(Claude),
        };

        Assert.Equal(Warning + "\n" + WarnRetryHint, retry.AssertPreToolUseDenied());
    }

    public static TheoryData<string, string, string, string> ChangedCalls() => new()
    {
        { "an edit's text", Claude,
            Hook("Edit", new { file_path = "notes/a.md", old_string = "a", new_string = "b" }),
            Hook("Edit", new { file_path = "notes/a.md", old_string = "a", new_string = "c" }) },
        { "a patch's body", Codex,
            ApplyPatch(null, null, "*** Update File: notes/a.md", "@@", "-a", "+b"),
            ApplyPatch(null, null, "*** Update File: notes/a.md", "@@", "-a", "+c") },
        { "a search's pattern", Claude,
            Hook("Grep", new { pattern = "alpha", path = "notes" }),
            Hook("Grep", new { pattern = "beta", path = "notes" }) },
    };

    [SkippableTheory]
    [Trait("Job", "trap: DYD-2410 blocker 2, a warn's retry is the identical call, tool input included: a changed edit, patch or search is a first attempt")]
    [MemberData(nameof(ChangedCalls))]
    public async Task AChangedEditPatchOrSearch_IsAFirstAttempt(string changed, string host, string first, string then)
    {
        await InitProjectAsync("none");
        DeclareHook("careful", Answering("warn", "think twice"));
        (await SendAsync(first, host)).AssertPreToolUseDenied();

        var retry = await SendAsync(then, host);

        Assert.True(!retry.IsPreToolUseAllowed, $"{changed}: the changed call passed as the first one's retry");
        Assert.EndsWith(Warning + "\n" + WarnRetryHint, retry.AssertPreToolUseDenied());
    }

    [SkippableFact]
    [Trait("Job", "contract: DR 075 §5 the identical retry passes; one that only rewords the free-text description a host has the model write is still identical")]
    public async Task ARetryThatOnlyRewordsItsDescription_Passes()
    {
        await InitProjectAsync("none");
        DeclareHook("careful", Answering("warn", "think twice"));
        (await SendAsync(Hook("Bash", new { command = "ls notes", description = "List the notes" }), Claude)).AssertPreToolUseDenied();

        var retry = await SendAsync(Hook("Bash", new { command = "ls notes", description = "Look at the notes again" }), Claude);

        retry.AssertPreToolUseAllowed();
    }

    [SkippableFact]
    [Trait("Job", "contract: DR 075 §5 the strongest severity wins: a warn behind a block neither arms nor spends, so once the block is gone the warn refuses its first attempt and passes its retry")]
    public async Task AWarnBehindABlock_NeitherArmsNorSpends()
    {
        const string blocked = "BLOCKED: not this\n" + Warning;
        await InitProjectAsync("none");
        DeclareHook("careful", Answering("warn", "think twice"));
        DeclareHook("strict", Answering("block", "not this"));

        Assert.Equal(blocked, (await CallAsync(Claude)).AssertPreToolUseDenied());
        File.Delete(StrictDeclaration);
        Assert.Equal(Warning + "\n" + WarnRetryHint, (await CallAsync(Claude)).AssertPreToolUseDenied());
        DeclareHook("strict", Answering("block", "not this"));
        Assert.Equal(blocked, (await CallAsync(Claude)).AssertPreToolUseDenied());
        File.Delete(StrictDeclaration);

        (await CallAsync(Claude)).AssertPreToolUseAllowed();
    }

    [SkippableFact]
    [Trait("Job", "contract: DYD-2396 item 7, the register lives on disk, so a warn a plain dydo guard refused passes on its retry through the daemon")]
    public async Task AWarnRefusedByAPlainGuard_PassesOnItsRetryThroughTheDaemon()
    {
        await InitProjectAsync("none");
        DeclareHook("careful", Answering("warn", "think twice"));
        using var daemon = GuardDaemonProcess.StartServing(FixtureRoot.Path);
        var payload = Hook("Bash", new { command = "echo hi" });

        var first = await GuardInProcessAsync(payload, "--host", Claude);
        var retry = await daemon.GuardAsync(payload, "--host", Claude);

        Assert.Equal(Warning + "\n" + WarnRetryHint, first.AssertPreToolUseDenied());
        retry.AssertPreToolUseAllowed();
    }
}

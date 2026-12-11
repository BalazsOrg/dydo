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

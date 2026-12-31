namespace DynaDocs.Tests.Integration.GuardHook;

using Dytest.TestTags;

[Collection("Integration")]
public sealed class GuardHookWriteTargetTests : GuardHookCaseBase
{
    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md the protected tier binds on Codex's apply_patch; every Add, Update, Delete and Move target is judged, in the main and the worker lane, LF or CRLF")]
    [Trait("Job", "contract: guard-system-paths.md the protected tier binds on Codex's apply_patch; DYD-396 every Add, Update, Delete and Move target is judged, in the main and the worker lane, LF or CRLF")]
    [InlineData("*** Add File: dydo.json|+{}", null, "\n", ProtectedRefusal)]
    [InlineData("*** Update File: .env|@@|-A=1|+A=2", null, "\n", OffLimitsRefusal)]
    [InlineData("*** Delete File: dydo/index.md", "wkr-1", "\n", ProtectedRefusal)]
    [InlineData("*** Update File: notes.md|*** Move to: dydo/index.md|@@|-a|+b", null, "\n", ProtectedRefusal)]
    [InlineData("*** Update File: src/Foo.cs|@@|-a|+b|*** Add File: dydo/files-off-limits.md|+x", "wkr-1", "\n", ProtectedRefusal)]
    [InlineData("*** Add File: dydo.json|+{}", "wkr-1", "\r\n", ProtectedRefusal)]
    [InlineData("*** Update File: .env|@@|-A=1|+A=2", null, "\r\n", OffLimitsRefusal)]
    [InlineData("*** Delete File: dydo/index.md", null, "\r\n", ProtectedRefusal)]
    [InlineData("*** Update File: notes.md|*** Move to: dydo/index.md|@@|-a|+b", "wkr-1", "\r\n", ProtectedRefusal)]
    public async Task PatchTarget_IsJudgedByItsKind(string patch, string? agentId, string newline, string refusal)
    {
        await InitProjectAsync("none");

        var reason = (await GuardWithStdinAsync(ApplyPatchWith(newline, TestDir, agentId, patch.Split('|')))).AssertPreToolUseDenied();

        Assert.StartsWith(refusal, reason);
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md the tiers stop guarded paths only; a patch of ordinary files of every kind passes in both lanes")]
    [Trait("Job", "contract: guard-system-paths.md the tiers stop guarded paths only; a patch of ordinary files of every kind passes in both lanes")]
    [InlineData(null)]
    [InlineData("wkr-1")]
    public async Task PatchOfOrdinaryFiles_Passes(string? agentId)
    {
        await InitProjectAsync("none");
        WriteFile("src/Foo.cs", "old\n");

        var result = await GuardWithStdinAsync(ApplyPatch(TestDir, agentId,
            "*** Update File: src/Foo.cs", "*** Move to: src/Bar.cs", "@@", "-old", "+new",
            "*** Add File: src/New.cs", "+x", "*** Delete File: src/Gone.cs"));

        result.AssertPreToolUseAllowed();
    }

    [Fact]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("configuration.md each target is resolved against the hook's cwd")]
    [Trait("Job", "contract: configuration.md each target is resolved against the hook's cwd")]
    public async Task RelativePatchTarget_ResolvesAgainstTheHookCwd()
    {
        await InitProjectAsync("none");

        var reason = (await GuardWithStdinAsync(ApplyPatch(DydoDir, null, "*** Update File: index.md", "@@", "-a", "+b")))
            .AssertPreToolUseDenied();

        Assert.StartsWith(ProtectedRefusal, reason);
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a patch body line quoting a header was read as a target")]
    [Trait("Job", "trap: DYD-396 a patch body line quoting a header was read as a target")]
    [InlineData(" *** Delete File: dydo/index.md", "\n")]
    [InlineData("+*** Update File: dydo/index.md", "\r\n")]
    [InlineData("-*** Add File: dydo.json", "\n")]
    public async Task PatchBodyLineQuotingAHeader_IsNoTarget(string quoted, string newline)
    {
        await InitProjectAsync("none");
        WriteFile("notes.md", "old\n");
        var patch = string.Join(newline, "*** Begin Patch", "*** Update File: notes.md", "@@", quoted, "-old", "+new", "*** End Patch");

        (await GuardWithStdinAsync(Hook("apply_patch", new { command = patch }, cwd: TestDir, codex: true))).AssertPreToolUseAllowed();
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a relative patch target with no hook cwd escaped the protected tier")]
    [Trait("Job", "trap: DYD-396 a relative patch target with no hook cwd escaped the protected tier")]
    [InlineData(null)]
    [InlineData("wkr-1")]
    public async Task RelativePatchTargetWithoutCwd_ResolvesAgainstTheProcessDirectory(string? agentId)
    {
        await InitProjectAsync("none");
        Directory.CreateDirectory(Path.Combine(TestDir, "src"));
        Environment.CurrentDirectory = Path.Combine(TestDir, "src");

        var reason = (await GuardWithStdinAsync(ApplyPatch(null, agentId, "*** Delete File: ../dydo/index.md")))
            .AssertPreToolUseDenied();

        Assert.StartsWith(ProtectedRefusal, reason);
    }

    private const string ToolsPattern = "^tools/(?!one-off/)";
    private const string ToolsMessage = "New tools go under tools/one-off/.";

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("configuration.md a new-file nudge reads the targets a write tool or a Codex Add/Move is about to create, in both lanes, each resolved against the hook's cwd; the first matching target in call order fills the capture groups")]
    [Trait("Job", "contract: configuration.md a new-file nudge reads the targets a write tool or a Codex Add/Move is about to create, in both lanes, each resolved against the hook's cwd; the first matching target in call order fills the capture groups")]
    [InlineData("Write", "tools/new.py", null, "new.py")]
    [InlineData("Write", "tools/new.py", "wkr-1", "new.py")]
    [InlineData("apply_patch", "*** Add File: tools/x.py|+x", null, "x.py")]
    [InlineData("apply_patch", "*** Update File: scripts/a.py|*** Move to: tools/a.py|@@|-a|+b", "wkr-1", "a.py")]
    [InlineData("apply_patch", "*** Add File: tools/zeta.py|+x|*** Add File: tools/alpha.py|+x", null, "zeta.py")]
    [InlineData("apply_patch", "*** Update File: scripts/a.py|*** Move to: tools/zeta.py|@@|-a|+b|*** Add File: tools/alpha.py|+x", null, "zeta.py")]
    [InlineData("apply_patch", "*** Add File: tools/zeta.py|+x|*** Update File: scripts/a.py|*** Move to: tools/alpha.py|@@|-a|+b", null, "zeta.py")]
    [InlineData("Write in src/", "../tools/new.py", null, "new.py")]
    [InlineData("Write in src/", "tools/new.py", null, null)]
    [InlineData("Edit", "tools/existing.py", null, null)]
    [InlineData("Write", "tools/one-off/new.py", null, null)]
    [InlineData("apply_patch", "*** Update File: tools/missing.py|@@|-a|+b", null, null)]
    [InlineData("apply_patch", "*** Delete File: tools/missing.py", null, null)]
    [InlineData("Bash", "touch tools/x.py", null, null)]
    public async Task NewFileNudge_FiresOnlyOnAFileAWriteToolCreates(string tool, string target, string? agentId, string? named)
    {
        await InitProjectAsync("none");
        AddNudges((ToolsPattern + "(.+)", "New tool $1 goes under tools/one-off/.", "block", "new-file"));
        WriteFile("tools/existing.py", "print(0)");
        WriteFile("scripts/a.py", "a\n");
        if (tool == "Write in src/")
        {
            Directory.CreateDirectory(Path.Combine(TestDir, "src"));
            Environment.CurrentDirectory = Path.Combine(TestDir, "src");
        }

        var payload = tool switch
        {
            "apply_patch" => ApplyPatch(TestDir, agentId, target.Split('|')),
            "Bash" => Bash(target),
            "Write in src/" => Hook("Write", new { file_path = target, content = "x" }, agentId),
            _ => Hook(tool, new { file_path = Path.Combine(TestDir, target), content = "x" }, agentId, TestDir),
        };
        var result = await GuardWithStdinAsync(payload);

        if (named != null) Assert.Equal($"BLOCKED: New tool {named} goes under tools/one-off/.", result.AssertPreToolUseDenied());
        else result.AssertPreToolUseAllowed();
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("configuration.md a new-file nudge runs after the off-limits and protected checks, in both lanes")]
    [Trait("Job", "contract: configuration.md a new-file nudge runs after the off-limits and protected checks, in both lanes")]
    [InlineData(".env.production", null, OffLimitsRefusal)]
    [InlineData("dydo/index.md", null, ProtectedRefusal)]
    [InlineData("dydo/index.md", "wkr-1", ProtectedRefusal)]
    public async Task NewFileNudge_RunsAfterTheTiers(string path, string? agentId, string refusal)
    {
        await InitProjectAsync("none");
        AddNudges((".", "Any new file.", "block", "new-file"));
        File.Delete(Path.Combine(TestDir, path));

        var reason = (await GuardWithStdinAsync(Hook("Write", new { file_path = path, content = "x" }, agentId, TestDir)))
            .AssertPreToolUseDenied();

        Assert.True(reason.StartsWith(refusal) && !reason.Contains("Any new file."), reason);
    }

    [Fact]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("configuration.md a new-file warn blocks the first write and lets the retried write through")]
    [Trait("Job", "contract: configuration.md a new-file warn blocks the first write and lets the retried write through")]
    public async Task NewFileWarn_BlocksTheFirstWrite_AndPassesTheRetry()
    {
        await InitProjectAsync("none");
        AddNudges((ToolsPattern, ToolsMessage, "warn", "new-file"));
        var write = FileTool("Write", Path.Combine(TestDir, "tools", "new.py"));

        var first = (await GuardWithStdinAsync(write)).AssertPreToolUseDenied();
        var retry = await GuardWithStdinAsync(write);

        Assert.StartsWith($"BLOCKED: {ToolsMessage}", first);
        retry.AssertPreToolUseAllowed();
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("dydo/project/changelog/2026/2026-10-23/dydo-3-5-0-dispatch-decisions-overnight-mode.md:86 the shipped notice on a new .md outside dydo/ never blocks, and the root pointer files, skills/, .github/ and the host folders get none")]
    [Trait("Job", "contract: dydo/project/changelog/2026/2026-10-23/dydo-3-5-0-dispatch-decisions-overnight-mode.md:86 the shipped notice on a new .md outside dydo/ never blocks, and the root pointer files, skills/, .github/ and the host folders get none (LC-759)")]
    [InlineData("Write", "src/notes.md", true)]
    [InlineData("Write", "README.md", false)]
    [InlineData("Write", "skills/a/SKILL.md", false)]
    [InlineData("Write", ".github/x.md", false)]
    [InlineData("Write", "dydo/guides/new.md", false)]
    [InlineData("Edit", "docs/existing.md", false)]
    public async Task NewMarkdownOutsideDydo_PassesWithANotice(string tool, string path, bool noticed)
    {
        await InitProjectAsync("none");
        WriteFile("docs/existing.md", "# old");

        var result = await GuardWithStdinAsync(FileTool(tool, path));

        result.AssertPreToolUseAllowed();
        Assert.Equal(noticed, result.Stderr.Contains("NOTICE: Docs usually live under `dydo/`."));
    }
}

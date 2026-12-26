namespace DynaDocs.Tests.Integration.GuardHook;

using System.Text.Json.Nodes;
using DynaDocs.Commands;
using DynaDocs.Services;

/// <summary>
/// <c>dydo guard lift</c> at the hook (DR 075 §9, DYD-2255): a lift opens the protected tier, for one
/// path or all of it, on every write route and in every worktree of the repository, until it expires
/// on its own. It never opens off-limits or relaxes another layer. Who may lift, and the record's own
/// protection, are <see cref="GuardHookLiftRecordTests"/>.
/// </summary>
[Collection("Integration")]
public sealed class GuardHookLiftTests : GuardLiftCaseBase
{

    // {T} is the project. A row with an agent id runs in the worker lane; shell_command is Codex's.
    [Theory]
    [Trait("Job", "contract: DR 075 §9 and DYD-2255 item 3, while a lift holds every write route the protected tier blocks goes through for the lifted path: Edit, Write, NotebookEdit, apply_patch and shell writes, deletes, moves, copies and permission changes, in the agent and worker lanes")]
    [InlineData("Edit", "dydo.json", null)]
    [InlineData("Write", "{T}/dydo.json", null)]
    [InlineData("NotebookEdit", "dydo.json", null)]
    [InlineData("apply_patch", "dydo.json", null)]
    [InlineData("Bash", "echo x > dydo.json", null)]
    [InlineData("Bash", "tee dydo.json", null)]
    [InlineData("Bash", "rm dydo.json", null)]
    [InlineData("Bash", "mv other.json dydo.json", null)]
    [InlineData("Bash", "cp evil.json dydo.json", null)]
    [InlineData("Bash", "chmod 644 dydo.json", null)]
    [InlineData("shell_command", "echo x > dydo.json", null)]
    [InlineData("Write", "dydo.json", "wkr-1")]
    [InlineData("apply_patch", "dydo.json", "wkr-1")]
    [InlineData("Bash", "echo x > dydo.json", "wkr-1")]
    public async Task PathLift_OpensEveryWriteRouteToThatPath(string tool, string target, string? agentId)
    {
        await InitRepoAsync();
        var payload = Payload(tool, target.Replace("{T}", TestDir), agentId);
        Assert.StartsWith(ProtectedRefusal, (await GuardWithStdinAsync(payload)).AssertPreToolUseDenied());

        await LiftAsync("dydo.json");

        (await GuardWithStdinAsync(payload)).AssertPreToolUseAllowed();
    }

    [Theory]
    [Trait("Job", "contract: DYD-2255 item 1, a path lift opens that one path; the rest of the tier stays closed")]
    [InlineData("Edit", "dydo/index.md")]
    [InlineData("Bash", "echo x > dydo/files-off-limits.md")]
    public async Task PathLift_LeavesTheRestOfTheTierClosed(string tool, string target)
    {
        await InitRepoAsync();
        await LiftAsync("dydo.json");

        Assert.StartsWith(ProtectedRefusal, (await GuardWithStdinAsync(Payload(tool, target, null))).AssertPreToolUseDenied());
    }

    // A lift made 31 minutes ago for 30 has expired; one made 29 minutes ago still holds.
    [Theory]
    [Trait("Job", "contract: DR 075 §9 and DYD-2255 item 5, a lift expires on its own and nothing closes it: an expired lift restores the block")]
    [InlineData(31, "deny")]
    [InlineData(29, "allow")]
    public async Task Lift_ExpiresOnItsOwn(int minutesAgo, string decision)
    {
        await InitRepoAsync();
        await LiftAsync("dydo.json", DateTimeOffset.UtcNow.AddMinutes(-minutesAgo), minutes: 30);

        Assert.Equal(decision, Decision(await GuardWithStdinAsync(FileTool("Write", "dydo.json"))));
    }

    [Theory]
    [Trait("Job", "contract: DYD-2255 item 2, a lift without a path opens the whole protected tier")]
    [InlineData("Write", "dydo.json")]
    [InlineData("Edit", "dydo/index.md")]
    [InlineData("Bash", "echo x > dydo/files-off-limits.md")]
    public async Task WholeLift_OpensTheProtectedTier(string tool, string target)
    {
        await InitRepoAsync();
        await LiftAsync(null);

        (await GuardWithStdinAsync(Payload(tool, target, null))).AssertPreToolUseAllowed();
    }

    // {R} is the lift record.
    [Theory]
    [Trait("Job", "contract: DR 075 §9 and DYD-2255 item 2, a whole lift never opens off-limits: secrets, dydo/_system/** and the lift record stay closed")]
    [InlineData("Read", ".env")]
    [InlineData("Write", "config/secrets.json")]
    [InlineData("Write", "dydo/_system/types.json")]
    [InlineData("Write", "{R}")]
    [InlineData("Bash", "echo x >> {R}")]
    public async Task WholeLift_LeavesOffLimitsClosed(string tool, string target)
    {
        await InitRepoAsync();
        await LiftAsync(null);

        var reason = (await GuardWithStdinAsync(Payload(tool, target.Replace("{R}", Record), null))).AssertPreToolUseDenied();
        Assert.Contains("off-limits", reason);
    }

    // {H} is the user's home.
    [Theory]
    [Trait("Job", "contract: DYD-2255 item 2, a lift never relaxes another layer: dangerous commands, merge routes, the cd-chain refusal and host memory still bind")]
    [InlineData("Bash", "rm -rf /", "Dangerous command")]
    [InlineData("Bash", "gh pr merge 5", "dydo merge")]
    [InlineData("Bash", "cd /tmp && ls", "Don't chain cd")]
    [InlineData("Write", "{H}/.claude/projects/p/memory/MEMORY.md", "host memory")]
    public async Task WholeLift_RelaxesNoOtherLayer(string tool, string target, string refusal)
    {
        await InitRepoAsync();
        await LiftAsync(null);

        var reason = (await GuardWithStdinAsync(Payload(tool, target.Replace("{H}", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).Replace('\\', '/')), null))).AssertPreToolUseDenied();
        Assert.Contains(refusal, reason);
    }

    [Fact]
    [Trait("Job", "contract: DYD-2255 item 2, a lift never relaxes a nudge: a block nudge dydo.json configures still refuses its command")]
    public async Task WholeLift_RelaxesNoNudge()
    {
        await InitRepoAsync();
        AddNudges(("risky-command", "Mind the risk.", "block", null));
        await LiftAsync(null);

        Assert.Contains("Mind the risk.", (await GuardWithStdinAsync(Bash("risky-command"))).AssertPreToolUseDenied());
    }

    // A shell call's relative target is the file at its execution directory: Codex's workdir.
    [Fact]
    [Trait("Job", "trap: DYD-2265 blocker 2, a path lift opens its file when the shell names it from the file's own folder, and only that file")]
    public async Task PathLift_OpensItsFileNamedFromTheFilesFolder()
    {
        await InitRepoAsync();
        ProtectEverywhere("settings.json");
        Directory.CreateDirectory(Path.Combine(TestDir, "src"));
        await LiftAsync("src/settings.json");

        (await GuardWithStdinAsync(CodexShell("echo x > settings.json", Path.Combine(TestDir, "src")))).AssertPreToolUseAllowed();
        Assert.StartsWith(ProtectedRefusal,
            (await GuardWithStdinAsync(CodexShell("echo x > settings.json", TestDir))).AssertPreToolUseDenied());
    }

    [Fact]
    [Trait("Job", "trap: DYD-2265 blocker 2, a lift opens its own repository only: a shell call whose workdir is another repository meets that repository's lift, not this one's")]
    public async Task WholeLift_LeavesAnotherRepositoryClosed()
    {
        await InitRepoAsync();
        ProtectEverywhere("settings.json");
        var other = OtherRepository();
        await LiftAsync(null);

        (await GuardWithStdinAsync(CodexShell("echo x > settings.json", TestDir))).AssertPreToolUseAllowed();
        Assert.StartsWith(ProtectedRefusal,
            (await GuardWithStdinAsync(CodexShell("echo x > settings.json", other))).AssertPreToolUseDenied());
    }

    // dydo/index.md is protected by a directory-qualified rule, which the tier matches as written. The
    // lift reads the write where it runs, Codex's workdir in a sibling worktree, and names it from that
    // worktree's root.
    [Fact]
    [Trait("Job", "trap: DYD-2266 blocker 2, a directory-qualified protected rule holds for a relative write in a sibling worktree until the repository's lift opens it there")]
    public async Task SiblingWorktree_DirectoryRuleHoldsUntilTheLiftOpensIt()
    {
        await InitRepoAsync();
        var worktree = SiblingWorktree();
        var write = CodexShell("echo x > dydo/index.md", worktree);
        Assert.StartsWith(ProtectedRefusal, (await GuardWithStdinAsync(write)).AssertPreToolUseDenied());

        await LiftAsync("dydo/index.md");

        (await GuardWithStdinAsync(write)).AssertPreToolUseAllowed();
        Assert.StartsWith(ProtectedRefusal,
            (await GuardWithStdinAsync(CodexShell("echo x > dydo/files-off-limits.md", worktree))).AssertPreToolUseDenied());
    }

    [Fact]
    [Trait("Job", "trap: DYD-2266 blocker 2, a write in another repository meets that repository's directory-qualified rule and its own lift, not this repository's whole lift")]
    public async Task WholeLift_LeavesAnotherRepositorysDirectoryRuleClosed()
    {
        await InitRepoAsync();
        var other = OtherRepository();
        await LiftAsync(null);

        Assert.StartsWith(ProtectedRefusal,
            (await GuardWithStdinAsync(CodexShell("echo x > dydo/index.md", other))).AssertPreToolUseDenied());
    }

    // Two names that differ only by case are two files on a case-sensitive filesystem (Linux) and
    // one on a case-insensitive one (Windows, macOS): the lift opens exactly what the user named.
    [Fact]
    [Trait("Job", "trap: DYD-2265 blocker 3, a path lift opens the file the user named, by the filesystem's identity: a distinct file whose name differs only by case stays closed")]
    public async Task PathLift_ComparesByFilesystemIdentity()
    {
        await InitRepoAsync();
        var upper = Path.Combine(TestDir, "DYDO.JSON");
        var sameFile = File.Exists(upper);
        if (!sameFile)
            File.WriteAllText(upper, "{}");
        await LiftAsync("dydo.json");

        Assert.Equal(sameFile ? "allow" : "deny", Decision(await GuardWithStdinAsync(FileTool("Write", upper))));
        (await GuardWithStdinAsync(FileTool("Write", Path.Combine(TestDir, "dydo.json")))).AssertPreToolUseAllowed();
    }

    [Fact]
    [Trait("Job", "contract: DYD-2255 item 4 (scope ruling), a lift made in the main checkout opens the path in a linked worktree too, through the record in the git common dir")]
    public async Task LiftInTheMainCheckout_OpensTheWriteInALinkedWorktree()
    {
        await InitRepoAsync();
        var worktree = Path.Combine(HostScratch, "wt");
        Git(TestDir, "worktree", "add", "-b", "wt", worktree);
        Environment.CurrentDirectory = worktree;
        var write = FileTool("Write", Path.Combine(worktree, "dydo.json"));
        Assert.StartsWith(ProtectedRefusal, (await GuardWithStdinAsync(write)).AssertPreToolUseDenied());

        Environment.CurrentDirectory = TestDir;
        await LiftAsync("dydo.json");
        Environment.CurrentDirectory = worktree;

        (await GuardWithStdinAsync(write)).AssertPreToolUseAllowed();
        (await GuardWithStdinAsync(FileTool("Write", Path.Combine(worktree, "dydo", "index.md")))).AssertPreToolUseDenied();
        Assert.True(File.Exists(Record), "the lift is recorded in the git common dir");
    }

    // dydo's own worktrees sit under the main checkout's dydo/_system/.local/worktrees; the hook runs in
    // one, and the write names the worktree's own file. A null path is a whole lift.
    [Theory]
    [Trait("Job", "trap: DYD-2272 (round-4 blocker 1), a lift made in the main checkout opens a relative write in a worktree nested under its dydo/_system/.local/worktrees: the outer checkout's dydo/_system does not swallow the worktree's own files")]
    [InlineData("dydo.json")]
    [InlineData(null)]
    public async Task LiftInTheMainCheckout_OpensARelativeWriteInANestedWorktree(string? lifted)
    {
        await InitRepoAsync();
        var nested = Path.Combine(TestDir, "dydo", "_system", ".local", "worktrees", "wt");
        Git(TestDir, "worktree", "add", "-b", "wt", nested);
        Environment.CurrentDirectory = nested;
        var write = Bash("echo x > dydo.json");
        Assert.StartsWith(ProtectedRefusal, (await GuardWithStdinAsync(write)).AssertPreToolUseDenied());

        Environment.CurrentDirectory = TestDir;
        await LiftAsync(lifted);
        Environment.CurrentDirectory = nested;

        (await GuardWithStdinAsync(write)).AssertPreToolUseAllowed();
        Assert.Contains("off-limits", (await GuardWithStdinAsync(Bash("echo x > dydo/_system/types.json"))).AssertPreToolUseDenied());
    }

    // A worktree nested in the main checkout at worktrees/release. Only the main checkout's
    // files-off-limits.md may name the worktree's dydo.json, from the main checkout's root; the
    // worktree's own revision names nothing. The hook runs in the worktree under a whole lift.
    [Theory]
    [Trait("Job", "trap: DYD-2277 (round-5 blocker 3), a lift never opens what an enclosing checkout's files-off-limits.md marks off-limits, named from that checkout's root: under a whole lift a relative write to a nested worktree's dydo.json stays refused when the main checkout marks worktrees/release/dydo.json, and opens when nothing marks it")]
    [InlineData("worktrees/release/dydo.json", "deny")]
    [InlineData("worktrees/other/dydo.json", "allow")]
    public async Task WholeLift_HonoursAnEnclosingCheckoutsOffLimitsRule(string rule, string decision)
    {
        await InitRepoAsync();
        var nested = Path.Combine(TestDir, "worktrees", "release");
        Git(TestDir, "worktree", "add", "-b", "release", nested);
        WriteFile("dydo/files-off-limits.md", ReadFile("dydo/files-off-limits.md") + $"\n## Off-Limits\n```\n{rule}\n```\n");
        await LiftAsync(null);
        Environment.CurrentDirectory = nested;

        Assert.Equal(decision, Decision(await GuardWithStdinAsync(Bash("echo x > dydo.json"))));
        Assert.Equal(decision, Decision(await GuardWithStdinAsync(FileTool("Write", "dydo.json"))));
        Assert.Contains("off-limits", (await GuardWithStdinAsync(Bash("echo x > dydo/_system/types.json"))).AssertPreToolUseDenied());
    }

    // dydo's own worktree at the main checkout's dydo/_system/.local/worktrees/release. The main
    // checkout's built-in dydo/_system rule does not hold the worktree's files, but its explicit
    // files-off-limits.md rule, named from the main checkout's root, still does. The hook runs in the
    // worktree under a whole lift.
    [Theory]
    [Trait("Job", "trap: DYD-2278 (round-6 blocker), an enclosing checkout's explicit files-off-limits.md rule still judges a path under its dydo/_system: under a whole lift a relative write to a worktree nested at dydo/_system/.local/worktrees/release stays refused when the main checkout marks its dydo.json, and opens when the rule names another worktree")]
    [InlineData("dydo/_system/.local/worktrees/release/dydo.json", "deny")]
    [InlineData("dydo/_system/.local/worktrees/other/dydo.json", "allow")]
    public async Task WholeLift_HonoursAnEnclosingCheckoutsRuleUnderItsSystemFolder(string rule, string decision)
    {
        await InitRepoAsync();
        var nested = Path.Combine(TestDir, "dydo", "_system", ".local", "worktrees", "release");
        Git(TestDir, "worktree", "add", "-b", "release", nested);
        WriteFile("dydo/files-off-limits.md", ReadFile("dydo/files-off-limits.md") + $"\n## Off-Limits\n```\n{rule}\n```\n");
        await LiftAsync(null);
        Environment.CurrentDirectory = nested;

        Assert.Equal(decision, Decision(await GuardWithStdinAsync(Bash("echo x > dydo.json"))));
        Assert.Equal(decision, Decision(await GuardWithStdinAsync(FileTool("Write", "dydo.json"))));
        Assert.Contains("off-limits", (await GuardWithStdinAsync(Bash("echo x > dydo/_system/types.json"))).AssertPreToolUseDenied());
    }

    // Two projects whose names differ only by case are two folders on Linux and one on Windows and
    // macOS. The hook runs in App, which lifts; both copy the case's dydo.json. Each write is Codex's,
    // relative, run in one project.
    [Fact]
    [Trait("Job", "trap: DYD-2272 (round-4 blocker 4), outside git a whole lift opens its own project only, told apart as the filesystem tells folders apart: on a case-sensitive filesystem a project whose name differs only by case stays closed")]
    public async Task OutsideGit_WholeLiftLeavesAProjectNamedInAnotherCaseClosed()
    {
        Assert.True(GuardLift.FindGitCommonDir(HostScratch) == null, "a repository encloses the scratch folder; this case would lift in it");
        await InitProjectAsync();
        var upper = Path.Combine(HostScratch, "App");
        var lower = Path.Combine(HostScratch, "app");
        Directory.CreateDirectory(upper);
        File.WriteAllText(Path.Combine(upper, "dydo.json"), ReadFile("dydo.json"));
        var oneFolder = Directory.Exists(lower);
        if (!oneFolder)
        {
            Directory.CreateDirectory(lower);
            File.WriteAllText(Path.Combine(lower, "dydo.json"), ReadFile("dydo.json"));
        }

        Environment.CurrentDirectory = upper;
        var other = CodexShell("echo x > dydo.json", lower);
        Assert.StartsWith(ProtectedRefusal, (await GuardWithStdinAsync(other)).AssertPreToolUseDenied());

        await LiftAsync(null);

        (await GuardWithStdinAsync(CodexShell("echo x > dydo.json", upper))).AssertPreToolUseAllowed();
        Assert.Equal(oneFolder ? "allow" : "deny", Decision(await GuardWithStdinAsync(other)));
    }

    // ---- Fixture ----

    /// <summary>Puts <paramref name="name"/> in the protected tier as a bare name, which matches it in any folder.</summary>
    private void ProtectEverywhere(string name) =>
        WriteFile("dydo/files-off-limits.md", ReadFile("dydo/files-off-limits.md") + $"\n## Protected Patterns\n```\n{name}\n```\n");

    /// <summary>A second repository beside the project, outside it and outside any other repository.</summary>
    private string OtherRepository()
    {
        var other = Path.Combine(HostScratch, "other");
        Directory.CreateDirectory(other);
        Assert.True(GuardLift.FindGitCommonDir(other) == null, "a repository encloses the scratch folder; this case would write in it");
        Git(other, "init", "-b", "main");
        return other;
    }

    /// <summary>A linked worktree of the project beside it, outside it and outside any other repository.</summary>
    private string SiblingWorktree()
    {
        Assert.True(GuardLift.FindGitCommonDir(HostScratch) == null, "a repository encloses the scratch folder; this case would write in it");
        var worktree = Path.Combine(HostScratch, "wt");
        Git(TestDir, "worktree", "add", "-b", "wt", worktree);
        return worktree;
    }
}

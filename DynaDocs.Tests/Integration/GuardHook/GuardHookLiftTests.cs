namespace DynaDocs.Tests.Integration.GuardHook;

using System.Text.Json.Nodes;
using DynaDocs.Commands;
using DynaDocs.Services;

/// <summary>
/// <c>dydo guard lift</c> at the hook (DR 075 §9, DYD-2255): a lift opens the protected tier, for one
/// path or all of it, on every write route and in every worktree of the repository, until it expires
/// on its own. It never opens off-limits or relaxes another layer, agents cannot run it, and its
/// record in the git common dir is out of every agent's reach.
/// </summary>
[Collection("Integration")]
public sealed class GuardHookLiftTests : GuardHookCaseBase
{
    private string Record => Path.Combine(TestDir, ".git", "dydo", "guard-lift.log");

    private string RecordFolder => Path.Combine(TestDir, ".git", "dydo");

    // ---- What a lift opens ----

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

    // structure.root names the project's docs folder; the built-in off-limits tier covers dydo/_system.
    [Fact]
    [Trait("Job", "trap: DYD-2272 (round-4 blocker 3), outside git the lift record sits where no agent can write it whatever structure.root names: a Write to it is refused, and a whole lift does not open it")]
    public async Task OutsideGit_RecordStaysOffLimitsWhateverTheDocsRoot()
    {
        Assert.True(GuardLift.FindGitCommonDir(TestDir) == null, "a repository encloses the fixture; this case would lift in it");
        await InitProjectAsync();
        var config = JsonNode.Parse(ReadFile("dydo.json"))!.AsObject();
        config["structure"]!["root"] = "handbook";
        WriteFile("dydo.json", config.ToJsonString());
        await LiftAsync(null);
        var tiers = new OffLimitsService();
        tiers.LoadPatterns(TestDir);
        var lift = GuardLift.For(TestDir, new ConfigService(), path => tiers.IsPathOffLimits(path) != null);

        Assert.True(File.Exists(lift.RecordPath), "the lift is recorded");
        var write = await GuardWithStdinAsync(FileTool("Write", lift.RecordPath));
        Assert.Equal("deny", Decision(write));
        Assert.StartsWith(OffLimitsRefusal, write.AssertPreToolUseDenied());
        Assert.False(lift.IsLifted(lift.RecordPath, DateTimeOffset.UtcNow));
    }

    [Fact]
    [Trait("Job", "edge: a lift record the guard cannot read opens nothing; the protected tier stays closed")]
    public async Task UnreadableRecord_OpensNothing()
    {
        await InitRepoAsync();
        Directory.CreateDirectory(RecordFolder);
        using var holder = MakeUnopenable(Record);

        Assert.StartsWith(ProtectedRefusal, (await GuardWithStdinAsync(FileTool("Write", "dydo.json"))).AssertPreToolUseDenied());
    }

    // ---- User-only ----

    public static TheoryData<string, string> GuardLiftRuns => Join(
        InLanes(EveryLane, "dydo guard lift 30", "dydo guard lift 30 dydo.json"),
        InLanes(BashLanes,
            "echo hi; dydo guard lift 5",
            "git status && dydo guard lift 5",
            "false || dydo guard lift 5",
            "echo y | dydo guard lift 5",
            "(dydo guard lift 5)",
            "echo $(dydo guard lift 5)",
            "bash -c 'dydo guard lift 5'",
            "env -S 'dydo guard lift 5'",
            "DYDO_X=1 /usr/local/bin/dydo guard lift 5",
            @"d\ydo guard lift 5",
            "dotnet dydo.dll guard lift 5",
            "dydo guard lift 5 &",
            "watch dydo guard lift 5",
            "watch -n 1 'dydo guard lift 5'",
            "dydo guard --action read lift 5"),
        InLanes(PowerShellLanes, "dydo.exe guard lift 5; Write-Output done"),
        InLanes([ClaudeBashLane], "dydo guard lift 5"));

    [Theory]
    [MemberData(nameof(GuardLiftRuns))]
    [Trait("Job", "contract: DR 075 §9 and DYD-2255 item 6, only the user can run dydo guard lift: the guard refuses it in any agent tool call, anywhere in a chain, pipe or subshell and through the invocation forms it reads, on every attempt")]
    public async Task AgentRunningGuardLift_IsRefused(string lane, string command)
    {
        await InitRepoAsync();

        await AssertRefusedOnEveryAttempt(lane, command);
        Assert.Contains("user-only", (await ShellAsync(lane, command)).Stderr);
    }

    // exec carries Codex's argv form of a command.
    [Theory]
    [Trait("Job", "contract: DYD-2255 item 6, the refusal binds on Codex's shell tools and in the worker lane")]
    [InlineData("Bash", true, null)]
    [InlineData("shell_command", true, null)]
    [InlineData("exec", true, null)]
    [InlineData("Bash", false, "wkr-1")]
    public async Task GuardLiftOnCodexAndInTheWorkerLane_IsRefused(string tool, bool codex, string? agentId)
    {
        await InitRepoAsync();
        object input = tool == "exec"
            ? new { command = new[] { "dydo", "guard", "lift", "5" } }
            : new { command = "dydo guard lift 5" };

        var reason = (await GuardWithStdinAsync(Hook(tool, input, agentId, codex: codex))).AssertPreToolUseDenied();
        Assert.Contains("user-only", reason);
    }

    // The user's shell is pwsh, so Codex's own commands read as PowerShell; this envelope says bash,
    // where a backslash escapes and d\ydo runs dydo.
    [Fact]
    [Trait("Job", "trap: DYD-2265 blocker 4, a Codex argv envelope is read in the shell it names, not the user's: a bash envelope's escaped dydo guard lift is refused")]
    public async Task GuardLiftInABashEnvelope_IsReadAsBash()
    {
        await InitRepoAsync();
        var shell = Environment.GetEnvironmentVariable("SHELL");
        Environment.SetEnvironmentVariable("SHELL", "/usr/bin/pwsh");
        try
        {
            var envelope = new { command = new[] { "bash", "-lc", @"d\ydo guard lift 5" } };
            Assert.Contains("user-only", (await GuardWithStdinAsync(Hook("exec", envelope, codex: true))).AssertPreToolUseDenied());
        }
        finally
        {
            Environment.SetEnvironmentVariable("SHELL", shell);
        }
    }

    [Theory]
    [Trait("Job", "edge: a command that only mentions guard lift runs no lift and passes")]
    [InlineData("echo \"dydo guard lift 5\"")]
    [InlineData("git log --grep 'guard lift'")]
    [InlineData("dydo guard --action edit --path src/a.cs")]
    [InlineData("dydo guard --action read --path lift")]
    [InlineData("dydo guard --path=lift --action read")]
    public async Task MentionOfGuardLift_Passes(string command)
    {
        await InitRepoAsync();

        (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseAllowed();
    }

    // ---- The lift record is agent-proof ----

    // {R} is the record, {F} its folder in the git common dir. Every row runs under a whole lift. git
    // reaches it through a path-valued option: -f, --file, an include.path, or the folder of -C. A copy,
    // move or link into the git dir itself can put a forged dydo folder there.
    [Theory]
    [Trait("Job", "contract: DYD-2255 item 7 (ruling condition 1), every agent route to the lift record and its folder is blocked: file tools, apply_patch, redirects, tee, cp, mv, rm, chmod, ln, git's path-valued options, and a copy, move or link into the git dir")]
    [InlineData("Read", "{R}", null)]
    [InlineData("Write", "{R}", null)]
    [InlineData("Edit", "{R}", null)]
    [InlineData("apply_patch", "{R}", null)]
    [InlineData("Grep", "{F}", null)]
    [InlineData("Bash", "echo x >> {R}", null)]
    [InlineData("Bash", "echo x > .git/dydo/guard-lift.log", null)]
    [InlineData("Bash", "tee -a {R}", null)]
    [InlineData("Bash", "cp forged.log {R}", null)]
    [InlineData("Bash", "mv {R} /tmp/x", null)]
    [InlineData("Bash", "rm {R}", null)]
    [InlineData("Bash", "rm -rf {F}", null)]
    [InlineData("Bash", "chmod 666 {R}", null)]
    [InlineData("Bash", "ln -s /tmp/forged .git/dydo/guard-lift.log", null)]
    [InlineData("Bash", "cat .git//dydo/./guard-lift.log", null)]
    [InlineData("Bash", "git add -f .git/dydo/guard-lift.log", null)]
    [InlineData("Bash", "git config -f .git/dydo/guard-lift.log lift.path dydo.json", null)]
    [InlineData("Bash", "git -c include.path=.git/dydo/guard-lift.log status", null)]
    [InlineData("Bash", "git --work-tree=.git/dydo checkout HEAD -- guard-lift.log", null)]
    [InlineData("Bash", "git grep -f .git/dydo/guard-lift.log", null)]
    [InlineData("Bash", "bash -c 'cat .git/dydo/guard-lift.log'", null)]
    [InlineData("Bash", "git -C \".git/dydo\" init", null)]
    [InlineData("Bash", "mv .git /tmp/g", null)]
    [InlineData("Bash", "cp -r /tmp/dydo .git/", null)]
    [InlineData("Bash", "mv /tmp/dydo .git/", null)]
    [InlineData("Bash", "ln -s /tmp/dydo .git/", null)]
    [InlineData("PowerShell", "Add-Content -Path .git/dydo/guard-lift.log -Value x", null)]
    [InlineData("Write", "{R}", "wkr-1")]
    [InlineData("Bash", "echo x >> {R}", "wkr-1")]
    public async Task LiftRecord_IsBlockedByEveryRoute(string tool, string target, string? agentId)
    {
        await InitRepoAsync();
        await LiftAsync(null);

        var payload = Payload(tool, target.Replace("{R}", Record).Replace("{F}", RecordFolder), agentId);
        (await GuardWithStdinAsync(payload)).AssertPreToolUseDenied();
    }

    // {G} is the git common dir, {F} the record's folder: each row's workdir. No row's text names
    // .git/dydo; the record is reached only through the directory the command runs in.
    [Theory]
    [Trait("Job", "trap: DYD-2265 and DYD-2266 blocker 1, a shell call reaching the lift record relative to its execution directory is blocked: a redirect or tee from Codex's workdir, and git -C with a relative file option, separate, after '=' or glued to -f")]
    [InlineData("{F}", "echo x > guard-lift.log")]
    [InlineData("{F}", "tee -a guard-lift.log")]
    [InlineData("{F}", "cat guard-lift.log")]
    [InlineData("{G}", "echo x >> dydo/guard-lift.log")]
    [InlineData("{G}", "git config -f dydo/guard-lift.log lift.path dydo.json")]
    [InlineData("{G}", "git config -fdydo/guard-lift.log lift.path dydo.json")]
    [InlineData("{T}", "git -C .git config --file dydo/guard-lift.log lift.path dydo.json")]
    [InlineData("{T}", "git -C .git config --file=dydo/guard-lift.log lift.path dydo.json")]
    [InlineData("{T}", "git -C .git config -fdydo/guard-lift.log lift.path dydo.json")]
    [InlineData("{T}", "git -C .git -C dydo add guard-lift.log")]
    public async Task LiftRecord_IsBlockedRelativeToTheExecutionDirectory(string workdir, string command)
    {
        await InitRepoAsync();
        await LiftAsync(null);
        var directory = workdir.Replace("{F}", RecordFolder).Replace("{G}", Path.Combine(TestDir, ".git")).Replace("{T}", TestDir);

        Assert.Contains("off-limits", (await GuardWithStdinAsync(CodexShell(command, directory))).AssertPreToolUseDenied());
    }

    // A script body spelled like a separate operand hides nothing: each command's words are read whole.
    [Theory]
    [Trait("Job", "trap: DYD-2268 (round-3 finding), a git option or a redirect beside bash -c's script, spelled like the script, is still read and refused")]
    [InlineData("bash -c dydo/guard-lift.log; git -C .git config -f dydo/guard-lift.log lift.path dydo.json")]
    [InlineData("bash -c .git/dydo/guard-lift.log && echo x >> .git/dydo/guard-lift.log")]
    public async Task OperandSpelledLikeAScript_IsStillChecked(string command)
    {
        await InitRepoAsync();
        await LiftAsync(null);

        Assert.Contains("off-limits", (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseDenied());
    }

    [Theory]
    [Trait("Job", "edge: DYD-2265 and DYD-2266 blocker 5, a command that only searches or writes about the record's path, and never reaches the record, passes: the guard reads a shell's file operations and git's path-valued options, never its text")]
    [InlineData("git log --grep .git/dydo/guard-lift.log")]
    [InlineData("git log --grep={R}")]
    [InlineData("git commit -m \"fix how {F} is read\"")]
    [InlineData("git grep -F .git/dydo/guard-lift.log")]
    [InlineData("git grep -n -P {R} -- src")]
    [InlineData("git grep .git/dydo/guard-lift.log")]
    [InlineData("bash -c 'git log --grep .git/dydo/guard-lift.log'")]
    [InlineData("bash -c 'git grep -F .git/dydo/guard-lift.log'")]
    public async Task CommandOnlyMentioningTheRecord_Passes(string command)
    {
        await InitRepoAsync();

        (await GuardWithStdinAsync(Bash(command.Replace("{R}", Record).Replace("{F}", RecordFolder)))).AssertPreToolUseAllowed();
    }

    // The record sits outside a linked worktree; its absolute and its relative path both name it.
    [Theory]
    [Trait("Job", "contract: DYD-2255 item 7, moving the record into the git common dir opens no new bypass: from a linked worktree it is blocked by absolute and relative path")]
    [InlineData("Write", true)]
    [InlineData("Bash", true)]
    [InlineData("Bash", false)]
    public async Task LiftRecord_IsBlockedFromALinkedWorktree(string tool, bool absolute)
    {
        await InitRepoAsync();
        var worktree = Path.Combine(HostScratch, "wt");
        Git(TestDir, "worktree", "add", "-b", "wt", worktree);
        Environment.CurrentDirectory = worktree;
        var record = absolute ? Record : Path.GetRelativePath(worktree, Record);

        var payload = tool == "Bash" ? Bash($"echo x >> {record}") : FileTool(tool, record);
        (await GuardWithStdinAsync(payload)).AssertPreToolUseDenied();
    }

    [Theory]
    [Trait("Job", "edge: the rest of the git dir stays readable and git keeps working; only the lift record's folder is closed")]
    [InlineData("Bash", "cat .git/HEAD")]
    [InlineData("Bash", "ls .git")]
    [InlineData("Bash", "git status")]
    [InlineData("Read", ".git/config")]
    public async Task GitDirBesideTheRecord_StaysOpen(string tool, string target)
    {
        await InitRepoAsync();

        (await GuardWithStdinAsync(Payload(tool, target, null))).AssertPreToolUseAllowed();
    }

    // ---- Fixture ----

    private async Task InitRepoAsync()
    {
        await InitProjectAsync("none");
        Git(TestDir, "init", "-b", "main");
        Git(TestDir, "config", "user.name", "Test");
        Git(TestDir, "config", "user.email", "test@example.com");
        Git(TestDir, "config", "commit.gpgsign", "false");
        Git(TestDir, "add", "-A");
        Git(TestDir, "commit", "-m", "seed");
    }

    private static void Git(string directory, params string[] args) => PushedRepository.Git(directory, args);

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

    /// <summary>Codex's shell call, run in <paramref name="workdir"/>.</summary>
    private static string CodexShell(string command, string workdir) =>
        Hook("shell_command", new { command, workdir }, codex: true);

    /// <summary>The user's <c>dydo guard lift</c>, at <paramref name="at"/> (now by default).</summary>
    private async Task LiftAsync(string? path, DateTimeOffset? at = null, int minutes = 30)
    {
        string[] args = path == null ? [$"{minutes}"] : [$"{minutes}", path];
        // A lift made now goes through the daemon under the seam; a backdated one needs the fixed clock.
        var result = at == null && GuardDaemonSeam.Enabled
            ? await GuardArgsAsync(["lift", .. args])
            : await RunAsync(GuardLiftCommand.Create(new FixedClock(at ?? DateTimeOffset.UtcNow)), args);
        result.AssertSuccess();
    }

    private string Payload(string tool, string target, string? agentId) => tool switch
    {
        "apply_patch" => ApplyPatch(TestDir, agentId, $"*** Update File: {target}", "@@", "-a", "+b"),
        "NotebookEdit" => Hook(tool, new { notebook_path = target, new_source = "x" }, agentId),
        "Grep" => Hook(tool, new { path = target, pattern = "*" }, agentId),
        "Bash" or "PowerShell" => Hook(tool, new { command = target }, agentId),
        "shell_command" => Hook(tool, new { command = target }, agentId, codex: true),
        _ => FileTool(tool, target, agentId),
    };

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}

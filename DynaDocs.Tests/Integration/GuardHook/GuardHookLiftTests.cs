namespace DynaDocs.Tests.Integration.GuardHook;

using DynaDocs.Commands;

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
    [Trait("Job", "contract: DYD-2255 item 2, a lift never relaxes another layer: dangerous commands, the cd-chain refusal and host memory still bind")]
    [InlineData("Bash", "rm -rf /")]
    [InlineData("Bash", "cd /tmp && ls")]
    [InlineData("Write", "{H}/.claude/projects/p/memory/MEMORY.md")]
    public async Task WholeLift_RelaxesNoOtherLayer(string tool, string target)
    {
        await InitRepoAsync();
        await LiftAsync(null);

        (await GuardWithStdinAsync(Payload(tool, target.Replace("{H}", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).Replace('\\', '/')), null))).AssertPreToolUseDenied();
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
            "dydo guard lift 5 &"),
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

    [Theory]
    [Trait("Job", "edge: a command that only mentions guard lift runs no lift and passes")]
    [InlineData("echo \"dydo guard lift 5\"")]
    [InlineData("git log --grep 'guard lift'")]
    [InlineData("dydo guard --action edit --path src/a.cs")]
    public async Task MentionOfGuardLift_Passes(string command)
    {
        await InitRepoAsync();

        (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseAllowed();
    }

    // ---- The lift record is agent-proof ----

    // {R} is the record, {F} its folder in the git common dir. Every row runs under a whole lift.
    [Theory]
    [Trait("Job", "contract: DYD-2255 item 7 (ruling condition 1), every agent route to the lift record and its folder is blocked: file tools, apply_patch, redirects, tee, cp, mv, rm, chmod, and git commands that name it")]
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
    [InlineData("Bash", "mkdir -p .git/dydo", null)]
    [InlineData("Bash", "ln -s /tmp/forged .git/dydo/guard-lift.log", null)]
    [InlineData("Bash", "cat .git//dydo/./guard-lift.log", null)]
    [InlineData("Bash", "git add -f .git/dydo/guard-lift.log", null)]
    [InlineData("Bash", "git config -f .git/dydo/guard-lift.log lift.path dydo.json", null)]
    [InlineData("Bash", "git -C \".git/dydo\" init", null)]
    [InlineData("Bash", "mv .git /tmp/g", null)]
    [InlineData("Bash", "cp -r /tmp/dydo .git/", null)]
    [InlineData("Bash", "chmod -R 777 .git", null)]
    [InlineData("PowerShell", @"Add-Content -Path .git\dydo\guard-lift.log -Value x", null)]
    [InlineData("Write", "{R}", "wkr-1")]
    [InlineData("Bash", "echo x >> {R}", "wkr-1")]
    public async Task LiftRecord_IsBlockedByEveryRoute(string tool, string target, string? agentId)
    {
        await InitRepoAsync();
        await LiftAsync(null);

        var payload = Payload(tool, target.Replace("{R}", Record).Replace("{F}", RecordFolder), agentId);
        (await GuardWithStdinAsync(payload)).AssertPreToolUseDenied();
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

    /// <summary>The user's <c>dydo guard lift</c>, at <paramref name="at"/> (now by default).</summary>
    private async Task LiftAsync(string? path, DateTimeOffset? at = null, int minutes = 30)
    {
        string[] args = path == null ? [$"{minutes}"] : [$"{minutes}", path];
        (await RunAsync(GuardLiftCommand.Create(new FixedClock(at ?? DateTimeOffset.UtcNow)), args)).AssertSuccess();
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

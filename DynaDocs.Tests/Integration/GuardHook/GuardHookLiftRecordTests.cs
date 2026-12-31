namespace DynaDocs.Tests.Integration.GuardHook;

using System.Text.Json.Nodes;
using DynaDocs.Services;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class GuardHookLiftRecordTests : GuardLiftCaseBase
{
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
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("DR 075 §9 item 6, only the user can run dydo guard lift: the guard refuses it in any agent tool call, anywhere in a chain, pipe or subshell and through the invocation forms it reads, on every attempt")]
    [MemberData(nameof(GuardLiftRuns))]
    [Trait("Job", "contract: DR 075 §9 and DYD-2255 item 6, only the user can run dydo guard lift: the guard refuses it in any agent tool call, anywhere in a chain, pipe or subshell and through the invocation forms it reads, on every attempt")]
    public async Task AgentRunningGuardLift_IsRefused(string lane, string command)
    {
        await InitRepoAsync();

        await AssertRefusedOnEveryAttempt(lane, command);
        Assert.Contains("user-only", (await ShellAsync(lane, command)).Stderr);
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("the refusal binds on Codex's shell tools and in the worker lane")]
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

    [Fact]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a Codex argv envelope is read in the shell it names, not the user's: a bash envelope's escaped dydo guard lift is refused")]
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
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Edge("a command that only mentions guard lift runs no lift and passes")]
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

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("every agent route to the lift record and its folder is blocked: file tools, apply_patch, redirects, tee, cp, mv, rm, chmod, ln, git's path-valued options, and a copy, move or link into the git dir")]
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

        var command = tool == "Bash" ? InBash(target) : target.Replace("{R}", Record).Replace("{F}", RecordFolder);
        var payload = Payload(tool, command, agentId);
        (await GuardWithStdinAsync(payload)).AssertPreToolUseDenied();
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a shell call reaching the lift record relative to its execution directory is blocked: a redirect or tee from Codex's workdir, and git -C with a relative file option, separate, after '=' or glued to -f")]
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

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a git option or a redirect beside bash -c's script, spelled like the script, is still read and refused")]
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
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Edge("a command that only searches or writes about the record's path, and never reaches the record, passes: the guard reads a shell's file operations and git's path-valued options, never its text")]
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

        (await GuardWithStdinAsync(Bash(InBash(command)))).AssertPreToolUseAllowed();
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("moving the record into the git common dir opens no new bypass: from a linked worktree it is blocked by absolute and relative path")]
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

        var payload = tool == "Bash" ? Bash($"echo x >> {BashPath(record)}") : FileTool(tool, record);
        (await GuardWithStdinAsync(payload)).AssertPreToolUseDenied();
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Edge("the rest of the git dir stays readable and git keeps working; only the lift record's folder is closed")]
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

    [Fact]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("outside git the lift record sits where no agent can write it whatever structure.root names: a Write to it is refused, and a whole lift does not open it")]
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
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Edge("a lift record the guard cannot read opens nothing; the protected tier stays closed")]
    [Trait("Job", "edge: a lift record the guard cannot read opens nothing; the protected tier stays closed")]
    public async Task UnreadableRecord_OpensNothing()
    {
        await InitRepoAsync();
        Directory.CreateDirectory(RecordFolder);
        using var holder = MakeUnopenable(Record);

        Assert.StartsWith(ProtectedRefusal, (await GuardWithStdinAsync(FileTool("Write", "dydo.json"))).AssertPreToolUseDenied());
    }

    private static string BashPath(string path) => OperatingSystem.IsWindows() ? path.Replace('\\', '/') : path;

    private string InBash(string command) =>
        command.Replace("{R}", BashPath(Record)).Replace("{F}", BashPath(RecordFolder));
}

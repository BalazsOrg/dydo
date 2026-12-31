namespace DynaDocs.Tests.Integration.GuardHook;

using DynaDocs.Services;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class GuardHookLiftParityTests : GuardHookCaseBase
{
    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a write in an unrelated repository meets no anchored rule of the hook's project, as on base")]
    [Trait("Job", "trap: DYD-2268 (round-3 blocker 2), a write in an unrelated repository meets no anchored rule of the hook's project, as on base")]
    [InlineData("Write")]
    [InlineData("Bash")]
    public async Task WriteInAnUnrelatedRepository_Passes(string tool)
    {
        await InitRepoAsync();
        var target = Path.Combine(OtherRepository(), "dydo", "index.md");

        var payload = tool == "Write" ? FileTool("Write", target) : Bash($"echo x > {target}");
        (await GuardWithStdinAsync(payload)).AssertPreToolUseAllowed();
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("in a worktree nested in the main checkout a relative shell read matches as written, as on base, whether or not the worktree holds a dydo.json")]
    [Trait("Job", "trap: DYD-2268 (round-3 blocker 5), in a worktree nested in the main checkout a relative shell read matches as written, as on base, whether or not the worktree holds a dydo.json")]
    [InlineData("cat src/a.cs", false, "allow")]
    [InlineData("cat src/a.cs", true, "allow")]
    [InlineData("cat dydo/_system/types.json", true, "deny")]
    [InlineData("cat {T}/dydo/_system/types.json", true, "deny")]
    public async Task NestedWorktree_ShellReadMatchesAsWritten(string command, bool withConfig, string decision)
    {
        await InitRepoAsync();
        var nested = Path.Combine(TestDir, "dydo", "_system", ".local", "worktrees", "wt");
        Git(TestDir, "worktree", "add", "-b", "wt", nested);
        if (!withConfig)
            File.Delete(Path.Combine(nested, "dydo.json"));
        Environment.CurrentDirectory = nested;

        Assert.Equal(decision, Decision(await GuardWithStdinAsync(Bash(command.Replace("{T}", TestDir)))));
    }

    [Fact]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a dydo.json inside the project changes no match: an absolute read under it still meets the project's anchored off-limits rule, as on base")]
    [Trait("Job", "trap: DYD-2268 (round-3 new blocker 1), a dydo.json inside the project changes no match: an absolute read under it still meets the project's anchored off-limits rule, as on base")]
    public async Task NestedProjectConfig_ChangesNoMatch()
    {
        await InitProjectAsync();
        WriteFile("dydo/files-off-limits.md", ReadFile("dydo/files-off-limits.md") + "\n## Off-Limits Patterns\n```\nvendor/lib/keys.txt\n```\n");
        WriteFile("vendor/lib/dydo.json", "{}");

        var read = FileTool("Read", Path.Combine(TestDir, "vendor", "lib", "keys.txt"));
        Assert.StartsWith(OffLimitsRefusal, (await GuardWithStdinAsync(read)).AssertPreToolUseDenied());
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a git grep for the lift record's path as text passes, as on base")]
    [Trait("Job", "trap: DYD-2268 (round-3 blocker 3), a git grep for the lift record's path as text passes, as on base")]
    [InlineData("git grep -C 3 .git/dydo/guard-lift.log")]
    [InlineData("git grep -C 3 {R}")]
    public async Task GitGrepForTheRecordPath_Passes(string command)
    {
        await InitRepoAsync();
        var record = Path.Combine(TestDir, ".git", "dydo", "guard-lift.log");

        (await GuardWithStdinAsync(Bash(command.Replace("{R}", record)))).AssertPreToolUseAllowed();
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("git text that spells an include.path naming the lift record passes, as on base: a search pattern or message is no config value")]
    [Trait("Job", "trap: DYD-2272 (round-4 blocker 2), git text that spells an include.path naming the lift record passes, as on base: a search pattern or message is no config value")]
    [InlineData("git grep -F -e 'include.path=.git/dydo/guard-lift.log'")]
    [InlineData("git log --grep include.path=.git/dydo/guard-lift.log")]
    [InlineData("git commit -m 'include.path=.git/dydo/guard-lift.log'")]
    public async Task GitTextSpellingAnIncludePath_Passes(string command)
    {
        await InitRepoAsync();

        (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseAllowed();
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a shell operation on the git dir that cannot put a folder into it passes, as on base: a permission repair or a copy out of it")]
    [Trait("Job", "trap: DYD-2272 (round-4 blocker 5), a shell operation on the git dir that cannot put a folder into it passes, as on base: a permission repair or a copy out of it")]
    [InlineData("chmod u+rwx .git")]
    [InlineData("chmod -R 777 .git")]
    [InlineData("cp -r .git .git-backup")]
    public async Task GitDirChangePuttingNothingInIt_Passes(string command)
    {
        await InitRepoAsync();

        (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseAllowed();
    }

    private async Task InitRepoAsync()
    {
        await InitProjectAsync();
        Git(TestDir, "init", "-b", "main");
        Git(TestDir, "config", "user.name", "Test");
        Git(TestDir, "config", "user.email", "test@example.com");
        Git(TestDir, "config", "commit.gpgsign", "false");
        Git(TestDir, "add", "-A");
        Git(TestDir, "commit", "-m", "seed");
    }

    private static void Git(string directory, params string[] args) => PushedRepository.Git(directory, args);

    private string OtherRepository()
    {
        var other = Path.Combine(HostScratch, "other");
        Directory.CreateDirectory(other);
        Assert.False(GitRunner.Run(other, "rev-parse", "--git-dir").Ok, "a repository encloses the scratch folder; this case would write in it");
        Git(other, "init", "-b", "main");
        return other;
    }
}

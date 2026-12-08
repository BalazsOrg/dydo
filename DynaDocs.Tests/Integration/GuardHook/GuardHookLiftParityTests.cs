namespace DynaDocs.Tests.Integration.GuardHook;

using DynaDocs.Services;

/// <summary>
/// Without a lift, the guard answers as it did before <c>dydo guard lift</c> existed (DYD-2268): the
/// lift reads a target where the call runs only for itself, so no tier changes which root or which
/// path it matches. Each case is a round-3 review case of DYD-2255, answered as the guard at
/// ea6f61085 answers it. The class names nothing the lift added, so the same file runs on that base.
/// </summary>
[Collection("Integration")]
public sealed class GuardHookLiftParityTests : GuardHookCaseBase
{
    // dydo/index.md is protected by a rule anchored at the project's root. Another repository's file
    // of the same name, named absolutely, lies outside the project.
    [Theory]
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

    // dydo's own worktrees sit under the main checkout's dydo/_system/.local/worktrees. The hook runs
    // in the nested worktree, with or without a dydo.json of its own; {T} is the main checkout.
    [Theory]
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

    // A folder in the project that holds a dydo.json of its own, as a vendored project does.
    [Fact]
    [Trait("Job", "trap: DYD-2268 (round-3 new blocker 1), a dydo.json inside the project changes no match: an absolute read under it still meets the project's anchored off-limits rule, as on base")]
    public async Task NestedProjectConfig_ChangesNoMatch()
    {
        await InitProjectAsync();
        WriteFile("dydo/files-off-limits.md", ReadFile("dydo/files-off-limits.md") + "\n## Off-Limits Patterns\n```\nvendor/lib/keys.txt\n```\n");
        WriteFile("vendor/lib/dydo.json", "{}");

        var read = FileTool("Read", Path.Combine(TestDir, "vendor", "lib", "keys.txt"));
        Assert.StartsWith(OffLimitsRefusal, (await GuardWithStdinAsync(read)).AssertPreToolUseDenied());
    }

    // git grep's -C takes a count; the record's path that follows is the pattern, text to search for.
    [Theory]
    [Trait("Job", "trap: DYD-2268 (round-3 blocker 3), a git grep for the lift record's path as text passes, as on base")]
    [InlineData("git grep -C 3 .git/dydo/guard-lift.log")]
    [InlineData("git grep -C 3 {R}")]
    public async Task GitGrepForTheRecordPath_Passes(string command)
    {
        await InitRepoAsync();
        var record = Path.Combine(TestDir, ".git", "dydo", "guard-lift.log");

        (await GuardWithStdinAsync(Bash(command.Replace("{R}", record)))).AssertPreToolUseAllowed();
    }

    // ---- Fixture ----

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

    /// <summary>A second repository beside the project, outside it and outside any other repository.</summary>
    private string OtherRepository()
    {
        var other = Path.Combine(HostScratch, "other");
        Directory.CreateDirectory(other);
        Assert.False(GitRunner.Run(other, "rev-parse", "--git-dir").Ok, "a repository encloses the scratch folder; this case would write in it");
        Git(other, "init", "-b", "main");
        return other;
    }
}

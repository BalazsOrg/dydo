namespace DynaDocs.Tests.Integration.GuardRoutes;

using DynaDocs.Commands;
using DynaDocs.Services;
using DynaDocs.Tests.Integration.GuardHook;
using Dytest.TestTags;
using static DynaDocs.Tests.Integration.PushedRepository;

/// <summary>
/// The guard's git checks when git gives no answer (DYD-4236): the call is refused, and told why. Before,
/// a git that could not start read as "not a repository", and a lookup that threw as an internal error; both let the call through.
/// </summary>
[Collection("Integration")]
public sealed class GuardRoutesGitMissingTests : GuardHookCaseBase
{
    private const string NoGit = "no git on PATH";
    private const string NotAProgram = "a git that is no program";
    private const string BrokenLink = "a broken link ahead of git";

    private readonly string _path = Environment.GetEnvironmentVariable("PATH")!;

    private async Task<string> Refusal(string git, string command)
    {
        if (OperatingSystem.IsWindows())
            throw new SkipException("The stand-ins for git are POSIX files.");
        await InitProjectAsync("none");
        File.AppendAllText(Path.Combine(TestDir, ".gitignore"), "\n/origin.git/\n");
        Create(TestDir, Path.Combine(TestDir, "origin.git"));
        Git(TestDir, "switch", "-q", "-c", "main");
        File.WriteAllText(Path.Combine(TestDir, "wip.txt"), "w\n");
        var folder = Directory.CreateDirectory(Path.Combine(HostScratch, "programs")).FullName;
        var file = Path.Combine(folder, "git");
        if (git == NotAProgram)
        {
            File.WriteAllText(file, "not a program\n");
            File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        }
        else if (git == BrokenLink)
        {
            File.CreateSymbolicLink(file, Path.Combine(folder, "gone"));
        }

        try
        {
            Environment.SetEnvironmentVariable("PATH", git == BrokenLink ? $"{folder}:{_path}" : folder);
            var result = await GuardWithStdinAsync(Bash(command));
            Assert.True(Decision(result) == "deny", $"not denied, exit {result.ExitCode}: {result.Stdout}{result.Stderr}");
            return result.Stderr;
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", _path);
        }
    }

    [SkippableTheory]
    [Feature("dydo"), IntegrationTest(typeof(GuardCommand)), Trap("a git that gave no answer let a pull request open from a tree nobody had checked, or was blamed on the branch or repository the call names")]
    [Trait("Job", "trap: DYD-4236 the PR-ready check refuses when git gives no answer, and says that is why")]
    [InlineData(NoGit, "gh pr ready")]
    [InlineData(NoGit, "gh pr ready topic")]
    [InlineData(NoGit, "gh pr create -R someone/else --title t")]
    [InlineData(NotAProgram, "gh pr ready")]
    public async Task APrCallIsRefused_WhenGitGivesNoAnswer(string git, string command)
    {
        var stderr = await Refusal(git, command);

        Assert.StartsWith("BLOCKED: The guard cannot check the tree this PR call shows.", stderr, StringComparison.Ordinal);
        Assert.Contains("  git could not start: ", stderr, StringComparison.Ordinal);
        Assert.Contains("Put git on the PATH", stderr, StringComparison.Ordinal);
        Assert.DoesNotContain("names", stderr, StringComparison.Ordinal);
    }

    [SkippableTheory]
    [Feature("dydo"), IntegrationTest(typeof(GuardCommand)), Trap("a git that gave no answer let a push to the default branch through")]
    [Trait("Job", "trap: DYD-4236 the default-branch check refuses a push when git gives no answer")]
    [InlineData(NoGit)]
    [InlineData(NotAProgram)]
    public async Task APushIsRefused_WhenGitGivesNoAnswer(string git)
    {
        var stderr = await Refusal(git, "git push origin HEAD");

        Assert.StartsWith("BLOCKED: The guard cannot tell whether this git push updates the default branch", stderr, StringComparison.Ordinal);
        Assert.Contains("Put git on the PATH", stderr, StringComparison.Ordinal);
    }

    [SkippableTheory]
    [Feature("dydo"), IntegrationTest(typeof(GuardCommand)), Trap("a broken link ahead of git made the lookup throw, and the guard let through what it denies")]
    [Trait("Job", "trap: DYD-4234 K1 a broken link ahead of git changes no refusal")]
    [InlineData("gh pr ready", "untracked files: wip.txt")]
    [InlineData("git push origin HEAD", "BLOCKED: This git push updates main, the default branch")]
    public async Task ABrokenLinkAheadOfGit_ChangesNoRefusal(string command, string refusal)
    {
        Assert.Contains(refusal, await Refusal(BrokenLink, command), StringComparison.Ordinal);
    }

    // The guard lets a call through on an exception it does not expect, so none may leave the lookup.
    [Fact]
    [Feature("dydo"), UnitTest(needs: "a system on which looking for a file fails in a way the lookup does not foresee", notBuilt: "the failures it knows are the integration cases above; this is for the ones it does not"), Trap("a lookup that failed in a way nobody expected ended in the guard letting the call through")]
    [Trait("Job", "trap: DYD-4253 whatever fails while git is looked for, git gave no answer")]
    public void ALookupThatFailsUnexpectedly_IsAGitThatDidNotStart()
    {
        var result = GitRunner.Finish(() => throw new DllNotFoundException("no libc"), "");

        Assert.Equal((false, false, "git could not start: no libc"), (result.Started, result.Ok, result.Error));
    }

    [Fact]
    [Feature("dydo"), IntegrationTest(typeof(GuardCommand)), Trap("a branch's worktree that is gone was reported as a git that could not start")]
    [Trait("Job", "trap: DYD-4236 a listed worktree whose folder is gone is refused with what to do about it")]
    public async Task ABranchWhoseWorktreeIsGone_IsRefusedWithTheWayOut()
    {
        await InitProjectAsync("none");
        Create(TestDir, Path.Combine(TestDir, "origin.git"));
        var gone = Path.Combine(HostScratch, "gone");
        Git(TestDir, "worktree", "add", "-q", "-b", "topic", gone);
        LinkSafeDelete.DeleteTree(gone);

        var result = await GuardWithStdinAsync(Bash("gh pr ready topic"));

        Assert.True(Decision(result) == "deny", $"not denied, exit {result.ExitCode}: {result.Stdout}{result.Stderr}");
        Assert.Contains("is not an available work tree; run git worktree prune", result.Stderr, StringComparison.Ordinal);
    }

    // The upstream's ref is there and its commit is not, as a broken fetch leaves it: git names the upstream and cannot compare.
    [Fact]
    [Feature("dydo"), IntegrationTest(typeof(GuardCommand)), Trap("an upstream git could not compare with threw, and the guard let a pull request open from a dirty tree")]
    [Trait("Job", "trap: DYD-4259 N2 a pull request call is refused when git cannot compare the branch with its upstream")]
    public async Task AnUpstreamThatCannotBeCompared_IsAProblem()
    {
        await InitProjectAsync("none");
        Create(TestDir, Path.Combine(TestDir, "origin.git"));
        Git(TestDir, "pack-refs", "--all");
        var head = Path.Combine(TestDir, ".git", "refs", "remotes", "origin", "feature");
        Directory.CreateDirectory(Path.GetDirectoryName(head)!);
        File.WriteAllText(head, new string('1', 40) + "\n");

        var result = await GuardWithStdinAsync(Bash("gh pr ready"));

        Assert.True(Decision(result) == "deny", $"not denied, exit {result.ExitCode}: {result.Stdout}{result.Stderr}");
        Assert.Contains("HEAD cannot be compared with its upstream origin/feature: ", result.Stderr, StringComparison.Ordinal);
    }

    [Theory]
    [Feature("dydo"), IntegrationTest(typeof(GuardCommand)), Trap("a call from a folder that is not there was told to put git on PATH")]
    [Trait("Job", "trap: DYD-4236 a call from a folder that is not there is refused, and the refusal names the folder")]
    [InlineData("git push origin HEAD")]
    [InlineData("gh pr ready")]
    public async Task ACallFromAFolderThatIsNotThere_IsRefused(string command)
    {
        await InitProjectAsync("none");
        var gone = Path.Combine(HostScratch, "gone");

        var result = await GuardWithStdinAsync(Hook("Bash", new { command }, cwd: gone));

        Assert.True(Decision(result) == "deny", $"not denied, exit {result.ExitCode}: {result.Stdout}{result.Stderr}");
        Assert.Contains($"there is no folder {gone}", result.Stderr, StringComparison.Ordinal);
        Assert.DoesNotContain("PATH", result.Stderr, StringComparison.Ordinal);
    }
}

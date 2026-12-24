namespace DynaDocs.Tests.Integration.GuardRoutes;

using DynaDocs.Commands;
using DynaDocs.Tests.Integration.GuardHook;
using Dytest.TestTags;
using static DynaDocs.Tests.Integration.PushedRepository;

/// <summary>
/// The guard's git checks when git gives no answer (DYD-4236): the call is refused, as a tree that is not ready is. Before,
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
    [Feature("dydo"), IntegrationTest(typeof(GuardCommand)), Trap("a git that gave no answer let a pull request open from a tree nobody had checked")]
    [Trait("Job", "trap: DYD-4236 the PR-ready check refuses when git gives no answer")]
    [InlineData(NoGit, "git could not start: no git on PATH; the tree was not checked")]
    [InlineData(NotAProgram, "; the tree was not checked")]
    [InlineData(BrokenLink, "untracked files: wip.txt")]
    public async Task APrCallIsRefused_WhenGitGivesNoAnswer(string git, string reason)
    {
        var stderr = await Refusal(git, "gh pr ready");

        Assert.StartsWith("BLOCKED: This PR would not match the branch in your tree.", stderr, StringComparison.Ordinal);
        Assert.Contains(reason, stderr, StringComparison.Ordinal);
    }

    [SkippableTheory]
    [Feature("dydo"), IntegrationTest(typeof(GuardCommand)), Trap("a git that gave no answer let a push to the default branch through")]
    [Trait("Job", "trap: DYD-4236 the default-branch check refuses a push when git gives no answer")]
    [InlineData(NoGit, "BLOCKED: The guard cannot tell whether this git push updates the default branch")]
    [InlineData(NotAProgram, "BLOCKED: The guard cannot tell whether this git push updates the default branch")]
    [InlineData(BrokenLink, "BLOCKED: This git push updates main, the default branch")]
    public async Task APushIsRefused_WhenGitGivesNoAnswer(string git, string refusal)
    {
        Assert.StartsWith(refusal, await Refusal(git, "git push origin HEAD"), StringComparison.Ordinal);
    }
}

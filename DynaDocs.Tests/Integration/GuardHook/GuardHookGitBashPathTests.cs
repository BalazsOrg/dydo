namespace DynaDocs.Tests.Integration.GuardHook;

using static DynaDocs.Tests.Integration.PushedRepository;

/// <summary>
/// A full path as Git Bash writes it on Windows, <c>/c/Users/me/project</c> for <c>C:\Users\me\project</c>, gets the
/// answer of the drive's own spelling (dydo/understand/guard-system-paths.md; DYD-4270). Off Windows no path has a
/// second spelling, so there each row asks about one path twice.
/// </summary>
[Collection("Integration")]
public sealed class GuardHookGitBashPathTests : GuardHookCaseBase
{
    [Theory]
    [Trait("Job", "trap: DYD-4270 on Windows a rule named from the project's root, and the lift record, missed a path in Git Bash's /c/ spelling; twin: an open file there stays open")]
    [InlineData("Bash", "dydo/index.md", true)]
    [InlineData("Bash", "dydo/_system/x.md", true)]
    [InlineData("Bash", ".git/dydo/guard-lift.log", true)]
    [InlineData("Write", "dydo/index.md", true)]
    [InlineData("Bash", "notes/open.md", false)]
    [InlineData("Write", "notes/open.md", false)]
    public async Task AGitBashPath_GetsTheAnswerOfTheDrivesSpelling(string tool, string target, bool refused)
    {
        await InitProjectAsync("none");
        Create(TestDir, Path.Combine(HostScratch, "origin.git"));
        var full = $"{TestDir.Replace('\\', '/')}/{target}";

        foreach (var path in new[] { full, InGitBash(full) })
        {
            var result = await GuardWithStdinAsync(tool == "Bash" ? Bash($"rm {path}") : FileTool(tool, path));

            Assert.True(Decision(result) == (refused ? "deny" : "allow"), $"{tool} {path}: expected {(refused ? "a refusal" : "a pass")}\n{result.Stderr}");
        }
    }

    // C:/c/Users/me/project is another folder than C:/Users/me/project, however alike /c/ makes them look.
    [Fact]
    [Trait("Job", "contract: guard-system-paths.md a folder really called c at a drive's root is not the drive")]
    public async Task AFolderCalledC_IsNotReadAsTheDrive()
    {
        await InitProjectAsync("none");
        var full = $"{TestDir.Replace('\\', '/')}/dydo/index.md";
        var drive = OperatingSystem.IsWindows() ? full[..2] : "";

        var result = await GuardWithStdinAsync(Bash($"rm {drive}/c{full[drive.Length..]}"));

        Assert.True(result.IsPreToolUseAllowed, result.Stderr);
    }

    private static string InGitBash(string path) =>
        OperatingSystem.IsWindows() ? $"/{char.ToLowerInvariant(path[0])}{path[2..]}" : path;
}

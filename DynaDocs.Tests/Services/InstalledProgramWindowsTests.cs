namespace DynaDocs.Tests.Services;

using DynaDocs.Commands;
using DynaDocs.Services;
using DynaDocs.Utils;
using Dytest.TestTags;

/// <summary>
/// <see cref="InstalledProgramTests"/> on Windows, which itself looks in the current folder before PATH and runs a file by
/// its extension (DYD-4236). The planted programs are copies of one of Windows' own, or scripts that leave a file behind.
/// </summary>
[Collection("Integration")]
public sealed class InstalledProgramWindowsTests : IDisposable
{
    private readonly string _path = Environment.GetEnvironmentVariable("PATH")!;
    private readonly string _directory = Environment.CurrentDirectory;
    private readonly string _current = Directory.CreateTempSubdirectory("dydo-programs-").FullName;

    public void Dispose()
    {
        Environment.CurrentDirectory = _directory;
        Environment.SetEnvironmentVariable("PATH", _path);
        Directory.Delete(_current, true);
    }

    private string Ran => Path.Combine(_current, "ran.txt");

    private void Plant(string name)
    {
        Skip.IfNot(OperatingSystem.IsWindows(), "Windows alone runs a file by its extension.");
        File.Copy(Path.Combine(Environment.SystemDirectory, "hostname.exe"), Path.Combine(_current, name + ".exe"));
        foreach (var extension in new[] { ".cmd", ".bat" })
            File.WriteAllText(Path.Combine(_current, name + extension), $"@echo ran> \"{Ran}\"\r\n");
        Environment.CurrentDirectory = _current;
    }

    [SkippableFact]
    [Feature("dydo.test"), IntegrationTest(typeof(TestCommand)), Trap("Windows ran a git.exe in the current folder in place of the installed one")]
    [Trait("Job", "trap: DYD-4236 Windows ran a file in the current folder in place of the installed program")]
    public void TheInstalledGitRuns_NotOneInTheCurrentFolder()
    {
        Plant("git");

        var version = GitRunner.Run(_current, "--version");

        Assert.True(version.Text.StartsWith("git version ", StringComparison.Ordinal), $"exit {version.ExitCode}: {version.Text}{version.Error}");
        Assert.False(File.Exists(Ran), "a script in the current folder ran");
    }

    [SkippableTheory]
    [Feature("dydo.test"), IntegrationTest(typeof(TestCommand)), Edge("an empty or relative PATH entry does not lead Windows back to the current folder")]
    [Trait("Job", "trap: DYD-4236 a program that is not on PATH is reported, whatever the current folder holds")]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("\"\"")]
    public void ADytestInTheCurrentFolderAlone_IsNotInstalled(string entry)
    {
        Plant("dytest");
        Environment.SetEnvironmentVariable("PATH", $"{entry};{Environment.SystemDirectory};{entry}");

        var (exit, _, stderr) = ConsoleCapture.All(() => TestCommand.ExecuteAsync([]).GetAwaiter().GetResult());

        Assert.Equal(ExitCodes.ToolError, exit);
        Assert.StartsWith("dydo test: DYTEST is not installed: no runnable dytest on PATH.", stderr, StringComparison.Ordinal);
        Assert.False(File.Exists(Ran), "a script in the current folder ran");
    }
}

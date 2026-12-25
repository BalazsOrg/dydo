namespace DynaDocs.Tests.Services;

using DynaDocs.Commands;
using DynaDocs.Services;
using DynaDocs.Utils;
using Dytest.TestTags;

/// <summary>
/// <see cref="InstalledProgramTests"/> on Windows, which itself looks in the current folder before PATH and runs a file by
/// its extension (DYD-4236). The planted programs are copies of one of Windows' own, or scripts that leave a file behind.
/// They name no DYTEST feature: DYTEST runs on Linux, where their skip would keep its gate from ever turning green.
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
    [IntegrationTest(typeof(InstalledProgram)), Trap("Windows ran a git.exe in the current folder in place of the installed one")]
    [Trait("Job", "trap: DYD-4236 Windows ran a file in the current folder in place of the installed program")]
    public void TheInstalledGitRuns_NotOneInTheCurrentFolder()
    {
        Plant("git");

        var version = GitRunner.Run(_current, "--version");

        Assert.True(version.Text.StartsWith("git version ", StringComparison.Ordinal), $"exit {version.ExitCode}: {version.Text}{version.Error}");
        Assert.False(File.Exists(Ran), "a script in the current folder ran");
    }

    [SkippableTheory]
    [IntegrationTest(typeof(InstalledProgram)), Trap("a program in the current folder alone ran, PATH entries that lead back there included")]
    [Trait("Job", "trap: DYD-4236 a program that is not on PATH is reported, whatever the current folder holds")]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("\"\"")]
    [InlineData("the current folder without its drive")]
    [InlineData("the drive and a folder relative to it")]
    public void ADytestInTheCurrentFolderAlone_IsNotInstalled(string entry)
    {
        Plant("dytest");
        entry = entry switch
        {
            "the current folder without its drive" => _current[2..],
            "the drive and a folder relative to it" => _current[..2] + ".",
            _ => entry
        };
        Environment.SetEnvironmentVariable("PATH", $"{entry};{Environment.SystemDirectory};{entry}");

        var (exit, _, stderr) = ConsoleCapture.All(() => TestCommand.ExecuteAsync([]).GetAwaiter().GetResult());

        Assert.Equal(ExitCodes.ToolError, exit);
        Assert.StartsWith("dydo test: DYTEST is not installed: no runnable dytest on PATH.", stderr, StringComparison.Ordinal);
        Assert.False(File.Exists(Ran), "a script in the current folder ran");
    }

    [SkippableFact]
    [IntegrationTest(typeof(InstalledProgram)), Contract("a name that has its extension is looked for as it is, on PATH and not in the current folder")]
    [Trait("Job", "contract: configuration.md a bare runner is looked up on PATH as it is named, its extension included")]
    public void ARunnerNamedWithItsExtension_IsTheOneOnPath()
    {
        Skip.IfNot(OperatingSystem.IsWindows(), "Windows alone runs a file by its extension.");
        var installed = Directory.CreateDirectory(Path.Combine(_current, "installed")).FullName;
        File.WriteAllText(Path.Combine(installed, "checks.cmd"), "@exit /b 7\r\n");
        File.WriteAllText(Path.Combine(_current, "checks.cmd"), "@exit /b 8\r\n");
        File.WriteAllText(Path.Combine(_current, "dydo.json"), """{ "testing": { "runner": ["checks.cmd"] } }""");
        Environment.CurrentDirectory = _current;
        Environment.SetEnvironmentVariable("PATH", $"{installed};{_path}");

        var (exit, stdout, stderr) = ConsoleCapture.All(() => CodeCheckCommand.ExecuteAsync("code-check", [], _current, CancellationToken.None).GetAwaiter().GetResult());

        Assert.True(exit == 7, $"exit {exit}, expected 7: {stdout}{stderr}");
    }
}

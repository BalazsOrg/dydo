namespace DynaDocs.Tests.Services;

using System.Diagnostics;
using DynaDocs.Commands;
using DynaDocs.Services;
using DynaDocs.Services.Map;
using DynaDocs.Services.Merge;
using Dytest.TestTags;

/// <summary>
/// dydo starts the installed <c>git</c>, <c>gh</c>, <c>dytest</c>, test runner and browser opener, never a file of that name
/// in the folder it runs in: a repository could hold one, and dydo would run it and believe it (DYD-4236). Off Windows, where
/// a script needs no extension to run; <see cref="InstalledProgramWindowsTests"/> has Windows.
/// </summary>
[Collection("Integration")]
public sealed class InstalledProgramTests : IDisposable
{
    private const string Nowhere = "/nowhere";

    private readonly string _path = Environment.GetEnvironmentVariable("PATH")!;
    private readonly string _directory = Environment.CurrentDirectory;
    private readonly string _scratch = Directory.CreateTempSubdirectory("dydo-programs-").FullName;
    private readonly string _current;
    private readonly string _installed;

    public InstalledProgramTests()
    {
        _current = Directory.CreateDirectory(Path.Combine(_scratch, "current")).FullName;
        _installed = Directory.CreateDirectory(Path.Combine(_scratch, "installed")).FullName;
        File.WriteAllText(Path.Combine(_current, "dydo.json"), """{ "testing": { "runner": ["runner"] } }""");
    }

    public void Dispose()
    {
        Environment.CurrentDirectory = _directory;
        Environment.SetEnvironmentVariable("PATH", _path);
        Directory.Delete(_scratch, true);
    }

    /// <summary>A program that leaves its folder's name behind, so a case can tell which one ran.</summary>
    private void Script(string folder, string name, bool runs = true)
    {
        if (OperatingSystem.IsWindows())
            throw new SkipException("Windows has its own cases.");
        var file = Path.Combine(folder, name);
        File.WriteAllText(file, $"#!/bin/sh\necho ran >> '{_scratch}/{Path.GetFileName(folder)}.ran'\n");
        File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite | (runs ? UnixFileMode.UserExecute : 0));
    }

    private bool Ran(string folder) => File.Exists(Path.Combine(_scratch, Path.GetFileName(folder) + ".ran"));

    /// <summary>Has dydo start the program, and returns what dydo says of a start that failed.</summary>
    private string Start(string name)
    {
        Environment.CurrentDirectory = _current;
        switch (name)
        {
            case "git":
                return GitRunner.Run(_current, "--version").Error;
            case "gh":
                return new GhApi("github.com").Send("GET", "repos/acme/widgets").Error;
            case "dytest":
                return ConsoleCapture.All(() => TestCommand.ExecuteAsync([]).GetAwaiter().GetResult()).stderr;
            case "runner":
                return ConsoleCapture.All(() => GapCheckCommand.ExecuteAsync([], _current, CancellationToken.None).GetAwaiter().GetResult()).stderr;
            default:
                return ConsoleCapture.All(() =>
                {
                    BrowserLauncher.Open(new Uri("http://localhost/"), start =>
                    {
                        using var opener = Process.Start(start)!;
                        opener.WaitForExit();
                        return null;
                    });
                    return 0;
                }).stderr;
        }
    }

    private static string Opener => OperatingSystem.IsMacOS() ? "open" : "xdg-open";

    public static TheoryData<string> Programs => ["git", "gh", "dytest", "runner", "opener"];

    [SkippableTheory]
    [Feature("dydo.test"), IntegrationTest(typeof(TestCommand)), Trap("a file in the current folder ran in place of the installed program, and dydo believed it")]
    [Trait("Job", "trap: DYD-4236 a file in the current folder ran in place of the installed program")]
    [MemberData(nameof(Programs))]
    public void TheInstalledProgramRuns_NotOneInTheCurrentFolder(string program)
    {
        var name = program == "opener" ? Opener : program;
        Script(_current, name);
        Script(_installed, name);
        Environment.SetEnvironmentVariable("PATH", _installed + ":" + _path);

        Start(program);

        Assert.Equal((false, true), (Ran(_current), Ran(_installed)));
    }

    [SkippableTheory]
    [Feature("dydo.test"), IntegrationTest(typeof(TestCommand)), Edge("a file in the current folder that cannot run does not hide the installed program")]
    [Trait("Job", "trap: DYD-4236 a file in the current folder hid the installed program")]
    [MemberData(nameof(Programs))]
    public void AFileInTheCurrentFolderThatCannotRun_HidesNothing(string program)
    {
        var name = program == "opener" ? Opener : program;
        Script(_current, name, runs: false);
        Script(_installed, name);
        Environment.SetEnvironmentVariable("PATH", _installed + ":" + _path);

        Start(program);

        Assert.True(Ran(_installed), "the installed program did not run");
    }

    [SkippableTheory]
    [Feature("dydo.test"), IntegrationTest(typeof(TestCommand)), Contract("a program that is not on PATH gives its clear message, whatever the current folder holds")]
    [Trait("Job", "contract: DYD-4236 a program that is not on PATH is reported as before")]
    [InlineData("git", "git could not start: ")]
    [InlineData("gh", "gh could not start: ")]
    [InlineData("dytest", "dydo test: DYTEST is not installed: no runnable dytest on PATH.")]
    [InlineData("runner", "dydo.json testing.runner could not start ")]
    [InlineData("opener", "Could not open a browser; open the URL above yourself.")]
    public void AProgramThatIsNotOnPath_IsReported_AndTheOneInTheCurrentFolderDoesNotRun(string program, string message)
    {
        Script(_current, program == "opener" ? Opener : program);
        Environment.SetEnvironmentVariable("PATH", Nowhere);

        var said = Start(program);

        Assert.Contains(message, said, StringComparison.Ordinal);
        Assert.False(Ran(_current), "the file in the current folder ran");
    }

    // An empty entry means the current folder to a POSIX shell, and a relative one means a folder below it.
    [SkippableTheory]
    [Feature("dydo.test"), IntegrationTest(typeof(TestCommand)), Edge("a PATH entry that is empty or relative names the current folder or one below it, and is not searched")]
    [Trait("Job", "trap: DYD-4236 PATH entries that lead back to the current folder")]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("tools")]
    [InlineData("../current")]
    public void AnEmptyOrRelativePathEntry_IsNotSearched(string entry)
    {
        Script(_current, "git");
        Script(Directory.CreateDirectory(Path.Combine(_current, "tools")).FullName, "git");
        Environment.SetEnvironmentVariable("PATH", $"{entry}:{Nowhere}:{entry}");

        Assert.Contains("git could not start: ", Start("git"), StringComparison.Ordinal);
        Assert.False(Ran(_current) || Ran("tools"), "a file below the current folder ran");
    }

    [SkippableFact]
    [Feature("dydo.test"), IntegrationTest(typeof(TestCommand)), Contract("the first PATH folder that holds a runnable file of the name wins, past one that holds a file that cannot run")]
    [Trait("Job", "contract: DYD-4236 PATH is searched in order, as a shell does")]
    public void TheFirstRunnableOneOnPath_Runs()
    {
        var second = Directory.CreateDirectory(Path.Combine(_scratch, "second")).FullName;
        Script(_installed, "git", runs: false);
        Script(second, "git");
        Environment.SetEnvironmentVariable("PATH", $"{Nowhere}:{_installed}:{second}:{_path}");

        Start("git");

        Assert.True(Ran(second), "the runnable git further down PATH did not run");
    }
}

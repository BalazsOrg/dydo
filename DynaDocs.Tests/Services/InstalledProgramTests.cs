namespace DynaDocs.Tests.Services;

using System.Diagnostics;
using DynaDocs.Commands;
using DynaDocs.Services;
using DynaDocs.Services.Map;
using DynaDocs.Services.Merge;
using DynaDocs.Utils;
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
            case "archive's gh":
                return SafeDeleteGitHub.Check(new SafeDeleteGitHubTarget("https://github.com/acme/widgets.git", "ticket", null)) ?? "";
            case "dytest":
                return ConsoleCapture.All(() => TestCommand.ExecuteAsync([]).GetAwaiter().GetResult()).stderr;
            case "runner":
                return DydoCli.Run("gap-check").Stderr;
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

    private static string FileOf(string program) => program switch
    {
        "opener" => OperatingSystem.IsMacOS() ? "open" : "xdg-open",
        "archive's gh" => "gh",
        _ => program
    };

    public static TheoryData<string> Programs => ["git", "gh", "archive's gh", "dytest", "runner", "opener"];

    [SkippableTheory]
    [Feature("dydo"), IntegrationTest(typeof(InstalledProgram)), Trap("a file in the current folder ran in place of the installed program, and dydo believed it")]
    [Trait("Job", "trap: DYD-4236 a file in the current folder ran in place of the installed program")]
    [MemberData(nameof(Programs))]
    public void TheInstalledProgramRuns_NotOneInTheCurrentFolder(string program)
    {
        var name = FileOf(program);
        Script(_current, name);
        Script(_installed, name);
        Environment.SetEnvironmentVariable("PATH", _installed + ":" + _path);

        Start(program);

        Assert.Equal((false, true), (Ran(_current), Ran(_installed)));
    }

    [SkippableTheory]
    [Feature("dydo"), IntegrationTest(typeof(InstalledProgram)), Contract("a program that is not on PATH gives its clear message, whatever the current folder holds")]
    [Trait("Job", "contract: DYD-4236 a program that is not on PATH is reported as before")]
    [InlineData("git", "git could not start: ")]
    [InlineData("gh", "gh could not start: ")]
    [InlineData("archive's gh", "GitHub PR lookup unavailable, malformed or incomplete; local target retained")]
    [InlineData("dytest", "dydo test: DYTEST is not installed: no runnable dytest on PATH.")]
    [InlineData("runner", "dydo.json testing.runner could not start ")]
    [InlineData("opener", "Could not open a browser; open the URL above yourself.")]
    public void AProgramThatIsNotOnPath_IsReported_AndTheOneInTheCurrentFolderDoesNotRun(string program, string message)
    {
        Script(_current, FileOf(program));
        Environment.SetEnvironmentVariable("PATH", Nowhere);

        var said = Start(program);

        Assert.Contains(message, said, StringComparison.Ordinal);
        Assert.False(Ran(_current), "the file in the current folder ran");
    }

    // An empty entry means the current folder to a POSIX shell, and a relative one means a folder below it.
    [SkippableTheory]
    [Feature("dydo"), IntegrationTest(typeof(InstalledProgram)), Trap("a PATH entry that is empty or relative names the current folder or one below it, and is not searched")]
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

    [SkippableTheory]
    [Feature("dydo"), IntegrationTest(typeof(InstalledProgram)), Edge("a file earlier on PATH that this user cannot run is passed over, whoever else can")]
    [Trait("Job", "edge: DYD-4248 1 a file this user cannot run hides nothing")]
    [InlineData(UnixFileMode.UserRead | UnixFileMode.UserWrite)]
    [InlineData(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.OtherRead | UnixFileMode.OtherExecute)]
    public void AFileThisUserCannotRun_IsPassedOver(UnixFileMode mode)
    {
        Skip.If(Environment.IsPrivilegedProcess, "root can run any file with an execute bit");
        var ahead = Directory.CreateDirectory(Path.Combine(_scratch, "ahead")).FullName;
        Script(ahead, "git");
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(Path.Combine(ahead, "git"), mode);
        Script(_installed, "git");
        Environment.SetEnvironmentVariable("PATH", $"{ahead}:{_installed}:{_path}");

        Start("git");

        Assert.True(Ran(_installed), "the git further down PATH did not run");
    }

    [SkippableTheory]
    [Feature("dydo"), IntegrationTest(typeof(InstalledProgram)), Edge("a name that holds a folder leads out of PATH, and is not looked for")]
    [Trait("Job", "edge: DYD-4248 2 only a bare name is looked for")]
    [InlineData("../current/git")]
    [InlineData("/")]
    [InlineData("..")]
    [InlineData("")]
    public void ANameThatIsNotBare_IsNotLookedFor(string name)
    {
        Script(_current, "git");

        Assert.Null(InstalledProgram.Find(name.Length == 1 ? Path.Combine(_current, "git") : name, _installed));
    }

    [SkippableFact]
    [Feature("dydo"), IntegrationTest(typeof(InstalledProgram)), Contract("a runner that is the project's own file, named without ./, is told how to write it")]
    [Trait("Job", "contract: DYD-4249 1 the error names the way to run the project's own file")]
    public void ABareRunnerInTheProject_IsToldToWriteAPath()
    {
        Script(_current, "runner");
        Environment.SetEnvironmentVariable("PATH", Nowhere);

        Assert.EndsWith(": no runner on PATH; to run the project's own file, write ./runner", Start("runner").TrimEnd(), StringComparison.Ordinal);
    }

    public static TheoryData<string, string> EntriesThatAreNoProgram
    {
        get
        {
            var entries = new TheoryData<string, string>();
            foreach (var program in new[] { "git", "gh", "archive's gh", "dytest", "runner", "opener" })
                foreach (var entry in new[] { "a broken link", "a link to itself", "a folder" })
                    entries.Add(program, entry);
            return entries;
        }
    }

    // A tool that was removed leaves such links behind. One of them made the guard fail, and a guard that fails allows the call.
    [SkippableTheory]
    [Feature("dydo"), IntegrationTest(typeof(InstalledProgram)), Trap("a broken link ahead on PATH made the lookup throw, and the guard let a call through that it denies")]
    [Trait("Job", "trap: DYD-4234 K1 a broken link on PATH is passed over")]
    [MemberData(nameof(EntriesThatAreNoProgram))]
    public void AnEntryThatIsNoProgram_IsPassedOver(string program, string entry)
    {
        var name = FileOf(program);
        var ahead = Directory.CreateDirectory(Path.Combine(_scratch, "ahead")).FullName;
        Script(_installed, name);
        if (entry == "a folder")
            Directory.CreateDirectory(Path.Combine(ahead, name));
        else
            File.CreateSymbolicLink(Path.Combine(ahead, name), Path.Combine(ahead, entry == "a broken link" ? "gone" : name));
        Environment.SetEnvironmentVariable("PATH", $"{ahead}:{_installed}:{_path}");

        Start(program);

        Assert.True(Ran(_installed), "the installed program did not run");
    }

    [SkippableFact]
    [Feature("dydo"), IntegrationTest(typeof(InstalledProgram)), Trap("a broken link alone on PATH made the lookup throw")]
    [Trait("Job", "trap: DYD-4234 K1 a broken link alone on PATH is reported, not thrown")]
    public void ABrokenLinkAlone_IsNotInstalled()
    {
        Script(_installed, "unused");
        foreach (var name in new[] { "git", "gh", "dytest" })
            File.CreateSymbolicLink(Path.Combine(_installed, name), Path.Combine(_scratch, "gone"));
        Environment.SetEnvironmentVariable("PATH", _installed);

        Assert.Contains("git could not start: ", Start("git"), StringComparison.Ordinal);
        Assert.Contains("gh could not start: ", Start("gh"), StringComparison.Ordinal);
        Assert.Contains("DYTEST is not installed", Start("dytest"), StringComparison.Ordinal);
    }
}

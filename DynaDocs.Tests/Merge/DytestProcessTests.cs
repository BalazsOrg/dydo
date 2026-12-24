namespace DynaDocs.Tests.Merge;

using DynaDocs.Services.Merge;
using Dytest.TestTags;

/// <summary>How <c>dydo merge</c> runs the installed <c>dytest</c>, with a stand-in on PATH. Linux only, as DYTEST is.</summary>
[Collection("Integration")]
public sealed class DytestProcessTests : IDisposable
{
    private const string StandIn = "#!/bin/sh\npwd\nprintf 'arg:%s\\n' \"$@\"\nprintf 'git-dir:%s\\n' \"$GIT_DIR\"\necho 'a complaint' >&2\nexit 4\n";

    private readonly string _folder = Directory.CreateTempSubdirectory("dydo-dytest-").FullName;
    private readonly Dictionary<string, string?> _saved = new() { ["PATH"] = Environment.GetEnvironmentVariable("PATH"), ["GIT_DIR"] = Environment.GetEnvironmentVariable("GIT_DIR") };

    public void Dispose()
    {
        foreach (var (name, value) in _saved)
            Environment.SetEnvironmentVariable(name, value);
        Directory.Delete(_folder, true);
    }

    [SkippableFact]
    [Feature("dydo.merge"), IntegrationTest(typeof(DytestProcess)), Contract("dytest runs in the checkout with the arguments as given, away from an inherited git folder, and its whole answer comes back")]
    [Trait("Job", "contract: DYD-3496, decision of 24 December (dydo merge asks the installed dytest in the checkout)")]
    public void Dytest_RunsInTheCheckout_AndItsAnswerComesBack()
    {
        if (!OperatingSystem.IsLinux())
            throw new SkipException("DYTEST is Linux-only (DYD-3245).");
        var dytest = Path.Combine(_folder, "dytest");
        File.WriteAllText(dytest, StandIn);
        File.SetUnixFileMode(dytest, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Environment.SetEnvironmentVariable("PATH", _folder + ":" + _saved["PATH"]);
        Environment.SetEnvironmentVariable("GIT_DIR", "/nowhere");

        var reply = DytestProcess.Run(_folder, ["gate", "a b"]);

        Assert.Equal(new DytestReply(4, $"{_folder}\narg:gate\narg:a b\ngit-dir:\n", "a complaint"), reply);
    }

    [SkippableFact]
    [Feature("dydo.merge"), IntegrationTest(typeof(DytestProcess)), Contract("without dytest on PATH there is no answer")]
    [Trait("Job", "contract: DYD-3496, decision of 24 December (dytest that is not installed is told apart from one that fails)")]
    public void WithoutDytestOnPath_ThereIsNoAnswer()
    {
        if (!OperatingSystem.IsLinux())
            throw new SkipException("DYTEST is Linux-only (DYD-3245).");
        Environment.SetEnvironmentVariable("PATH", _folder);

        Assert.Null(DytestProcess.Run(_folder, ["gate"]));
    }

    [SkippableFact]
    [Feature("dydo.merge"), IntegrationTest(typeof(DytestProcess)), Edge("a dytest that cannot start is a failed answer, not a missing install")]
    [Trait("Job", "edge: DYD-3496, decision of 24 December (dytest that cannot start is a tool error)")]
    public void ADytestThatCannotStart_IsAFailedAnswer()
    {
        if (!OperatingSystem.IsLinux())
            throw new SkipException("DYTEST is Linux-only (DYD-3245).");
        var dytest = Path.Combine(_folder, "dytest");
        File.WriteAllText(dytest, "not a program\n");
        File.SetUnixFileMode(dytest, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        Environment.SetEnvironmentVariable("PATH", _folder);

        var reply = DytestProcess.Run(_folder, ["gate"]);

        Assert.Equal(-1, reply!.ExitCode);
        Assert.StartsWith("dytest could not start: ", reply.Error, StringComparison.Ordinal);
    }

    [SkippableFact]
    [Feature("dydo.merge"), IntegrationTest(typeof(DytestProcess)), Edge("a child that outlives dytest and holds its output open does not hold the merge")]
    [Trait("Job", "edge: DYD-4232 (dytest has a time limit, its pipes included)")]
    public void ADytestThatDoesNotLetGo_IsAFailedAnswer_AfterTheLimit()
    {
        if (!OperatingSystem.IsLinux())
            throw new SkipException("DYTEST is Linux-only (DYD-3245).");
        var dytest = Path.Combine(_folder, "dytest");
        File.WriteAllText(dytest, "#!/bin/sh\nsleep 5 &\necho answered\n");
        File.SetUnixFileMode(dytest, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        Environment.SetEnvironmentVariable("PATH", _folder + ":" + _saved["PATH"]);

        var reply = DytestProcess.Run(_folder, ["gate"], TimeSpan.FromSeconds(1));

        Assert.Equal(new DytestReply(-1, "", "dytest gave no whole answer within 1 seconds"), reply);
    }
}

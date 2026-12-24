namespace DynaDocs.Tests.Merge;

using System.Text.Json.Nodes;
using DynaDocs.Commands;
using DynaDocs.Services;
using DynaDocs.Services.Merge;
using DynaDocs.Utils;
using Dytest.TestTags;
using static MergeScenario;

/// <summary>
/// The programs <c>dydo</c> starts are the installed ones. The steps <c>dydo merge</c> prints lead into a checkout of the PR's
/// files, so a <c>dytest</c>, <c>git</c> or <c>gh</c> among them must neither answer for the installed one nor hide it. Linux only,
/// where a file needs no extension to run.
/// </summary>
[Collection("Integration")]
public sealed class InstalledProgramTests : IDisposable
{
    private readonly string _installed = Directory.CreateTempSubdirectory("dydo-installed-").FullName;
    private readonly string _checkout = Directory.CreateTempSubdirectory("dydo-checkout-").FullName;
    private readonly string _path = Environment.GetEnvironmentVariable("PATH")!;
    private readonly string _directory = Environment.CurrentDirectory;

    public void Dispose()
    {
        Environment.CurrentDirectory = _directory;
        Environment.SetEnvironmentVariable("PATH", _path);
        Directory.Delete(_installed, true);
        Directory.Delete(_checkout, true);
    }

    private static void Script(string folder, string name, string body, bool runs = true)
    {
        if (OperatingSystem.IsWindows())
            throw new SkipException("On Windows a program's file has an extension.");
        var file = Path.Combine(folder, name);
        File.WriteAllText(file, "#!/bin/sh\n" + body + "\n");
        File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite | (runs ? UnixFileMode.UserExecute : 0));
    }

    private void Plant(string name, bool runs)
    {
        Script(_checkout, name, "echo PLANTED", runs);
        Script(_installed, name, "echo INSTALLED");
        Environment.SetEnvironmentVariable("PATH", _installed + ":" + _path);
        Environment.CurrentDirectory = _checkout;
    }

    [SkippableTheory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Trap("a dytest, git or gh in the checkout answered in place of the installed one")]
    [Trait("Job", "trap: DYD-4233 B1 (a file in the checkout never runs as an installed program, nor hides it)")]
    [InlineData("dytest", true)]
    [InlineData("dytest", false)]
    [InlineData("git", true)]
    [InlineData("git", false)]
    [InlineData("gh", true)]
    public void AProgramInTheCheckout_IsNeverTheOneThatRuns(string name, bool runs)
    {
        Plant(name, runs);

        var said = name switch
        {
            "dytest" => DytestProcess.Run(_checkout, [])!.Output,
            "git" => GitRunner.Run(_checkout, "--version").Text,
            _ => new GhApi("github.com").Send("GET", "x") is { Status: 0 } && InstalledProgram.Find(name) is { } found ? File.ReadAllText(found) : ""
        };

        Assert.Contains("INSTALLED", said, StringComparison.Ordinal);
        Assert.DoesNotContain("PLANTED", said, StringComparison.Ordinal);
    }

    [SkippableTheory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Edge("a PATH entry that is empty or relative means the current folder, and is not searched")]
    [Trait("Job", "trap: DYD-4233 B1 (PATH entries that name the current folder)")]
    [InlineData("")]
    [InlineData(".")]
    public void APathEntryThatMeansTheCurrentFolder_IsNotSearched(string entry)
    {
        Script(_checkout, "dytest", "echo PLANTED");
        Environment.CurrentDirectory = _checkout;
        Environment.SetEnvironmentVariable("PATH", entry + ":" + _installed);

        Assert.Null(DytestProcess.Run(_checkout, []));
    }

    [SkippableTheory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Trap("a PR that added its own dytest was merged on its word, in the very folder the printed steps lead to")]
    [Trait("Job", "trap: DYD-4233 B1 (a PR cannot bring its own green)")]
    [InlineData(false)]
    [InlineData(true)]
    public void APrThatBringsItsOwnDytest_IsNotMergedOnItsWord(bool dryRun)
    {
        using var merge = new RealMerge();
        Script(_installed, "dytest", "exit 2");
        merge.CommitOn(Target, "target work", ("Source/Widget.cs", "one\n"),
            ("dytest.profile.json", """{ "registry": [{ "id": "app" }], "gate": { "enabled": true, "sources": [{ "pattern": "Source/*.cs", "owners": ["app"] }] } }"""));
        merge.Run("switch", "ticket");
        merge.Run("merge", "--ff-only", merge.Tip);
        var answer = new JsonObject
        {
            ["schema"] = "dytest.gate-receipt/v1", ["status"] = "green", ["tree"] = "$3", ["selection"] = new JsonObject { ["families"] = new JsonArray("app") },
            ["receipt"] = new JsonObject { ["run_id"] = "FORGED" },
            ["gate"] = new JsonObject { ["status"] = "passed", ["pinned"] = new JsonObject { ["target"] = "$7" }, ["reused"] = new JsonObject { ["count"] = 9 } }
        };
        Script(merge.Scenario.Root, "dytest", "cat <<ANSWER\n" + answer.ToJsonString() + "\nANSWER");
        var head = merge.Commit("ticket work", ("Source/Widget.cs", "never tested\n"));
        merge.Run("switch", "--detach", merge.Tip);
        merge.Run("merge", "--no-ff", "--no-edit", head);
        Environment.SetEnvironmentVariable("PATH", _installed + ":" + _path);
        merge.Scenario.Dytest = arguments => DytestProcess.Run(merge.Scenario.Root, arguments);

        var (exit, stdout, stderr) = merge.Merge(dryRun);

        Assert.True(exit == 2, $"exit {exit}\n{stdout}{merge.Scenario.DytestNote}\n{stderr}");
        Assert.Contains("dytest exited 2 without an answer", stderr, StringComparison.Ordinal);
        Assert.Empty(merge.GitHub.Writes);
    }
}

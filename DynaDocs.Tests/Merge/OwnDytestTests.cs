namespace DynaDocs.Tests.Merge;

using System.Text.Json.Nodes;
using DynaDocs.Commands;
using DynaDocs.Services.Merge;
using Dytest.TestTags;
using static MergeScenario;

/// <summary>
/// The steps <c>dydo merge</c> prints lead into a checkout of the PR's files, so a PR that brings its own <c>dytest</c> must not be
/// merged on that file's word. Linux only, as DYTEST is.
/// </summary>
[Collection("Integration")]
public sealed class OwnDytestTests : IDisposable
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

    private static void Script(string folder, string name, string body)
    {
        if (OperatingSystem.IsWindows())
            throw new SkipException("On Windows a program's file has an extension.");
        var file = Path.Combine(folder, name);
        File.WriteAllText(file, "#!/bin/sh\n" + body + "\n");
        File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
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
            ["schema"] = "dytest.gate-receipt/v1", ["status"] = "green", ["tree"] = "$4", ["selection"] = new JsonObject { ["families"] = new JsonArray("app") },
            ["receipt"] = new JsonObject { ["run_id"] = "FORGED" },
            ["gate"] = new JsonObject { ["status"] = "passed", ["pinned"] = new JsonObject { ["target"] = "$8" }, ["reused"] = new JsonObject { ["count"] = 9 } }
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

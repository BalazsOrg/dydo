namespace DynaDocs.Tests.EndToEnd;

using System.Text.Json.Nodes;
using Dytest.TestTags;

[Collection("EndToEnd")]
public sealed class SetupProcessTests : IDisposable
{
    private readonly EndToEndProject _project;

    public SetupProcessTests(EndToEndFixture fixture) =>
        _project = new EndToEndProject(fixture, "dydo-e2e-setup-", shell: "dydo-test-no-shell");

    public void Dispose() => _project.Dispose();

    private (int ExitCode, string Stdout, string Stderr) Run(params string[] arguments) => _project.Run("", arguments);

    private static void AssertExit(int expected, (int ExitCode, string Stdout, string Stderr) result, string step) =>
        Assert.True(result.ExitCode == expected, $"{step}: exit {result.ExitCode}, expected {expected}\n{result.Stdout}\n{result.Stderr}");

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Contract("getting-started.md steps 1-2: a fresh dydo init claude records the release dydo version prints, wires the committed guard, and validates clean")]
    [Trait("Job", "contract: getting-started.md steps 1-2: a fresh dydo init claude records the release dydo version prints, wires the committed guard, and validates clean")]
    public void FreshInstall_InitsValidatesAndRecordsTheRelease()
    {
        var version = Run("version");
        AssertExit(0, version, "dydo version");
        var release = System.Text.RegularExpressions.Regex.Match(version.Stdout, @"\d+\.\d+\.\d+(?:-[0-9A-Za-z.]+)?").Value;

        AssertExit(0, Run("init", "claude"), "dydo init claude");
        var validate = Run("validate");

        AssertExit(0, validate, "dydo validate");
        Assert.DoesNotContain("Warnings", validate.Stderr);
        var config = JsonNode.Parse(File.ReadAllText(Path.Combine(_project.Folder, "dydo.json")))!;
        Assert.Equal(release, (string?)config["dydoVersion"]);
        Assert.True(File.Exists(Path.Combine(_project.Folder, ".claude", "settings.json")), "no committed Claude settings");
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Edge("the built CLI starts, prints dydo and exits 0 for root and subcommand --help")]
    [InlineData("--help")]
    [InlineData("init", "--help")]
    [InlineData("adopt", "--help")]
    [InlineData("check", "--help")]
    [InlineData("guard", "--help")]
    [InlineData("fix", "--help")]
    [InlineData("index", "--help")]
    [InlineData("graph", "--help")]
    [Trait("Job", "edge: the built CLI starts, prints dydo and exits 0 for root and subcommand --help")]
    public void Help_StartsAndExitsZero(params string[] arguments)
    {
        var result = Run(arguments);

        AssertExit(0, result, "dydo " + string.Join(' ', arguments));
        Assert.Contains("dydo", result.Stdout);
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-utilities.md Exit Codes: validation errors exit 1, a tool error exits 2, through the process")]
    [Trait("Job", "contract: dydo-commands-utilities.md Exit Codes: validation errors exit 1, a tool error exits 2, through the process")]
    public void ExitCodes_ReachTheShell()
    {
        AssertExit(0, Run("init", "none"), "dydo init none");
        var path = Path.Combine(_project.Folder, "dydo.json");
        var config = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        config["nudges"] = new JsonArray(new JsonObject { ["pattern"] = "x", ["message"] = "m", ["severity"] = "loud" });
        File.WriteAllText(path, config.ToJsonString());

        AssertExit(1, Run("validate"), "dydo validate with a bad nudge");
        AssertExit(2, Run("adopt", "latest"), "dydo adopt latest");
        var reinit = Run("init", "none");
        Assert.True(reinit.ExitCode != 0, $"dydo init on an initialized project: exit 0\n{reinit.Stdout}\n{reinit.Stderr}");
    }
}

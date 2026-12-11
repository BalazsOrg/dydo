namespace DynaDocs.Tests.Integration;

using System.Globalization;
using System.Text.Json.Nodes;

/// <summary>
/// <c>dydo guard lift</c> answered by the daemon on the real clock: the twins of the
/// <c>GuardLiftCommandTests</c> cases whose answer reads a fixed clock, which stay in process
/// (<see cref="GuardDaemonSeam"/>). Each window is bracketed by the times read before and after the call.
/// </summary>
[Collection("Integration")]
public sealed class GuardDaemonLiftTests : GuardDaemonTestBase
{
    [Theory]
    [Trait("Job", "contract: DYD-2255 items 1 and 5 through the daemon, twin of PathLift_AppendsOneRecordLine: one record line with the normalised path, the lift time, an expiry 30 minutes later and the cwd")]
    [InlineData("dydo.json")]
    [InlineData("./src/../dydo.json")]
    [InlineData("{T}/dydo.json")]
    public async Task Lift_ThroughTheDaemon_RecordsItsNormalisedPathAndWindow(string path)
    {
        var daemon = Serve(NewEndpointDirectory());
        await InitRepoAsync();
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);

        (await daemon.GuardAsync("", "lift", "30", path.Replace("{T}", TestDir))).AssertSuccess();

        var after = DateTimeOffset.UtcNow.AddSeconds(1);
        var entry = JsonNode.Parse(Assert.Single(File.ReadAllLines(Record)))!;
        var lifted = DateTimeOffset.Parse((string)entry["lifted"]!, CultureInfo.InvariantCulture);
        Assert.Equal("dydo.json", (string?)entry["path"]);
        Assert.False((bool)entry["whole"]!);
        Assert.Equal(TestDir, (string?)entry["cwd"]);
        Assert.InRange(lifted, before, after);
        Assert.Equal(TimeSpan.FromMinutes(30), DateTimeOffset.Parse((string)entry["expires"]!, CultureInfo.InvariantCulture) - lifted);
    }

    [Fact]
    [Trait("Job", "contract: DYD-2255 item 8 through the daemon, twin of PathLift_PrintsWhatOpensUntilWhenAndItsScope: the command prints the open path, its window in local time and UTC, and that the lift covers every worktree")]
    public async Task Lift_ThroughTheDaemon_PrintsWhatOpensUntilWhenAndItsScope()
    {
        var daemon = Serve(NewEndpointDirectory());
        await InitRepoAsync();

        var result = await daemon.GuardAsync("", "lift", "30", "dydo.json");

        result.AssertSuccess();
        var expires = DateTimeOffset.Parse((string)JsonNode.Parse(Assert.Single(File.ReadAllLines(Record)))!["expires"]!, CultureInfo.InvariantCulture);
        result.AssertStdoutContains("Open: dydo.json");
        result.AssertStdoutContains($" local, {expires.UtcDateTime:yyyy-MM-dd HH:mm:ss} UTC");
        result.AssertStdoutContains("every worktree of this repository");
        result.AssertStdoutContains("Off-limits paths stay closed");
    }

    [Fact]
    [Trait("Job", "contract: DR 075 §10 and DYD-2255 item 2 through the daemon, twin of PathLiftOutsideTheTier_AnswersTheLiftQuery: a path lift alone answers for its path, relative or absolute, until it expires, and for no other path")]
    public async Task PathLift_ThroughTheDaemon_AnswersForItsPathOnly()
    {
        var daemon = Serve(NewEndpointDirectory());
        await InitRepoAsync();
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);

        var result = await daemon.GuardAsync("", "lift", "30", "src/.eslintrc.json");

        var after = DateTimeOffset.UtcNow.AddSeconds(1);
        result.AssertSuccess();
        result.AssertStdoutContains("not in the protected tier");
        Assert.True(Lift().IsLifted("src/.eslintrc.json", before.AddMinutes(29)));
        Assert.True(Lift().IsLifted(Path.Combine(TestDir, "src", ".eslintrc.json"), before.AddMinutes(29)));
        Assert.False(Lift().IsLifted("src/.eslintrc.json", after.AddMinutes(30)), "the lift outlived its 30 minutes");
        Assert.False(Lift().IsLifted("src/other.json", before.AddMinutes(1)), "a path lift opened another path");
        Assert.False(Lift().IsLifted("eslint.config.js", before.AddMinutes(1)), "a path lift opened another path");
    }

    [Fact]
    [Trait("Job", "edge through the daemon, twin of PathLiftLeavingTheProject_AnswersForItsAbsolutePath: a lift path that leaves the project through '..' is kept absolute, named from a subfolder")]
    public async Task PathLiftLeavingTheProject_ThroughTheDaemon_AnswersForItsAbsolutePath()
    {
        var daemon = Serve(NewEndpointDirectory());
        await InitRepoAsync();
        Directory.CreateDirectory(Path.Combine(TestDir, "src"));
        Environment.CurrentDirectory = Path.Combine(TestDir, "src");
        var outside = Path.Combine(Path.GetDirectoryName(TestDir)!, Path.GetFileName(TestDir) + "-lint.json");
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);

        (await daemon.GuardAsync("", "lift", "30", "../" + Path.GetFileName(outside))).AssertSuccess();

        Assert.True(Lift().IsLifted(outside, before.AddMinutes(1)));
        Assert.False(Lift().IsLifted(Path.GetFileName(outside), before.AddMinutes(1)));
    }

    [Fact]
    [Trait("Job", "contract: DR 075 §9-10 and DYD-2255 item 2 through the daemon, twin of WholeLift_AnswersTheLiftQueryForAnyPath and LiftQuery_NeverOpensOffLimits: a whole lift answers for any path, never an off-limits one")]
    public async Task WholeLift_ThroughTheDaemon_AnswersForAnyPathButOffLimits()
    {
        var daemon = Serve(NewEndpointDirectory());
        await InitRepoAsync();
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);

        (await daemon.GuardAsync("", "lift", "30")).AssertSuccess();

        Assert.True(Lift().IsLifted("eslint.config.js", before.AddMinutes(1)));
        Assert.False(Lift().IsLifted(".env", before.AddMinutes(1)), "a whole lift opened an off-limits path");
    }
}

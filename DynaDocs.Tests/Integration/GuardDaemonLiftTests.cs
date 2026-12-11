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
    [Fact]
    [Trait("Job", "contract: DYD-2255 items 1, 5 and 8 through the daemon, twin of PathLift_AppendsOneRecordLine and PathLift_PrintsWhatOpensUntilWhenAndItsScope: one record line with the path, the lift time, an expiry 30 minutes later and the cwd, and the window printed in local time and UTC")]
    public async Task Lift_ThroughTheDaemon_RecordsItsWindowAndPrintsIt()
    {
        var daemon = Serve(NewEndpointDirectory());
        await InitRepoAsync();
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);

        var result = await daemon.GuardAsync("", "lift", "30", "dydo.json");

        var after = DateTimeOffset.UtcNow.AddSeconds(1);
        result.AssertSuccess();
        var entry = JsonNode.Parse(Assert.Single(File.ReadAllLines(Record)))!;
        var lifted = DateTimeOffset.Parse((string)entry["lifted"]!, CultureInfo.InvariantCulture);
        var expires = DateTimeOffset.Parse((string)entry["expires"]!, CultureInfo.InvariantCulture);
        Assert.Equal("dydo.json", (string?)entry["path"]);
        Assert.False((bool)entry["whole"]!);
        Assert.Equal(TestDir, (string?)entry["cwd"]);
        Assert.InRange(lifted, before, after);
        Assert.Equal(TimeSpan.FromMinutes(30), expires - lifted);
        result.AssertStdoutContains("Open: dydo.json");
        result.AssertStdoutContains($" local, {expires.UtcDateTime:yyyy-MM-dd HH:mm:ss} UTC");
        result.AssertStdoutContains("every worktree of this repository");
        result.AssertStdoutContains("Off-limits paths stay closed");
    }

    [Fact]
    [Trait("Job", "contract: DR 075 §9-10 and DYD-2255 through the daemon, twin of the lift-query cases: a path lift answers for its path, relative or absolute, until it expires; a whole lift answers for any path, never an off-limits one")]
    public async Task Lift_ThroughTheDaemon_AnswersTheLiftQuery()
    {
        var daemon = Serve(NewEndpointDirectory());
        await InitRepoAsync();
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);

        (await daemon.GuardAsync("", "lift", "30", "src/.eslintrc.json")).AssertSuccess();
        (await daemon.GuardAsync("", "lift", "30")).AssertSuccess();

        var after = DateTimeOffset.UtcNow.AddSeconds(1);
        Assert.True(Lift().IsLifted("src/.eslintrc.json", before.AddMinutes(29)));
        Assert.True(Lift().IsLifted(Path.Combine(TestDir, "src", ".eslintrc.json"), before.AddMinutes(29)));
        Assert.True(Lift().IsLifted("eslint.config.js", before.AddMinutes(1)), "the whole lift holds");
        Assert.False(Lift().IsLifted(".env", before.AddMinutes(1)), "a lift opened an off-limits path");
        Assert.False(Lift().IsLifted("src/.eslintrc.json", after.AddMinutes(30)), "the lift outlived its 30 minutes");
    }
}

namespace DynaDocs.Tests.Integration.GuardHook;

[Collection("Integration")]
[Trait("Job", "contract: DYD-1512 and guard-system-paths.md, a T3 path and command alone grant no access to off-limits input")]
public sealed class GuardHookT3DeliveryTests : GuardHookCaseBase
{
    [Theory]
    [InlineData("sudo -S -p '' -v < \"{0}\"")]
    [InlineData("cat \"{0}\"")]
    [InlineData("cp \"{0}\" public.txt")]
    [InlineData("rm \"{0}\"")]
    public async Task CommandTextCannotAuthorizeDelivery(string template)
    {
        await InitProjectAsync();
        var command = string.Format(template, DeliveryPath);

        var result = await GuardWithStdinAsync(Hook("Bash", new { command }, codex: true));

        AssertOffLimits(result);
    }

    [Fact]
    public async Task AgentCannotReadDeliveryFile()
    {
        await InitProjectAsync();

        var result = await GuardWithStdinAsync(FileTool("Read", DeliveryPath));

        AssertOffLimits(result);
    }

    private static void AssertOffLimits(CommandResult result)
    {
        Assert.Equal("deny", Decision(result));
        Assert.Contains("**/secrets/**", result.Stderr);
    }

    private string DeliveryPath => Path.Combine(HostScratch, ".t3", "userdata", "secrets", "files", "fixture");
}

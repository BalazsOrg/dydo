namespace DynaDocs.Tests.Commands;

using DynaDocs.Services;
using DynaDocs.Services.GuardClient;
using DynaDocs.Tests.Integration;

/// <summary><c>dydo check</c> on the guard's fallbacks (DR 075 §8, DYD-2424), read from a fallback log of the case's own.</summary>
[Collection("Integration")]
public sealed class CheckGuardFallbackTests : IntegrationTestBase
{
    [Fact]
    [Trait("Job", "contract: DR 075 §8 and DYD-2424 item 6, dydo check reports this project's guard fallbacks since its last check with their most common causes, passes whatever it counts, and resets the count while the log keeps every entry")]
    public async Task Check_CountsThisProjectsFallbacksSinceItsLastCheck_AndPasses()
    {
        (await InitProjectAsync()).AssertSuccess();
        var log = new GuardFallbackLog(new GuardDaemonEndpoint(Path.Combine(TestDir, "endpoint")));
        var users = GuardFallbackReport.Log;
        GuardFallbackReport.Log = log;
        try
        {
            FellBack(log, TestDir, "start-timeout");
            FellBack(log, TestDir, "unserved");
            FellBack(log, TestDir, "start-timeout");
            FellBack(log, Path.Combine(TestDir, "elsewhere"), "reply-timeout");

            var first = await CheckAsync();
            var again = await CheckAsync();
            FellBack(log, TestDir, "lost");
            var next = await CheckAsync();

            Assert.True(first.ExitCode == 0, $"exit {first.ExitCode}, expected 0:\n{first.Stdout}{first.Stderr}");
            Assert.Contains($"Guard fallbacks since the last check: 3 (start-timeout 2, unserved 1). Log: {log.Path}", first.Stdout);
            Assert.True(again.ExitCode == 0, $"exit {again.ExitCode}, expected 0:\n{again.Stdout}{again.Stderr}");
            Assert.DoesNotContain("Guard fallbacks", again.Stdout);
            Assert.Contains($"Guard fallbacks since the last check: 1 (lost 1). Log: {log.Path}", next.Stdout);
            Assert.Equal(5, log.Read().Count);
        }
        finally
        {
            GuardFallbackReport.Log = users;
        }
    }

    private static void FellBack(GuardFallbackLog log, string projectRoot, string cause) =>
        Assert.Null(log.TryAppend(new GuardFallbackEntry(DateTimeOffset.UtcNow, projectRoot, cause, "a case's fallback", ["--host", "claude"])));
}

namespace DynaDocs.Tests;

using Dytest.TestTags;

public sealed class ProcessLivenessTests
{
    [Theory]
    [Feature("dydo.assurance"), UnitTest(needs: "a Linux worker in each process state", notBuilt: "the fixture cannot hold a worker still while it is being reaped"), Trap("a worker being reaped is dead while a sleeping, stopped or running worker is still alive")]
    [InlineData("Z", true)]
    [InlineData("X", true)]
    [InlineData("x", true)]
    [InlineData("S", false)]
    [InlineData("T", false)]
    [InlineData("R", false)]
    [Trait("Job", "trap: DYD-5567, a worker being reaped is dead while a sleeping, stopped or running worker is still alive")]
    public void LinuxWorker_ReportsTerminationDuringReaping(string state, bool terminated)
    {
        var stat = $"42 (sleep) {state} 1 2 3 4 5 6 7 8 9 10 11 12 13 14 15 16 17 18 19";

        Assert.Equal(terminated, ProcessLiveness.HasTerminatedOnLinux(42, _ => stat));
    }
}

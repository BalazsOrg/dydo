namespace DynaDocs.Tests;

public sealed class ProcessLivenessTests
{
    [Theory]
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

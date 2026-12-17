namespace DynaDocs.Tests.Machine;

/// <summary>
/// The area's fixture itself: a test class's setup that throws after the isolation is in force must
/// leave the process as it was, since xUnit disposes no instance whose constructor threw.
/// </summary>
[Collection("Integration")]
public sealed class MachineIsolationTests
{
    private static readonly string[] Watched =
        ["HOME", "SHELL", "BASH_ENV", "XDG_DATA_HOME", "XDG_CONFIG_HOME", "GIT_CONFIG_GLOBAL", "GIT_CONFIG_NOSYSTEM", "GIT_DIR"];

    [Fact]
    [Trait("Job", "trap: DYD-3367 a test class whose own setup threw after the isolation started left HOME, git and shell variables, the working directory and the scratch folder behind for later tests")]
    public void ASetupThatThrows_RestoresTheEnvironmentAndTheDirectory_AndRemovesTheScratch()
    {
        var directory = Environment.CurrentDirectory;
        var before = Watched.ToDictionary(name => name, Environment.GetEnvironmentVariable);
        var machine = new MachineIsolation("dydo-isolation-");

        var thrown = Record.Exception(() => machine.Setup(() =>
        {
            Environment.CurrentDirectory = machine.Folder("project");
            throw new IOException("setup failed");
        }));

        Assert.IsType<IOException>(thrown);
        Assert.Equal(directory, Environment.CurrentDirectory);
        Assert.Equal(before, Watched.ToDictionary(name => name, Environment.GetEnvironmentVariable));
        Assert.False(Directory.Exists(machine.Scratch));
    }
}

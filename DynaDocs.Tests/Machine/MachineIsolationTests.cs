namespace DynaDocs.Tests.Machine;

using DynaDocs.Tests.Integration.GuardHook;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class MachineIsolationTests
{
    private static readonly string[] Watched =
        ["HOME", "SHELL", "BASH_ENV", "XDG_DATA_HOME", "XDG_CONFIG_HOME", "GIT_CONFIG_GLOBAL", "GIT_CONFIG_NOSYSTEM", "GIT_DIR"];

    [Theory]
    [Feature("dydo.cli"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Trap("Git overrides lost mixed-case originals on Windows and must keep distinct Unix variables")]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Job", "trap: DYD-3624 Git overrides lost mixed-case originals on Windows and must keep distinct Unix variables")]
    public void GitOverrides_RestoreInheritedValuesAfterDisposalOrFailedSetup(bool setupFails)
    {
        var root = Path.Combine(FixtureRoot.Path, $"dydo-inherited-{Guid.NewGuid():N}");
        var inherited = new Dictionary<string, string>
        {
            ["Git_Index_File"] = Path.Combine(root, "mixed-index"),
            ["Git_Config_Global"] = Path.Combine(root, "mixed-config"),
        };
        if (!OperatingSystem.IsWindows())
        {
            inherited["GIT_INDEX_FILE"] = Path.Combine(root, "upper-index");
            inherited["GIT_CONFIG_GLOBAL"] = Path.Combine(root, "upper-config");
        }

        var before = Environment.GetEnvironmentVariables().Keys.Cast<string>()
            .Where(name => inherited.Keys.Contains(name, StringComparer.OrdinalIgnoreCase))
            .ToDictionary(name => name, Environment.GetEnvironmentVariable);
        try
        {
            foreach (var name in before.Keys)
                Environment.SetEnvironmentVariable(name, null);
            foreach (var (name, value) in inherited)
                Environment.SetEnvironmentVariable(name, value);

            var machine = new MachineIsolation("dydo-isolation-");
            machine.Setup(() =>
            {
                Assert.Null(Environment.GetEnvironmentVariable("Git_Index_File"));
                Assert.Null(Environment.GetEnvironmentVariable("GIT_INDEX_FILE"));
                Assert.Equal(machine.GlobalConfig, Environment.GetEnvironmentVariable("GIT_CONFIG_GLOBAL"));
                if (!OperatingSystem.IsWindows())
                    Assert.Null(Environment.GetEnvironmentVariable("Git_Config_Global"));
                machine.Set("GIT_INDEX_FILE", Path.Combine(machine.Scratch, "index"));
            });

            if (setupFails)
                Assert.Throws<IOException>(() => machine.Setup(() => throw new IOException("setup failed")));
            else
                machine.Dispose();

            foreach (var (name, value) in inherited)
                Assert.Equal(value, Environment.GetEnvironmentVariable(name));
        }
        finally
        {
            foreach (var name in inherited.Keys)
                Environment.SetEnvironmentVariable(name, null);
            foreach (var (name, value) in before)
                Environment.SetEnvironmentVariable(name, value);
        }
    }

    [Fact]
    [Feature("dydo.cli"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Trap("a test class whose own setup threw after the isolation started left HOME, git and shell variables, the working directory and the scratch folder behind for later tests")]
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

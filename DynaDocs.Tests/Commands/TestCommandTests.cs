namespace DynaDocs.Tests.Commands;

using System.CommandLine;
using DynaDocs.Commands;
using DynaDocs.Utils;
using Dytest.TestTags;

/// <summary>
/// <c>dydo test</c> inside the test process, with a stand-in <c>dytest</c> that writes down its arguments. The process
/// tests beside the built CLI prove what the caller sees; these also reach the code under mutation, which never
/// leaves the test process. Linux only (DYD-3245).
/// </summary>
[Collection("Integration")]
public sealed class TestCommandTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("dydo-test-command-").FullName;
    private readonly string? _path = Environment.GetEnvironmentVariable("PATH");

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("PATH", _path);
        Directory.Delete(_folder, true);
    }

    private string Written => Path.Combine(_folder, "arguments");

    private void Install(string script, UnixFileMode mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute)
    {
        OnlyOnLinux();
        var dytest = Path.Combine(_folder, "dytest");
        File.WriteAllText(dytest, script);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(dytest, mode);
        Environment.SetEnvironmentVariable("PATH", _folder + ":" + _path);
    }

    private static void OnlyOnLinux() => Skip.IfNot(OperatingSystem.IsLinux(), "dydo test is Linux-only (DYD-3245).");

    private static (int Exit, string Stdout, string Stderr) Run(params string[] arguments) =>
        ConsoleCapture.All(() => TestCommand.ExecuteAsync(arguments).GetAwaiter().GetResult());

    [SkippableTheory]
    [Feature("dydo.test"), IntegrationTest(typeof(TestCommand)), Contract("dydo test runs dytest run, and gate and dashboard their own dytest command, with every argument as given")]
    [Trait("Job", "contract: DYD-3245 dydo test hands every argument to dytest")]
    [InlineData(new string[0], "run")]
    [InlineData(new[] { "--feature", "a b" }, "run|--feature|a b")]
    [InlineData(new[] { "gate" }, "gate")]
    [InlineData(new[] { "gate", "--base", "main" }, "gate|--base|main")]
    [InlineData(new[] { "dashboard", "--help" }, "dashboard|--help")]
    [InlineData(new[] { "--feature", "gate" }, "run|--feature|gate")]
    public void EveryArgument_ReachesTheRightDytestCommand(string[] arguments, string expected)
    {
        Install($"#!/bin/sh\nprintf '%s\\n' \"$@\" > '{Written}'\n");

        var (exit, stdout, stderr) = Run(arguments);

        Assert.Equal((0, "", ""), (exit, stdout, stderr));
        Assert.Equal(expected.Split('|'), File.ReadAllLines(Written));
    }

    [SkippableFact]
    [Feature("dydo.test"), IntegrationTest(typeof(TestCommand)), Contract("dydo test waits for dytest and returns its exit code")]
    [Trait("Job", "contract: DYD-3245 dytest's exit code is dydo's")]
    public void DytestsExitCode_IsReturned_AfterItEnds()
    {
        Install($"#!/bin/sh\nsleep 0.2\necho done > '{Written}'\nexit 3\n");

        Assert.Equal(3, Run("gate").Exit);
        Assert.True(File.Exists(Written), "dydo returned before dytest ended");
    }

    [SkippableFact]
    [Feature("dydo.test"), IntegrationTest(typeof(TestCommand)), Contract("without dytest on PATH, dydo test prints one line with the pinned install and exits as a tool error")]
    [Trait("Job", "contract: DYD-3245, DYD-3494 without dytest, one line names the pinned install")]
    public void WithoutDytest_OneLineNamesThePinnedInstall()
    {
        OnlyOnLinux();
        Environment.SetEnvironmentVariable("PATH", _folder);

        var (exit, stdout, stderr) = Run();

        Assert.Equal((ExitCodes.ToolError, ""), (exit, stdout));
        Assert.Equal("dydo test: DYTEST is not installed: no runnable dytest on PATH. Install the pinned v0.2.0 from github.com/BalazsOrg/dytest: "
            + "pipx install --force 'git+https://github.com/BalazsOrg/dytest.git@v0.2.0' (see its docs/install.md).\n", stderr);
    }

    [SkippableFact]
    [Feature("dydo.test"), IntegrationTest(typeof(TestCommand)), Trap("a dytest that cannot start was once reported as a missing installation")]
    [Trait("Job", "trap: DYD-3254 a dytest that cannot start is not a missing one")]
    public void ADytestThatCannotStart_IsAToolErrorOfItsOwn()
    {
        Install("not a program\n");

        var (exit, _, stderr) = Run();

        Assert.Equal(ExitCodes.ToolError, exit);
        Assert.StartsWith("dydo test: ", stderr, StringComparison.Ordinal);
        Assert.DoesNotContain("not installed", stderr, StringComparison.Ordinal);
    }

    [Theory]
    [Feature("dydo.test"), IntegrationTest(typeof(TestCommand)), Edge("only a first word test hands the whole command line to dytest, before dydo parses it")]
    [Trait("Job", "contract: DYD-3245 dydo test skips dydo's own parser, and nothing else does")]
    [InlineData(true, "test")]
    [InlineData(true, "test", "--help")]
    [InlineData(false)]
    [InlineData(false, "check", "test")]
    [InlineData(false, "tests")]
    public void OnlyAFirstWordTest_IsHandedOver(bool handedOver, params string[] commandLine) =>
        Assert.Equal(handedOver, TestCommand.IsInvocation(commandLine));

    [SkippableTheory]
    [Feature("dydo.test"), IntegrationTest(typeof(TestCommand)), Contract("dydo's own command tree knows test, gate and dashboard, and hands their arguments over too")]
    [Trait("Job", "contract: DYD-3245 the registered command forwards as well, unknown options included")]
    [InlineData("test --unknown x", "run|--unknown|x")]
    [InlineData("test gate --base main", "gate|--base|main")]
    [InlineData("test dashboard", "dashboard")]
    public void TheRegisteredCommand_HandsItsArgumentsOver(string commandLine, string expected)
    {
        Install($"#!/bin/sh\nprintf '%s\\n' \"$@\" > '{Written}'\nexit 5\n");

        var (exit, _, stderr) = ConsoleCapture.All(() => new RootCommand { TestCommand.Create() }.Parse(commandLine).Invoke());

        Assert.True(exit == 5, stderr);
        Assert.Equal(expected.Split('|'), File.ReadAllLines(Written));
    }

    [Fact]
    [Feature("dydo.test"), IntegrationTest(typeof(TestCommand)), Contract("help says which dytest command each form runs")]
    [Trait("Job", "contract: DYD-3245 dydo help names the dytest command behind each form")]
    public void Help_NamesTheDytestCommandBehindEachForm()
    {
        var command = TestCommand.Create();

        Assert.Equal([("test", "dytest run ARGS"), ("gate", "dytest gate ARGS"), ("dashboard", "dytest dashboard ARGS")],
            command.Subcommands.Prepend(command).Select(one => (one.Name, one.Description![one.Description!.IndexOf("dytest ", StringComparison.Ordinal)..])));
    }
}

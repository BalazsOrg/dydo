namespace DynaDocs.Tests.Integration.GuardCli;

using DynaDocs.Commands;
using DynaDocs.Tests.Integration.GuardHook;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class GuardArgumentModeTests : GuardHookCaseBase
{
    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(GuardCommand)), Contract("dydo-commands-guard.md dydo guard, in diagnostic mode exit 0 allows: an ordinary path passes every operation")]
    [Trait("Job", "contract: dydo-commands-guard.md dydo guard, in diagnostic mode exit 0 allows: an ordinary path passes every operation")]
    [InlineData("read")]
    [InlineData("edit")]
    [InlineData("write")]
    [InlineData("delete")]
    public async Task OrdinaryPath_IsAllowed(string action)
    {
        await InitProjectAsync();

        var result = await DiagnoseAsync("--action", action, "--path", "src/file.cs");

        AssertAllowed(result);
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(GuardCommand)), Contract("dydo-commands-guard.md dydo guard, off-limits paths block an operation that names them, reads included; in diagnostic mode a block is exit 2 with BLOCKED: on stderr")]
    [Trait("Job", "contract: dydo-commands-guard.md dydo guard, off-limits paths block an operation that names them, reads included; in diagnostic mode a block is exit 2 with BLOCKED: on stderr")]
    [InlineData("read")]
    [InlineData("edit")]
    [InlineData("write")]
    [InlineData("delete")]
    public async Task OffLimitsPath_IsRefusedForEveryOperation(string action)
    {
        await InitProjectAsync();

        var result = await DiagnoseAsync("--action", action, "--path", ".env");

        AssertRefused(result, OffLimitsRefusal);
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(GuardCommand)), Contract("dydo-commands-guard.md dydo guard and guard-system-paths.md, protected paths are readable by any tool and writable by none: a read exits 0, an edit, write or delete exits 2")]
    [Trait("Job", "contract: dydo-commands-guard.md dydo guard and guard-system-paths.md, protected paths are readable by any tool and writable by none: a read exits 0, an edit, write or delete exits 2")]
    [InlineData("dydo/index.md", "read", 0)]
    [InlineData("dydo/files-off-limits.md", "read", 0)]
    [InlineData("dydo.json", "read", 0)]
    [InlineData("dydo/index.md", "edit", 2)]
    [InlineData("dydo/files-off-limits.md", "write", 2)]
    [InlineData("dydo.json", "delete", 2)]
    [InlineData("dydo.json", "edit", 2)]
    public async Task ProtectedPath_IsReadableAndNeverWritable(string path, string action, int exitCode)
    {
        await InitProjectAsync();

        var result = await DiagnoseAsync("--action", action, "--path", path);

        if (exitCode == 0) AssertAllowed(result);
        else AssertRefused(result, ProtectedRefusal);
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(GuardCommand)), Contract("dydo-commands-guard.md dydo guard, a --command that no path tier, dangerous-command rule, merge route or nudge refuses exits 0, a read of a protected file included")]
    [Trait("Job", "contract: dydo-commands-guard.md dydo guard, a --command that no path tier, dangerous-command rule, merge route or nudge refuses exits 0, a read of a protected file included")]
    [InlineData("git status")]
    [InlineData("dotnet build")]
    [InlineData("cat dydo/index.md")]
    public async Task HarmlessCommandText_IsAllowed(string command)
    {
        await InitProjectAsync();

        AssertAllowed(await DiagnoseAsync("--command", command));
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(GuardCommand)), Contract("dydo-commands-guard.md dydo guard, --command is judged as a shell command, and each rule refuses with exit 2: the path tiers, the dangerous-command rules, the merge routes and the shipped nudges; trap: issue 0302 each of these passed, since a --command carries no tool name and never reached the shell analyzer")]
    [Trait("Job", "contract: dydo-commands-guard.md dydo guard, --command is judged as a shell command, and each rule refuses with exit 2: the path tiers, the dangerous-command rules, the merge routes and the shipped nudges; trap: issue 0302 each of these passed, since a --command carries no tool name and never reached the shell analyzer")]
    [InlineData("cat .env", "off-limits")]
    [InlineData("echo x > dydo.json", "protected")]
    [InlineData("rm dydo/index.md", "protected")]
    [InlineData("git push --force origin feature", "BLOCKED:")]
    [InlineData("gh pr merge 12", "dydo merge")]
    [InlineData("npx dydo check", "BLOCKED:")]
    public async Task CommandText_MeetsTheShellRules(string command, string refusal)
    {
        await InitProjectAsync();

        AssertRefused(await DiagnoseAsync("--command", command), refusal);
    }

    [Fact]
    [Feature("dydo.guard"), IntegrationTest(typeof(GuardCommand)), Contract("dydo-commands-guard.md dydo guard, a call is judged against the project's nudges: a block nudge dydo.json configures refuses its command in diagnostic mode, and a command it does not match passes")]
    [Trait("Job", "contract: dydo-commands-guard.md dydo guard, a call is judged against the project's nudges: a block nudge dydo.json configures refuses its command in diagnostic mode, and a command it does not match passes")]
    public async Task ConfiguredBlockNudge_RefusesItsCommand()
    {
        await InitProjectAsync();
        AddNudges(("\\bmake deploy\\b", "Deploy through the release skill.", "block", null));

        AssertRefused(await DiagnoseAsync("--command", "make deploy"), "Deploy through the release skill.");
        AssertAllowed(await DiagnoseAsync("--command", "make test"));
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(GuardCommand)), Trap("an argument starting with @ was read as a response file and exited 1 instead of getting a verdict")]
    [Trait("Job", "trap: DYD-675 an argument starting with @ was read as a response file and exited 1 instead of getting a verdict")]
    [InlineData(new[] { "--command", "@'\nWrite-Output hi\n'@" }, null)]
    [InlineData(new[] { "--command", "@'\ngit push --force origin main\n'@" }, "BLOCKED:")]
    [InlineData(new[] { "--command", "@nofile" }, null)]
    [InlineData(new[] { "--command", "@nofile; git push --force origin main" }, "BLOCKED:")]
    [InlineData(new[] { "--action", "read", "--path", "@nofile" }, null)]
    [InlineData(new[] { "--action", "@nofile", "--path", ".env" }, "off-limits")]
    public async Task TextStartingWithAt_GetsAVerdict(string[] arguments, string? refusal)
    {
        await InitProjectAsync();

        var result = await DiagnoseAsync(arguments);

        Assert.DoesNotContain("Response file", result.Stderr);
        if (refusal == null) AssertAllowed(result);
        else AssertRefused(result, refusal);
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(GuardCommand)), Trap("an argument naming an existing file after @ had that file's lines spliced into the guard's own arguments")]
    [Trait("Job", "trap: DYD-675 an argument naming an existing file after @ had that file's lines spliced into the guard's own arguments")]
    [InlineData("--command", "\"git push --force origin main\"\n")]
    [InlineData("--command", "--action\nwrite\n--path\n.env\n")]
    [InlineData("--path", "--action\nwrite\n--path\n.env\n")]
    public async Task AtNamingAnExistingFile_IsNeverRead(string option, string fileText)
    {
        await InitProjectAsync();
        WriteFile("response.rsp", fileText);
        var argument = "@" + Path.Combine(TestDir, "response.rsp");

        var result = await DiagnoseAsync(option == "--path" ? ["--action", "read", "--path", argument] : [option, argument]);

        Assert.DoesNotContain("Response file", result.Stderr);
        AssertAllowed(result);
    }

    private Task<CommandResult> DiagnoseAsync(params string[] arguments) => RunAsync(GuardCommand.Create(), arguments);

    private static void AssertAllowed(CommandResult result) =>
        Assert.True(result.ExitCode == 0, $"expected an allow: exit {result.ExitCode}\nstdout: {result.Stdout}\nstderr: {result.Stderr}");

    private static void AssertRefused(CommandResult result, string refusal)
    {
        Assert.True(result.ExitCode == 2, $"expected exit 2: exit {result.ExitCode}\nstdout: {result.Stdout}\nstderr: {result.Stderr}");
        Assert.StartsWith("BLOCKED:", result.Stderr);
        Assert.Contains(refusal, result.Stderr);
    }
}

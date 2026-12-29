namespace DynaDocs.Tests.Integration.GuardCli;

using DynaDocs.Commands;
using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// <c>dydo guard</c>'s diagnostic argument mode, <c>--action</c>, <c>--path</c> and <c>--command</c>
/// (dydo/reference/dydo-commands-guard.md, dydo guard): one call judged against the path tiers, the
/// dangerous-command rules, the merge routes and the project's nudges. Exit 0 allows; exit 2 blocks,
/// with <c>BLOCKED:</c> on stderr and no hook decision on stdout. An argument starting with '@' is
/// text. Each case runs in a fresh <c>dydo init</c> project with scratch homes (<see cref="GuardHookCaseBase"/>).
/// </summary>
[Collection("Integration")]
public sealed class GuardArgumentModeTests : GuardHookCaseBase
{
    [Theory]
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
    [Trait("Job", "contract: dydo-commands-guard.md dydo guard, a --command that no path tier, dangerous-command rule, merge route or nudge refuses exits 0, a read of a protected file included")]
    [InlineData("git status")]
    [InlineData("dotnet build")]
    [InlineData("cat dydo/index.md")]
    public async Task HarmlessCommandText_IsAllowed(string command)
    {
        await InitProjectAsync();

        AssertAllowed(await DiagnoseAsync("--command", command));
    }

    // The diagnostic --command carries no tool name. Issue 0302: without one it never reached the
    // shell analyzer, so every command passed.
    [Theory]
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
    [Trait("Job", "contract: dydo-commands-guard.md dydo guard, a call is judged against the project's nudges: a block nudge dydo.json configures refuses its command in diagnostic mode, and a command it does not match passes")]
    public async Task ConfiguredBlockNudge_RefusesItsCommand()
    {
        await InitProjectAsync();
        AddNudges(("\\bmake deploy\\b", "Deploy through the release skill.", "block", null));

        AssertRefused(await DiagnoseAsync("--command", "make deploy"), "Deploy through the release skill.");
        AssertAllowed(await DiagnoseAsync("--command", "make test"));
    }

    // Read as a response file, '@' text exited 1 ("Response file not found"), which a hook host may
    // read as a non-blocking error, so a refused command would run.
    [Theory]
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

    // Spliced into the arguments, each file turns the call into a refused one: the quoted line into
    // --command "git push --force origin main", the option lines into --action write --path .env. As
    // text, '@' and a path is a harmless word, so an allow proves the file was never opened.
    [Theory]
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

    // The diagnostic contract: exit 0 allows; exit 2 blocks with BLOCKED: on stderr.
    private static void AssertAllowed(CommandResult result) =>
        Assert.True(result.ExitCode == 0, $"expected an allow: exit {result.ExitCode}\nstdout: {result.Stdout}\nstderr: {result.Stderr}");

    private static void AssertRefused(CommandResult result, string refusal)
    {
        Assert.True(result.ExitCode == 2, $"expected exit 2: exit {result.ExitCode}\nstdout: {result.Stdout}\nstderr: {result.Stderr}");
        Assert.StartsWith("BLOCKED:", result.Stderr);
        Assert.Contains(refusal, result.Stderr);
    }
}

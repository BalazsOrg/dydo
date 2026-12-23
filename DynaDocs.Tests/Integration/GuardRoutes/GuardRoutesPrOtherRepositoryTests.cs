namespace DynaDocs.Tests.Integration.GuardRoutes;

using DynaDocs.Tests.Integration.GuardHook;
using static DynaDocs.Tests.Integration.PushedRepository;

/// <summary>
/// A PR in another repository, opened from this project's session (dydo/understand/guard-system-enforcement.md,
/// Also Enforced, the PR-ready check): the project's origin is <c>acme/lc</c>, and <c>other</c> is a separate
/// clone of <c>other/x</c> on its pushed branch <c>feature</c>. Each remote's fetch URL names GitHub and
/// nothing is fetched, so no row reaches the network.
/// </summary>
[Collection("Integration")]
public sealed class GuardRoutesPrOtherRepositoryTests : GuardHookCaseBase
{
    private const string Foreign = "BLOCKED: This PR names another repository";

    private string Other => Path.Combine(TestDir, "other");

    private async Task Repositories()
    {
        await InitProjectAsync("none");
        File.AppendAllText(Path.Combine(TestDir, ".gitignore"), "\n/origin.git/\n/other/\n/other-origin.git/\n");
        Create(TestDir, Path.Combine(TestDir, "origin.git"));
        Git(TestDir, "remote", "set-url", "origin", "https://github.com/acme/lc.git");
        Create(Other, Path.Combine(TestDir, "other-origin.git"));
        Git(Other, "remote", "set-url", "origin", "git@github.com:Other/X.git");
    }

    private Task<CommandResult> Call(string command, bool codex = false) =>
        GuardWithStdinAsync(Hook("Bash", new { command }, cwd: TestDir, codex: codex));

    // The session's own tree is dirty in every row: only the named checkout may decide.
    [Theory]
    [Trait("Job", "trap: DYD-1089 a PR in another repository was refused whatever checkout the call ran in, so an agent that had prepared its branch could not open it")]
    [InlineData("env -C {other} gh pr ready 12 --repo other/x", false)]
    [InlineData("env -C {other} gh pr ready 12 --repo other/x", true)]
    [InlineData("env --chdir={other} gh pr ready feature -R other/x", false)]
    [InlineData("env --chdir '{other}' gh pr new --repo other/x --head feature --fill", false)]
    public async Task AReadyCheckoutOfTheNamedRepository_IsJudgedInsteadOfTheSessions(string command, bool codex)
    {
        await Repositories();
        File.WriteAllText(Path.Combine(TestDir, "wip.txt"), "w\n");
        var call = command.Replace("{other}", Other, StringComparison.Ordinal);

        var ready = await Call(call, codex);
        Assert.True(ready.IsPreToolUseAllowed, $"{call}\n{ready.Stderr}");

        File.WriteAllText(Path.Combine(Other, "wip.txt"), "w\n");
        var dirty = await Call(call, codex);
        Assert.True(Decision(dirty) == "deny", $"{call}\n{dirty.Stderr}");
        Assert.Contains("untracked files: wip.txt", dirty.Stderr);
        Assert.Contains($"Checked: {Other}", dirty.Stderr);
        Assert.DoesNotContain($"Checked: {TestDir}\n", dirty.Stderr);
    }

    [Theory]
    [Trait("Job", "contract: guard-system-enforcement.md only env -C with a full path right before gh, to a checkout whose origin is the named repository, stands in for the session's; any other call on another repository is refused")]
    [InlineData("gh pr ready 12 --repo other/x")]
    [InlineData("env -C {other} gh pr ready 12 --repo other/y")]
    [InlineData("env -C other gh pr ready 12 --repo other/x")]
    [InlineData("env -C {other}/missing gh pr ready 12 --repo other/x")]
    [InlineData("env -C {other}/.git gh pr ready 12 --repo other/x")]
    [InlineData("env -C {other} env -C {project} gh pr ready 12 --repo other/x")]
    [InlineData("env -C {other} GIT_DIR={project}/.git gh pr ready 12 --repo other/x")]
    [InlineData("env -C {other} gh pr ready 12 --repo other/x; gh pr ready 12 --repo other/x")]
    public async Task ACallWhoseCheckoutIsNotCertain_IsRefused(string command)
    {
        await Repositories();
        var call = command.Replace("{other}", Other, StringComparison.Ordinal).Replace("{project}", TestDir, StringComparison.Ordinal);

        var refused = await Call(call);

        Assert.True(Decision(refused) == "deny", $"{call}\n{refused.Stderr}");
        Assert.Contains(Foreign, refused.Stderr);
    }

    [Fact]
    [Trait("Job", "trap: DYD-1089 the refusal's advice, to run the call from the other checkout, could not be followed from a session bound to this one")]
    public async Task TheRefusalsAdvice_Passes()
    {
        await Repositories();
        const string call = "gh pr ready 12 --repo other/x";

        var refused = await Call(call);
        Assert.True(Decision(refused) == "deny", refused.Stderr);
        Assert.Contains("env -C /full/path/to/checkout gh ", refused.Stderr);

        var followed = await Call($"env -C {Other} {call}");
        Assert.True(followed.IsPreToolUseAllowed, followed.Stderr);
    }
}

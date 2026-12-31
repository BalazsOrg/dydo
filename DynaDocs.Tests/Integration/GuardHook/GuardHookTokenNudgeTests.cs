namespace DynaDocs.Tests.Integration.GuardHook;

using System.Text.Json;
using Dytest.TestTags;

[Collection("Integration")]
[Trait("Job", "contract: DYD-342 L1 the edit-time nudge: scope, hysteresis and the one-thing question")]
public sealed class GuardHookTokenNudgeTests : GuardHookCaseBase
{
    private const int Limit = 5000 * 4;

    private Task<CommandResult> AfterWriteAsync(string relative) => GuardWithStdinAsync(
        Hook("Write", new Dictionary<string, string> { ["file_path"] = Path.Combine(TestDir, relative) }, hookEvent: "PostToolUse"),
        "--post-write");

    private static string? Context(CommandResult result)
    {
        Assert.True(result.ExitCode == 0, $"exit {result.ExitCode}, stderr: {result.Stderr}");
        if (result.Stdout.Length == 0)
            return null;
        using var json = JsonDocument.Parse(result.Stdout.Trim());
        return json.RootElement.GetProperty("hookSpecificOutput").GetProperty("additionalContext").GetString();
    }

    private void Grow(string relative, int bytes) => WriteFile(relative, new string('x', bytes));

    [Fact]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("the edit-time nudge: scope, hysteresis and the one-thing question")]
    public async Task AFileCrossingTheLimit_IsAskedWhetherItIsOneThing_Once_ThenAgainAfter1kMoreTokens()
    {
        await InitProjectAsync("none");
        Grow("Services/Engine.cs", Limit);
        Assert.Null(Context(await AfterWriteAsync("Services/Engine.cs")));

        Grow("Services/Engine.cs", Limit + 4);
        var crossed = Context(await AfterWriteAsync("Services/Engine.cs"));
        Assert.NotNull(crossed);
        Assert.Contains("still one thing", crossed);
        Assert.Contains("seams", crossed);
        Assert.Contains("Services/Engine.cs: 5001 tokens, limit 5000", crossed);

        Grow("Services/Engine.cs", Limit + 3996);
        Assert.Null(Context(await AfterWriteAsync("Services/Engine.cs")));

        Grow("Services/Engine.cs", Limit + 4004);
        var grown = Context(await AfterWriteAsync("Services/Engine.cs"));
        Assert.NotNull(grown);
        Assert.Contains("Services/Engine.cs: 6001 tokens", grown);
    }

    [Fact]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("the edit-time nudge: scope, hysteresis and the one-thing question")]
    public async Task AShrinkAndRegrowAroundTheLimit_DoesNotReFire()
    {
        await InitProjectAsync("none");
        Grow("tests/hover.test.mjs", Limit + 400);
        Assert.NotNull(Context(await AfterWriteAsync("tests/hover.test.mjs")));

        Grow("tests/hover.test.mjs", Limit - 800);
        Assert.Null(Context(await AfterWriteAsync("tests/hover.test.mjs")));
        Grow("tests/hover.test.mjs", Limit + 800);
        Assert.Null(Context(await AfterWriteAsync("tests/hover.test.mjs")));
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("the edit-time nudge: scope, hysteresis and the one-thing question")]
    [InlineData("dydo/agents/Adele/notes.md")]
    [InlineData("artifacts/run/log.txt")]
    [InlineData("vendored/lib.js")]
    public async Task ScratchAndIgnoredFiles_GetNoNudge(string relative)
    {
        await InitProjectAsync("none");
        WriteFile("token-limit.ignore", "# Vendored from upstream.\nvendored/lib.js\n");
        Grow(relative, Limit + 4000);

        Assert.Null(Context(await AfterWriteAsync(relative)));
    }
}

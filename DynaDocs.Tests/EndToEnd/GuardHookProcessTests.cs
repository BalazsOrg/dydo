namespace DynaDocs.Tests.EndToEnd;

using System.Text.Json;
using Dytest.TestTags;

[Collection("EndToEnd")]
public sealed class GuardHookProcessTests : IDisposable
{
    private readonly EndToEndProject _project;

    public GuardHookProcessTests(EndToEndFixture fixture)
    {
        _project = new EndToEndProject(fixture, "dydo-e2e-guard-");
        try
        {
            var init = _project.Run("", "init", "none");
            Assert.True(init.ExitCode == 0, $"dydo init exited {init.ExitCode}\n{init.Stdout}\n{init.Stderr}");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose() => _project.Dispose();

    private static string Hook(string tool, string path) =>
        JsonSerializer.Serialize(new
        {
            session_id = "e2e-guard",
            hook_event_name = "PreToolUse",
            tool_name = tool,
            tool_input = new { file_path = path },
        });

    [Fact]
    [Feature("dydo.guard"), EndToEndTest, Contract("guard-system-hook.md exit 0 with empty stdout allows")]
    [Trait("Job", "contract: guard-system-hook.md exit 0 with empty stdout allows")]
    public void AllowedCall_ExitsZeroWithEmptyStdout()
    {
        var result = _project.Run(Hook("Read", "src/app.cs"), "guard", "--host", "claude");

        Assert.True(result.ExitCode == 0 && result.Stdout == "", $"exit {result.ExitCode}\n{result.Stdout}\n{result.Stderr}");
    }

    [Fact]
    [Feature("dydo.guard"), EndToEndTest, Contract("guard-system-hook.md a block is exit 0 with one deny decision on stdout")]
    [Trait("Job", "contract: guard-system-hook.md a block is exit 0 with one deny decision on stdout")]
    public void RefusedCall_ExitsZeroWithOneDenyDecision()
    {
        var result = _project.Run(Hook("Edit", "dydo/index.md"), "guard");

        Assert.Equal(0, result.ExitCode);
        using var json = JsonDocument.Parse(result.Stdout);
        var output = json.RootElement.GetProperty("hookSpecificOutput");
        Assert.Equal("deny", output.GetProperty("permissionDecision").GetString());
        Assert.StartsWith("BLOCKED: Path is protected", output.GetProperty("permissionDecisionReason").GetString());
    }

    [Fact]
    [Feature("dydo.guard"), EndToEndTest, Trap("a PowerShell here-string @'...'@ argument was read as a response file")]
    [Trait("Job", "trap: DYD-675 a PowerShell here-string @'...'@ argument was read as a response file")]
    public void HereStringArgument_IsTextAndGetsAVerdict()
    {
        var result = _project.Run("", "guard", "--command", "@'\ngit push --force origin main\n'@");

        Assert.DoesNotContain("Response file", result.Stderr);
        Assert.Equal(2, result.ExitCode);
        Assert.Contains("Force push", result.Stderr);
    }
}

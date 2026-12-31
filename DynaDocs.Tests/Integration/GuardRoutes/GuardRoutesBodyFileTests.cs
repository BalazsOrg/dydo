namespace DynaDocs.Tests.Integration.GuardRoutes;

using System.Text.Json;
using DynaDocs.Tests.Integration.GuardHook;
using static DynaDocs.Tests.Integration.PushedRepository;

/// <summary>
/// The review-block nudge and its body file at the hook (dydo/understand/guard-system-nudges.md, the
/// review-block nudge; behaviours R22-R29 of dydo/project/reviews/dyd-1741-guard-routes-rebuild.md).
/// Every row builds its own checkout: committed on <c>feature</c> and pushed to a local bare remote,
/// with the body files under the ignored <c>dydo/agents/</c>. The tree is ready, so the PR-ready check
/// passes every call and the nudge alone decides the row. Off Windows a Codex shell call runs in the
/// user's <c>SHELL</c>, which <see cref="HostIsolation"/> pins to bash.
/// </summary>
[Collection("Integration")]
public sealed partial class GuardRoutesBodyFileTests : GuardHookCaseBase
{
    public enum Outcome
    {
        /// <summary>The first try passes.</summary>
        Allowed,
        /// <summary>The first try meets the review-block warning, with no error; the identical retry passes.</summary>
        Warned,
        /// <summary>Both tries meet the review-block message: a block.</summary>
        Refused,
    }

    // The spec's message for the shipped nudge, as guard-system-nudges.md and init ship it.
    private const string NoReviewBlock = "BLOCKED: This PR carries no review block.";

    private const string ReviewedBody = "DYD-1\n\n## Independent review\n\nPASS - rubric/type: code\n";
    private const string PlainBody = "DYD-1\n\n## Summary\n";

    // The two review-block patterns: the one init ships, and the one dydo.json copies held before DYD-736.
    private const string CurrentPattern = DynaDocs.Services.ConfigFactory.ReviewBlockPattern;
    private const string OlderPattern = @"(?:^|[;&|]\s*)gh\s+pr\s+create\b(?![\s\S]*Independent review)";

    private const int Cap = 256 * 1024;

    // The lanes that read a line as bash. Codex's Bash tool reads bash only off Windows; on Windows
    // Codex runs PowerShell, so its bash-only rows exist off Windows alone.
    private static readonly string[] BashReadLanes = OperatingSystem.IsWindows() ? ["bash", "worker"] : ["bash", "worker", "codex-bash"];

    private string Agents => Path.Combine(TestDir, "dydo", "agents");

    // ---- Fixture ----

    /// <summary>
    /// dydo init, then the project committed on feature and pushed to origin.git beside it, and the
    /// body files the rows name under dydo/agents/, which the checkout ignores. Every name an
    /// expansion or a link could reach instead holds a reviewed body, so reading it would clear the call.
    /// </summary>
    private async Task Checkout()
    {
        await InitProjectAsync("none");
        File.AppendAllText(Path.Combine(TestDir, ".gitignore"), "\n/origin.git/\n/nested/\n");
        Create(TestDir, Path.Combine(TestDir, "origin.git"));

        Directory.CreateDirectory(Path.Combine(Agents, "sub"));
        foreach (var name in new[] { "reviewed.md", "pr body.md", "a+b_c-d.md", "-", "reviewed.md{repo}", "reviewed.md$SUFFIX", "secrets.json" })
            File.WriteAllText(Path.Combine(Agents, name), ReviewedBody);
        File.WriteAllText(Path.Combine(Agents, "plain.md"), PlainBody);
        File.WriteAllText(Path.Combine(Agents, "sub", "body.md"), ReviewedBody);
        Directory.CreateDirectory(Path.Combine(Agents, "~"));
        File.WriteAllText(Path.Combine(Agents, "~", "body.md"), ReviewedBody);
        File.WriteAllText(Path.Combine(HostScratch, "body.md"), ReviewedBody);
        if (!OperatingSystem.IsWindows())
            foreach (var name in new[] { "rev*.md", "rev?.md", "reviewed.md\\" })
                File.WriteAllText(Path.Combine(Agents, name), ReviewedBody);
        Assert.Empty(Git(TestDir, "status", "--porcelain").Text.Trim());
    }

    // ---- Calls ----

    /// <summary>
    /// The call on <paramref name="lane"/>: Claude Code's Bash or PowerShell tool through the hook
    /// init installs (<c>--host claude</c>), the same Bash call from a sub-agent (the worker lane), or
    /// Codex's Bash tool, <c>exec</c> envelope or bare <c>local_shell</c> argv, each with a turn_id.
    /// </summary>
    private Task<CommandResult> Call(string lane, string command, string? toolCwd = null)
    {
        var (tool, claude) = lane switch
        {
            "bash" or "worker" => ("Bash", true),
            "powershell" => ("PowerShell", true),
            "codex-bash" => ("Bash", false),
            "codex-exec" => ("exec", false),
            "codex-argv" => ("local_shell", false),
            _ => throw new ArgumentOutOfRangeException(nameof(lane), lane, null),
        };
        var input = new Dictionary<string, object?>
        {
            ["command"] = lane switch
            {
                "codex-exec" => new[] { "bash", "-lc", command },
                "codex-argv" => command.Split(' '),
                _ => (object)command,
            },
        };
        if (toolCwd != null) input["cwd"] = toolCwd;
        var payload = new Dictionary<string, object?>
        {
            ["session_id"] = TestSessionId,
            ["hook_event_name"] = "PreToolUse",
            ["tool_name"] = tool,
            ["tool_input"] = input,
            ["cwd"] = TestDir,
        };
        if (lane == "worker")
        {
            payload["agent_id"] = "l4-sub-agent";
            payload["agent_type"] = "general-purpose";
        }
        if (!claude) payload["turn_id"] = "turn-1";
        var json = JsonSerializer.Serialize(payload);
        return claude ? GuardWithStdinAsync(json, "--host", "claude") : GuardWithStdinAsync(json);
    }

    private async Task AssertOutcome(Outcome outcome, string lane, string command, string? toolCwd = null)
    {
        var label = $"{lane}: {command}";
        var first = await Call(lane, command, toolCwd);
        if (outcome == Outcome.Allowed)
        {
            Assert.True(first.IsPreToolUseAllowed, $"{label}: expected an allow\n{first.Stderr}");
            return;
        }

        AssertReviewBlock(first, label);
        var retry = await Call(lane, command, toolCwd);
        if (outcome == Outcome.Warned)
            Assert.True(retry.IsPreToolUseAllowed, $"{label}: a warn's retry should pass\n{retry.Stderr}");
        else
            AssertReviewBlock(retry, label + " (retry)");
    }

    // The review-block refusal, with no error: a body file the guard does not read keeps the warning
    // and nothing else. The shell analyzer's own notices (an expansion, an embedded newline) may precede it.
    private static void AssertReviewBlock(CommandResult result, string label)
    {
        Assert.True(Decision(result) == "deny", $"{label}: expected the review-block nudge\n{result.Stderr}");
        Assert.Contains(NoReviewBlock, result.Stderr);
        Assert.DoesNotMatch("(?i)exception|error", result.Stderr);
    }

    private static TheoryData<string, string, Outcome> Rows(Outcome outcome, IEnumerable<string> lanes, params string[] commands)
    {
        var data = new TheoryData<string, string, Outcome>();
        foreach (var lane in lanes)
            foreach (var command in commands)
                data.Add(lane, command, outcome);
        return data;
    }

    private static TheoryData<string, string, Outcome> Join(params TheoryData<string, string, Outcome>[] tables)
    {
        var data = new TheoryData<string, string, Outcome>();
        foreach (var table in tables)
            foreach (var row in table)
                data.Add((string)row[0], (string)row[1], (Outcome)row[2]);
        return data;
    }
}

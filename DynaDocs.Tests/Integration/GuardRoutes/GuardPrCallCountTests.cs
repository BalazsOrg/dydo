namespace DynaDocs.Tests.Integration.GuardRoutes;

using DynaDocs.Services;
using DynaDocs.Tests.Integration.GuardHook;
using Dytest.TestTags;
using static DynaDocs.Tests.Integration.PushedRepository;

/// <summary>
/// Which calls the PR-ready check counts (dydo/understand/guard-system-enforcement.md, the PR-ready
/// check; DYD-3320 L1, R01-R09). Every row runs in its own checkout, pushed to a bare origin and
/// then made dirty with an untracked file, so a counted call is refused for its tree, a wrapped or
/// unreadable one is refused unread, and a call the check does not count passes. Each row is sent
/// as a top-level call and again in the worker lane (an <c>agent_id</c>), each twice: the PR-ready
/// refusal is a hard block, refused on every try, while a call it does not count passes at the
/// latest on its retry (the review-block nudge may warn a first <c>gh pr create</c> once).
/// </summary>
[Collection("Integration")]
public sealed partial class GuardPrCallCountTests : GuardHookCaseBase
{
    /// <summary>How the check must answer a row.</summary>
    public enum Count
    {
        /// <summary>A PR call: refused on every try for the dirty tree it would show.</summary>
        Counted,
        /// <summary>A wrapper holding a PR call, or an encoded command: refused unread, on every try.</summary>
        Wrapped,
        /// <summary>A line the check cannot finish reading: refused unread, on every try.</summary>
        Unreadable,
        /// <summary>No PR call: no PR-ready refusal, and the identical retry passes.</summary>
        NotCounted,
    }

    /// <summary>The shell a row's line is sent through, as a host sends it.</summary>
    public enum Lane
    {
        /// <summary>Claude Code's Bash tool, as its installed hook calls the guard: bash reads it.</summary>
        Bash,
        /// <summary>A Bash call with no host named: bash reads it, but on Windows it may be either host's, so both read it.</summary>
        BashUnmarked,
        /// <summary>Claude Code's PowerShell tool: PowerShell reads it.</summary>
        PowerShell,
        /// <summary>A Codex shell call (a turn_id) whose user shell is bash: bash reads it.</summary>
        CodexBash,
        /// <summary>A Codex shell call whose user shell is pwsh, as Codex on Windows: PowerShell reads it.</summary>
        CodexPwsh,
        /// <summary>A Codex argv-array command; the row's line is the array's words joined by <see cref="ArgvSeparator"/>.</summary>
        Argv,
    }

    /// <summary>Splits an <see cref="Lane.Argv"/> row's line into its array's words.</summary>
    public const string ArgvSeparator = " ¦ ";

    private const string Origin = "https://github.com/Acme/LC.git";

    private const string TreeRefusal = "BLOCKED: This PR would not match the branch in your tree.";

    private const string UnreadRefusal = "which the PR check does not read.";

    private const string RunGhDirectly = "run gh directly so the PR check can see it.";

    // A bare case word in a $(...) the reader cannot finish (DYD-515), and the encoded "gh pr ready".
    private const string EchoCase = "echo \"$(echo case)\"";
    private const string EncodedGhPrReady = "ZwBoACAAcAByACAAcgBlAGEAZAB5AA==";
    private const string EncodedGitStatus = "ZwBpAHQAIABzAHQAYQB0AHUAcwA=";

    // bash reads the escaped apostrophe and finds the call; PowerShell opens a quote it never closes.
    private const string BashOnlyCall = "echo it\\'s; gh pr ready 12";

    // bash reads one double-quoted string; PowerShell ends the string at \" and runs the call.
    private const string PowerShellOnlyCall = "echo \"a\\\" ; gh pr ready 12 ; echo \\\"\"";

    private string Worktree => Path.Combine(TestDir, "wt");

    // ---- R01: the PR-opening calls ----

    public static TheoryData<string, Count> OpeningCalls => new()
    {
        { "gh pr create --fill", Count.Counted },
        { "gh pr new --fill", Count.Counted },
        { "gh pr ready 12", Count.Counted },
        { "gh api -X POST repos/acme/lc/pulls -f title=t -f head=feature -f base=master", Count.Counted },
        { "gh api --method=post repos/acme/lc/pulls -f title=t", Count.Counted },
        { "gh api repos/acme/lc/pulls -f title=t -f base=master", Count.Counted },
        { "gh api https://api.github.com/repos/acme/lc/pulls -f title=t", Count.Counted },
        { "gh api graphql -f query='mutation{createPullRequest(input:{repositoryId:\"R\",baseRefName:\"master\",headRefName:\"h\",title:\"t\"}){clientMutationId}}'", Count.Counted },
        { "gh api graphql -f query='mutation{markPullRequestReadyForReview(input:{pullRequestId:\"P\"}){clientMutationId}}'", Count.Counted },
        { "gh api -X PATCH repos/acme/lc/pulls/12 -f draft=false", Count.NotCounted },
        { "gh api --method PATCH repos/acme/lc/pulls -f draft=false", Count.NotCounted },
        { "gh pr view 12", Count.NotCounted },
        { "gh pr list --search ready", Count.NotCounted },
        { "gh pr create-notes", Count.NotCounted },
        { "gh api repos/acme/lc/pulls", Count.NotCounted },
        { "gh api repos/acme/lc/pulls/12/comments -f body=x", Count.NotCounted },
        { "gh api graphql -f query='{viewer{login}}'", Count.NotCounted },
    };

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md PR-ready check, the PR-opening calls are gh pr create, new, ready, a gh api POST to pulls and the two GraphQL mutations; a REST PATCH of draft is none")]
    [Trait("Job", "contract: guard-system-enforcement.md PR-ready check, the PR-opening calls are gh pr create, new, ready, a gh api POST to pulls and the two GraphQL mutations; a REST PATCH of draft is none")]
    [MemberData(nameof(OpeningCalls))]
    public Task OpeningCall_IsCountedByItsKind(string line, Count count) => AssertCount(Lane.Bash, line, count);

    // ---- R02: the line is read as its shell reads it ----

    // The last column is Windows's answer: Codex runs PowerShell there whatever SHELL says, and an
    // unmarked Bash call may come from either host, so both readings count.
    public static TheoryData<Lane, string, Count, Count> ShellReadings => new()
    {
        { Lane.Bash, BashOnlyCall, Count.Counted, Count.Counted },
        { Lane.Bash, PowerShellOnlyCall, Count.NotCounted, Count.NotCounted },
        { Lane.PowerShell, BashOnlyCall, Count.NotCounted, Count.NotCounted },
        { Lane.PowerShell, PowerShellOnlyCall, Count.Counted, Count.Counted },
        { Lane.CodexBash, BashOnlyCall, Count.Counted, Count.NotCounted },
        { Lane.CodexBash, PowerShellOnlyCall, Count.NotCounted, Count.Counted },
        { Lane.CodexPwsh, BashOnlyCall, Count.NotCounted, Count.NotCounted },
        { Lane.CodexPwsh, PowerShellOnlyCall, Count.Counted, Count.Counted },
        { Lane.BashUnmarked, BashOnlyCall, Count.Counted, Count.Counted },
        { Lane.BashUnmarked, PowerShellOnlyCall, Count.NotCounted, Count.Counted },
        { Lane.PowerShell, @"& C:\tools\gh.exe pr create --fill", Count.Counted, Count.Counted },
        // pwsh closes a quote at any quote of its family, and a bare carriage return ends its line (DYD-665).
        { Lane.PowerShell, "echo ‘a'; gh pr ready 12; ’b'", Count.Counted, Count.Counted },
        { Lane.Bash, "echo ‘a'; gh pr ready 12; ’b'", Count.NotCounted, Count.NotCounted },
        { Lane.PowerShell, "echo 'x'\rgh pr ready 12", Count.Counted, Count.Counted },
        { Lane.Bash, "echo 'x'\rgh pr ready 12", Count.NotCounted, Count.NotCounted },
        // PowerShell syntax in a bash line adds PowerShell's reading.
        { Lane.Bash, "$env:GH_PAGER='cat'; " + PowerShellOnlyCall, Count.Counted, Count.Counted },
        { Lane.Bash, "& echo go\n" + PowerShellOnlyCall, Count.Counted, Count.Counted },
        { Lane.Bash, "echo go `\n  now\n" + PowerShellOnlyCall, Count.Counted, Count.Counted },
        { Lane.CodexBash, "$env:GH_PAGER='cat'; " + PowerShellOnlyCall, Count.Counted, Count.Counted },
        // Without that syntax bash's reading alone decides.
        { Lane.Bash, "echo $GH_PAGER; " + PowerShellOnlyCall, Count.NotCounted, Count.NotCounted },
    };

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md PR-ready check, the line is read as its shell reads it, both ways when unknown, and also as PowerShell when a bash line uses PowerShell syntax; trap: a bare carriage return did not end a PowerShell line")]
    [Trait("Job", "contract: guard-system-enforcement.md PR-ready check, the line is read as its shell reads it, both ways when unknown, and also as PowerShell when a bash line uses PowerShell syntax; trap: DYD-665 a bare carriage return did not end a PowerShell line")]
    [MemberData(nameof(ShellReadings))]
    public Task Line_IsReadAsItsShellReadsIt(Lane lane, string line, Count count, Count onWindows) =>
        AssertCount(lane, line, OperatingSystem.IsWindows() ? onWindows : count);

    // bash reads the backtick pair as a substitution and loses the --head PowerShell's reading names;
    // the lost reading adds no headless call, so only the topic worktree decides.
    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md PR-ready check, a reading that loses a --head another reading names adds no call")]
    [Trait("Job", "contract: guard-system-enforcement.md PR-ready check, a reading that loses a --head another reading names adds no call")]
    [InlineData("gh pr create `\n  --head topic `\n  --fill", false, Count.NotCounted)]
    [InlineData("gh pr create `\r\n  --head topic `\r\n  --fill", false, Count.NotCounted)]
    [InlineData("gh pr create `\n  --head topic `\n  --fill", true, Count.Counted)]
    public async Task ReadingThatLosesAHead_AddsNoCall(string line, bool dirtyTopic, Count count)
    {
        await ArrangeDirtyCheckout(withTopicWorktree: true);
        if (dirtyTopic) File.WriteAllText(Path.Combine(Worktree, "draft.txt"), "d\n");

        await AssertAnswers(Lane.Bash, line, count);
    }

    // ---- R03: command position ----

    public static TheoryData<string, Count> CommandPositions()
    {
        var data = new TheoryData<string, Count>
        {
            { "git status; gh pr ready 12", Count.Counted },
            { "git status && gh pr ready 12", Count.Counted },
            { "false || gh pr ready 12", Count.Counted },
            { "echo 12 | gh pr ready", Count.Counted },
            { "git status\ngh pr ready 12", Count.Counted },
            { "{ gh pr ready 12; }", Count.Counted },
            { "(gh pr ready 12)", Count.Counted },
            { "GH_TOKEN=x GH_PAGER=cat gh pr ready 12", Count.Counted },
            { "if true; then gh pr ready 12; fi", Count.Counted },
            { "while true; do gh pr ready 12; done", Count.Counted },
            { "! gh pr ready 12", Count.Counted },
            { "env -u GH_TOKEN gh pr ready 12", Count.Counted },
            { "nice -n 5 gh pr ready 12", Count.Counted },
            { "timeout -s KILL 60 gh pr ready 12", Count.Counted },
            { "sudo -u me gh pr ready 12", Count.Counted },
            { "echo 12 | xargs gh pr ready", Count.Counted },
            { "/usr/local/bin/gh pr ready 12", Count.Counted },
            { "GH pr ready 12", Count.Counted },
            { "Gh.EXE pr ready 12", Count.Counted },
            { "\"C:/Program Files/GitHub CLI/gh.exe\" pr ready 12", Count.Counted },
            { "gh -R acme/lc pr create --fill", Count.Counted },
            { "gh --repo acme/lc pr ready 12", Count.Counted },
            { "gh --repo=acme/lc pr new --fill", Count.Counted },
            { "echo gh pr ready 12", Count.NotCounted },
            { "git status gh pr ready 12", Count.NotCounted },
            { "ghx pr ready 12", Count.NotCounted },
            { "gh repo view && echo pr ready 12", Count.NotCounted },
        };
        // Every listed prefix runs the words after it.
        foreach (var prefix in new[] { "env", "command", "builtin", "exec", "nohup", "time", "nice", "timeout 60", "sudo",
                     "doas", "xargs", "stdbuf -oL", "ionice", "setsid", "unbuffer", "caffeinate", "wsl" })
            data.Add($"{prefix} gh pr ready 12", Count.Counted);
        return data;
    }

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md PR-ready check, a call counts at command position, past assignments, keywords and the listed prefixes, gh under any path, case or .exe, -R before pr")]
    [Trait("Job", "contract: guard-system-enforcement.md PR-ready check, a call counts at command position, past assignments, keywords and the listed prefixes, gh under any path, case or .exe, -R before pr")]
    [MemberData(nameof(CommandPositions))]
    public Task Call_CountsAtCommandPosition(string line, Count count) => AssertCount(Lane.Bash, line, count);

    // ---- The row harness ----

    private static string Argv(params string[] words) => string.Join(ArgvSeparator, words);

    private async Task AssertCount(Lane lane, string line, Count count)
    {
        await ArrangeDirtyCheckout(withTopicWorktree: false);
        await AssertAnswers(lane, line, count);
    }

    // The project is a dydo init tree committed on feature and pushed to a bare origin, whose URL is
    // then pointed at Acme/LC, so a call naming acme/lc names this checkout. The upstream ref stays
    // local; nothing fetches. An untracked wip.txt makes the tree not ready.
    private async Task ArrangeDirtyCheckout(bool withTopicWorktree)
    {
        await InitProjectAsync("none");
        File.AppendAllText(Path.Combine(TestDir, ".gitignore"), "\n/origin.git/\n/wt/\n");
        Create(TestDir, Path.Combine(TestDir, "origin.git"));
        if (withTopicWorktree)
        {
            Git(TestDir, "worktree", "add", "-b", "topic", Worktree);
            Git(Worktree, "push", "-u", "origin", "topic");
        }
        Git(TestDir, "remote", "set-url", "origin", Origin);
        WriteFile("wip.txt", "w\n");
    }

    private async Task AssertAnswers(Lane lane, string line, Count count)
    {
        foreach (var agentId in new[] { null, "worker-1" })
        {
            var tries = new List<CommandResult>();
            for (var i = 0; i < 2; i++)
                tries.Add(await Send(lane, line, agentId));
            var label = $"{lane} {(agentId == null ? "top-level" : "worker lane")}: {line}";

            if (count == Count.NotCounted)
            {
                Assert.All(tries, t => Assert.False(IsPrReadyRefusal(t), $"no PR call expected, got a PR-ready refusal ({label}):\n{t.Stderr}"));
                Assert.True(tries[^1].IsPreToolUseAllowed, $"the retry should pass ({label}):\n{tries[^1].Stderr}");
                continue;
            }

            foreach (var result in tries)
            {
                Assert.True(Decision(result) == "deny", $"{count} expected on every try ({label})");
                var expected = count switch
                {
                    Count.Counted => TreeRefusal,
                    Count.Unreadable => "BLOCKED: This command runs a PR call through unreadable shell syntax, " + UnreadRefusal,
                    _ => UnreadRefusal,
                };
                Assert.True(result.Stderr.Contains(expected, StringComparison.Ordinal), $"{count} expected ({label}), got:\n{result.Stderr}");
                if (count == Count.Counted)
                    Assert.Contains($"Checked: {TestDir}", result.Stderr);
                else
                    Assert.Contains(RunGhDirectly, result.Stderr);
                if (count == Count.Wrapped)
                    Assert.DoesNotContain("unreadable shell syntax", result.Stderr);
            }
        }
    }

    private static bool IsPrReadyRefusal(CommandResult result) =>
        result.Stderr.Contains(TreeRefusal, StringComparison.Ordinal) || result.Stderr.Contains(UnreadRefusal, StringComparison.Ordinal);

    // The host decides the shell: Claude's tools by name, Codex (a turn_id) by the user's SHELL off Windows.
    private async Task<CommandResult> Send(Lane lane, string line, string? agentId)
    {
        object command = lane == Lane.Argv ? line.Split(ArgvSeparator) : line;
        var codex = lane is Lane.CodexBash or Lane.CodexPwsh or Lane.Argv;
        var toolName = lane == Lane.PowerShell ? "PowerShell" : "Bash";
        var payload = Hook(toolName, new { command }, agentId, cwd: TestDir, codex: codex);
        if (lane == Lane.BashUnmarked)
            return await GuardWithStdinAsync(payload);
        if (!codex)
            return await GuardWithStdinAsync(payload, "--host", ClaudeGuardWiring.Host);

        var shell = Environment.GetEnvironmentVariable("SHELL");
        Environment.SetEnvironmentVariable("SHELL", lane == Lane.CodexPwsh ? "/usr/bin/pwsh" : "/bin/bash");
        try { return await GuardWithStdinAsync(payload); }
        finally { Environment.SetEnvironmentVariable("SHELL", shell); }
    }
}

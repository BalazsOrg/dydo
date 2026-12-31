namespace DynaDocs.Tests.Integration.GuardRoutes;

using System.Text.Json;
using DynaDocs.Commands;
using DynaDocs.Services;
using DynaDocs.Tests.Integration.GuardHook;
using Dytest.TestTags;
using static DynaDocs.Tests.Integration.PushedRepository;

/// <summary>
/// The merge-route hard blocks (dydo/understand/guard-system-enforcement.md, Merge-route blocks;
/// DR 061 decisions 6-8): a raw PR merge, a default-branch change and a git push to the default
/// branch are refused for every caller, top-level or sub-agent, under Claude's Bash and PowerShell
/// tools and Codex's argv arrays, naming dydo merge. Each row drives the hook in its own pushed
/// checkout, its origin a bare repository in the case's scratch folder, and runs the line under
/// every envelope it names, top-level and as a sub-agent, so one row reports all its misses.
/// </summary>
[Collection("Integration")]
public sealed partial class GuardRoutesMergeTests : GuardHookCaseBase, IAsyncLifetime
{
    private const string NamesDydoMerge = "dydo merge";
    private const string DefaultIsTheUsers = "the default branch is the user's";
    private const string Worker = "wkr-routes-l5";

    // Claude's two tools as its installed hook calls the guard, then Codex's bash and pwsh envelopes and its bare argv.
    private const string ClaudeBash = "claude-bash";
    private const string ClaudePwsh = "claude-powershell";
    private const string CodexBash = "codex-bash";
    private const string CodexPwsh = "codex-pwsh";
    private const string CodexArgv = "codex-argv";

    private static readonly string[] Every = [ClaudeBash, ClaudePwsh, CodexBash, CodexPwsh, CodexArgv];
    private static readonly string[] Pwsh = [ClaudePwsh, CodexPwsh];

    // The checkout a row runs in. Each is a fresh pushed repository on `feature`, then:
    private const string OnFeature = "on feature";                     // unchanged: upstream origin/feature
    private const string UpstreamMain = "work, upstream main";         // on work, its upstream origin/main
    private const string OnMain = "on main";                           // on main, no upstream
    private const string OriginHeadTrunk = "origin/HEAD is trunk";     // on feature; origin/HEAD names trunk
    private const string WorktreeOnMain = "wt on main";                // a linked worktree wt on main
    private const string BackslashTreeOnMain = @"w\t on main";         // a linked worktree written w\t, on main
    private const string Detached = "detached";                        // HEAD detached: no current branch
    private const string TicketMerged = "ticket merged its feature";   // DYD-1-x, upstream origin/DYD-1-x, feature/f merged in
    private const string OutsideGit = "outside git";                   // no repository, no git above it

    private string? _ceiling;

    private string Worktree => Path.Combine(TestDir, "wt");

    // Data a shell only reads: a comment, a heredoc body, a quoted mention. On a branch whose
    // upstream is main, so a bare push read out of a continuation would be refused.
    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(GuardCommand)), Contract("guard-system-enforcement.md a comment, heredoc body or quoted mention of a route passes")]
    [Trait("Job", "contract: guard-system-enforcement.md a comment, heredoc body or quoted mention of a route passes")]
    [InlineData("# gh pr merge 5")]
    [InlineData("cat <<'EOF' > notes.txt\ngh pr merge 5 --auto\ngit push origin HEAD:main\nEOF")]
    [InlineData("git commit -m \"Document \\\"git fetch && gh pr merge 12\\\" usage\"")]
    [InlineData("git commit -m \"don't \\\"x; gh repo edit --default-branch y\\\"\"")]
    [InlineData("printf \"example: \\\"; gh pr merge 5; \\\"\\n\"")]
    [InlineData("git push \\\n  -u origin work")]
    [InlineData("echo \\\ngh pr merge 5")]
    public async Task BashData_Passes(string line)
    {
        await Checkout(UpstreamMain);

        // An unmarked Bash call on Windows is read both ways; Claude's hook marks its host, so both bash lanes are bash's alone.
        AssertNoMisses(await Misses(line, refused: false, [ClaudeBash, CodexBash]));
    }

    // A route that runs: after a separator, on its own line, in a substitution, inside double quotes too.
    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(GuardCommand)), Contract("guard-system-enforcement.md the line is read as the PR-ready check reads it: command position and substitutions")]
    [Trait("Job", "contract: guard-system-enforcement.md the line is read as the PR-ready check reads it: command position and substitutions")]
    [InlineData("git status && gh pr merge 5")]
    [InlineData("git status\ngh pr merge 5")]
    [InlineData("echo \"$(gh pr merge 5)\"")]
    [InlineData("echo `gh pr merge 5`")]
    [InlineData("echo hi; git push origin HEAD:main")]
    public async Task BashRouteThatRuns_IsRefused(string line)
    {
        await Checkout(OnFeature);

        AssertNoMisses(await Misses(line, refused: true, [ClaudeBash, CodexBash], reasonParts: [NamesDydoMerge]));
    }

    // PowerShell's own separators and quotes: a CR, a curly quote, a caret is no escape, a backtick continuation.
    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(GuardCommand)), Contract("guard-system-enforcement.md the line is read in PowerShell as the PR-ready check reads it")]
    [Trait("Job", "contract: guard-system-enforcement.md the line is read in PowerShell as the PR-ready check reads it")]
    [InlineData("& gh.exe api graphql -f query='x'; git push origin `\n  HEAD:main")]
    [InlineData("echo 'x'\rgh pr merge 5")]
    [InlineData("echo x # note\rgh pr merge 5")]
    [InlineData("echo ‘a'; gh pr merge 5; ’b'")]
    [InlineData("echo \"a”; gh pr merge 5; “b\"")]
    [InlineData("echo a^;gh pr merge 5")]
    [InlineData("echo 'x'\rgit push origin main")]
    [InlineData("echo ‘a'; git push origin main; ’b'")]
    [InlineData("echo a^;git push origin main")]
    public async Task PowerShellRouteThatRuns_IsRefused(string line)
    {
        await Checkout(OnFeature);

        AssertNoMisses(await Misses(line, refused: true, Pwsh, reasonParts: [NamesDydoMerge]));
    }

    [Fact]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(GuardCommand)), Contract("guard-system-enforcement.md dydo merge passes in the worker lane")]
    [Trait("Job", "contract: guard-system-enforcement.md dydo merge passes in the worker lane")]
    public async Task DydoMerge_Passes_InTheWorkerLaneToo()
    {
        await Checkout(OnFeature);

        AssertNoMisses(await Misses("dydo merge 5 --match-head-commit 0123456789abcdef0123456789abcdef01234567", refused: false, Every));
    }

    // ---- R37: wrappers and Codex argv ----

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(GuardCommand)), Contract("guard-system-enforcement.md a wrapper's command string is read and refused for the route it holds")]
    [Trait("Job", "contract: guard-system-enforcement.md a wrapper's command string is read and refused for the route it holds")]
    [InlineData(OnFeature, "bash -c 'gh pr merge 5'")]
    [InlineData(OnFeature, "sh -c 'git status; git push origin HEAD:main'")]
    [InlineData(OnFeature, "eval 'gh pr merge 5 --auto'")]
    [InlineData(OnFeature, "pwsh -NoProfile -Command 'git push origin HEAD:master'")]
    [InlineData(OnFeature, "cmd /c gh pr merge 5")]
    [InlineData(OnFeature, "env -S 'gh pr merge 5'")]
    [InlineData(OnFeature, "env GH_REPO=o/r gh pr merge 5")]
    [InlineData(OnFeature, "sudo -u me git push origin HEAD:main")]
    [InlineData(OnFeature, "ssh host 'gh repo edit --default-branch x'")]
    [InlineData(OnFeature, "watch gh pr merge 5")]
    [InlineData(OnFeature, "timeout 10 gh pr merge 5")]
    [InlineData(OnFeature, "nohup gh pr merge 5")]
    [InlineData(UpstreamMain, "bash -c 'git push'")]
    public async Task WrappedRoute_IsReadAndRefused(string tree, string line)
    {
        await Checkout(tree);

        AssertNoMisses(await Misses(line, refused: true, [ClaudeBash, CodexBash, CodexArgv], reasonParts: [NamesDydoMerge]));
    }

    // ---- R39: the order ----

    // A force push to main is the dangerous pattern's refusal: the merge-route blocks run after it.
    [Fact]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(GuardCommand)), Contract("guard-system-enforcement.md the merge-route blocks run right after the dangerous patterns")]
    [Trait("Job", "contract: guard-system-enforcement.md the merge-route blocks run right after the dangerous patterns")]
    public async Task ForcePushToMain_IsTheDangerousPatternsRefusal()
    {
        await Checkout(OnFeature);

        foreach (var agent in new[] { null, Worker })
        {
            var reason = (await GuardWithStdinAsync(Payload(ClaudeBash, "git push --force origin main", agent), "--host", ClaudeGuardWiring.Host))
                .AssertPreToolUseDenied();
            Assert.True(reason.Contains("Dangerous command pattern") && !reason.Contains(NamesDydoMerge), $"{agent ?? "top-level"}: {reason}");
        }
    }

    // DYD-386: before every nudge. A block nudge on the same words is not the refusal, and a warn
    // nudge matching everything is never armed, so the refusal repeats on every try.
    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(GuardCommand)), Trap("a merge-route refusal runs before every nudge and never arms a warn")]
    [Trait("Job", "trap: DYD-386 a merge-route refusal runs before every nudge and never arms a warn")]
    [InlineData("block", null)]
    [InlineData("block", Worker)]
    [InlineData("warn", null)]
    [InlineData("warn", Worker)]
    public async Task MergeRoute_WithAMatchingNudge_RefusesEveryTryAndArmsNoWarn(string severity, string? agent)
    {
        await Checkout(OnFeature);
        const string line = "gh pr merge 5";
        AddNudges(("gh pr merge", "L5 nudge.", severity, null));
        var marker = Path.Combine(GuardCommand.GuardEnv.Load(TestDir).MarkerDir, GuardCommand.CommandWarnMarkerName("gh pr merge", line));

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            var reason = (await GuardWithStdinAsync(Payload(ClaudeBash, line, agent), "--host", ClaudeGuardWiring.Host)).AssertPreToolUseDenied();

            Assert.True(reason.Contains(NamesDydoMerge) && !reason.Contains("L5 nudge."), $"try {attempt}: {reason}");
            Assert.False(File.Exists(marker), $"try {attempt} armed the warn marker");
        }
    }

    // ---- R40: B60, both halves (DYD-665) ----

    // Inside a word, pwsh keeps a backtick-escaped CR and ends the statement at the LF after it, so
    // the route on the next line runs.
    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(GuardCommand)), Trap("a backtick before CRLF inside a word ends the PowerShell statement, so the next line's route runs")]
    [Trait("Job", "trap: DYD-665 a backtick before CRLF inside a word ends the PowerShell statement, so the next line's route runs")]
    [InlineData("x`\r\ngh pr merge 5")]
    [InlineData("x`\r\ngit push origin main")]
    public async Task BacktickCrlfInsideAWord_BeforeARoute_IsRefusedInPowerShell(string line)
    {
        await Checkout(OnFeature);

        AssertNoMisses(await Misses(line, refused: true, Pwsh, reasonParts: [NamesDydoMerge]));
    }

    // Its twin: between words, or after a quoted argument, the backtick continues the line, so pwsh
    // runs one echo whose arguments spell the route.
    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(GuardCommand)), Trap("a backtick before CRLF between words or after a quoted argument continues the line, so the route is an argument")]
    [Trait("Job", "trap: DYD-665 a backtick before CRLF between words or after a quoted argument continues the line, so the route is an argument")]
    [InlineData("echo x `\r\ngit push origin main")]
    [InlineData("echo 'x'`\r\ngh pr merge 5")]
    [InlineData("echo \"x\"`\r\ngh pr merge 5")]
    public async Task BacktickCrlfBetweenWords_BeforeARoute_PassesInPowerShell(string line)
    {
        await Checkout(OnFeature);

        AssertNoMisses(await Misses(line, refused: false, Pwsh));
    }

    // ---- Fixture ----

    public new Task DisposeAsync()
    {
        Environment.SetEnvironmentVariable("GIT_CEILING_DIRECTORIES", _ceiling);
        return base.DisposeAsync();
    }

    /// <summary>
    /// A fresh dydo project made the named checkout, pushed to a bare origin in the case's scratch
    /// folder. Outside git, git may not look above the project, so a checkout around the temp folder
    /// decides nothing; the ceiling is restored when the case ends.
    /// </summary>
    private async Task Checkout(string tree)
    {
        await InitProjectAsync("none");
        if (tree == OutsideGit)
        {
            _ceiling = Environment.GetEnvironmentVariable("GIT_CEILING_DIRECTORIES");
            Environment.SetEnvironmentVariable("GIT_CEILING_DIRECTORIES", Path.GetDirectoryName(TestDir));
            Assert.False(GitRunner.Run(TestDir, "rev-parse", "--git-dir").Ok, "git found a repository around the project");
            return;
        }

        Create(TestDir, Path.Combine(HostScratch, "origin.git"));
        switch (tree)
        {
            case UpstreamMain:
                Git(TestDir, "push", "origin", "feature:main");
                Git(TestDir, "checkout", "-b", "work");
                Git(TestDir, "branch", "-u", "origin/main");
                break;
            case OnMain:
                Git(TestDir, "checkout", "-b", "main");
                break;
            case OriginHeadTrunk:
                Git(TestDir, "push", "origin", "feature:trunk");
                Git(TestDir, "symbolic-ref", "refs/remotes/origin/HEAD", "refs/remotes/origin/trunk");
                break;
            case WorktreeOnMain:
                Git(TestDir, "worktree", "add", "-b", "main", Worktree);
                break;
            case BackslashTreeOnMain:
                Git(TestDir, "worktree", "add", "-b", "main", Path.Combine(TestDir, @"w\t"));
                break;
            case Detached:
                Git(TestDir, "checkout", "--detach");
                break;
            case TicketMerged:
                Git(TestDir, "branch", "-m", "feature", "feature/f");
                Git(TestDir, "push", "origin", "--delete", "feature");
                Git(TestDir, "push", "-u", "origin", "feature/f");
                Git(TestDir, "checkout", "-b", "DYD-1-x");
                WriteFile("ticket.md", "ticket\n");
                Commit(TestDir, "ticket work");
                Git(TestDir, "push", "-u", "origin", "DYD-1-x");
                Git(TestDir, "checkout", "feature/f");
                WriteFile("base.md", "moved on\n");
                Commit(TestDir, "feature moved");
                Git(TestDir, "push", "origin", "feature/f");
                Git(TestDir, "checkout", "DYD-1-x");
                Git(TestDir, "merge", "--no-ff", "-m", "Merge feature/f", "origin/feature/f");
                Assert.Equal(2, GitRunner.Run(TestDir, "rev-list", "--parents", "-n1", "HEAD").Text.Trim().Split(' ').Length - 1);
                break;
        }
    }

    /// <summary>
    /// The decision under each envelope, top-level and as a sub-agent, that is not the expected one.
    /// A refusal must carry every reason part.
    /// </summary>
    private async Task<List<string>> Misses(string line, bool refused, IEnumerable<string> envelopes,
        string? workdir = null, string? cwd = null, params string[] reasonParts)
    {
        List<string> misses = [];
        foreach (var envelope in envelopes)
        foreach (var agent in new[] { null, Worker })
        {
            var args = envelope.StartsWith("claude", StringComparison.Ordinal) ? new[] { "--host", ClaudeGuardWiring.Host } : [];
            var result = await GuardWithStdinAsync(Payload(envelope, line, agent, workdir, cwd), args);
            var denied = !result.IsPreToolUseAllowed;
            var reason = denied ? result.AssertPreToolUseDenied() : "";
            if (denied != refused || (denied && reasonParts.Any(part => !reason.Contains(part))))
                misses.Add($"{envelope} {agent ?? "top-level"} {(denied ? "denied" : "allowed")}: {line}\n    {reason.Replace("\n", "\n    ")}");
        }
        return misses;
    }

    private string Payload(string envelope, string line, string? agent, string? workdir = null, string? cwd = null)
    {
        object command = envelope switch
        {
            CodexBash => new[] { "bash", "-lc", line },
            CodexPwsh => new[] { "pwsh", "-Command", line },
            CodexArgv => Words(line),
            _ => line,
        };
        var toolInput = new Dictionary<string, object?> { ["command"] = command };
        if (workdir != null) toolInput["workdir"] = workdir;
        var payload = new Dictionary<string, object?>
        {
            ["session_id"] = TestSessionId,
            ["hook_event_name"] = "PreToolUse",
            ["tool_name"] = envelope == ClaudePwsh ? "PowerShell" : "Bash",
            ["tool_input"] = toolInput,
            ["cwd"] = cwd ?? TestDir,
        };
        if (!envelope.StartsWith("claude", StringComparison.Ordinal)) payload["turn_id"] = "turn-1";
        if (agent != null)
        {
            payload["agent_id"] = agent;
            payload["agent_type"] = "code-writer";
        }
        return JsonSerializer.Serialize(payload);
    }

    // A bare argv array of the line's words: split at spaces, a single-quoted run one word, its quotes dropped.
    private static string[] Words(string line)
    {
        List<string> words = [];
        var word = new System.Text.StringBuilder();
        var quoted = false;
        var any = false;
        foreach (var c in line)
        {
            if (c == '\'')
            {
                quoted = !quoted;
                any = true;
            }
            else if (c == ' ' && !quoted)
            {
                if (any) words.Add(word.ToString());
                word.Clear();
                any = false;
            }
            else
            {
                word.Append(c);
                any = true;
            }
        }
        if (any) words.Add(word.ToString());
        return [.. words];
    }

    private static void AssertNoMisses(List<string> misses) =>
        Assert.True(misses.Count == 0, $"{misses.Count} misses:\n{string.Join("\n", misses)}");
}

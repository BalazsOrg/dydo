namespace DynaDocs.Tests.Integration.GuardRoutes;

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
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
public sealed class GuardRoutesBodyFileTests : GuardHookCaseBase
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

    // ---- R22: which calls the nudge sees ----

    public static TheoryData<string, string, Outcome> Prefixes() => Join(
        Rows(Outcome.Warned, BashReadLanes,
            "gh pr create --fill", "FOO=1 gh pr create --fill", "TOKEN=$(cat token) gh pr create --fill",
            "TITLE=a\\ b gh pr create --fill", "env gh pr create --fill", "env -i gh pr create --fill",
            "env -u GH_TOKEN gh pr create --fill", "env --unset GH_TOKEN gh pr create --fill", "env -C . gh pr create --fill",
            "env --chdir . gh pr create --fill", "env -- gh pr create --fill", "env FOO=1 gh pr create --fill",
            "env -i -u GH_TOKEN -- FOO=1 gh pr create --fill", "git status && FOO=1 gh pr create --fill"),
        Rows(Outcome.Warned, ["powershell", "codex-exec"], "gh pr create --fill"),
        Rows(Outcome.Warned, ["codex-argv"], "gh pr create --fill", "env -i gh pr create --fill"),
        Rows(Outcome.Allowed, BashReadLanes,
            "gh pr new --fill", "env -a name gh pr create --fill",
            "/usr/bin/env gh pr create --fill", "sudo env gh pr create --fill"));

    [Theory]
    [Trait("Job", "contract: guard-system-nudges.md the review-block nudge fires on gh pr create, not gh pr new, behind leading assignments and a bare env with -i, -u/--unset, -C/--chdir, -- and assignments; other prefixes slip past; trap: DYD-736 the nudge never fired for a gh pr create behind an assignment or env")]
    [MemberData(nameof(Prefixes))]
    public async Task ReviewBlockNudge_SeesGhPrCreateBehindTheSpecPrefixesOnly(string lane, string command, Outcome outcome)
    {
        await Checkout();

        await AssertOutcome(outcome, lane, command);
    }

    // ---- R23: the body file is that call's body ----

    // GuardHookNudgeTests (DYD-1734) keeps the Bash lane's plain --body-file pair, so it is not repeated here.
    public static TheoryData<string, string, Outcome> BodyFiles() => Join(
        Rows(Outcome.Allowed, ["worker", "powershell", "codex-bash", "codex-exec", "codex-argv"],
            "gh pr create --title t --body-file dydo/agents/reviewed.md"),
        Rows(Outcome.Warned, ["worker", "powershell", "codex-bash", "codex-exec", "codex-argv"],
            "gh pr create --title t --body-file dydo/agents/plain.md"),
        Rows(Outcome.Allowed, ["bash", "worker", "powershell", "codex-bash", "codex-exec", "codex-argv"],
            "gh pr create --title t -F dydo/agents/reviewed.md",
            "gh pr create --title t --body-file=dydo/agents/reviewed.md", "gh pr create --title t -Fdydo/agents/reviewed.md",
            "gh pr create -F dydo/agents/plain.md -F dydo/agents/reviewed.md"),
        Rows(Outcome.Warned, ["bash", "worker", "powershell", "codex-bash", "codex-exec", "codex-argv"],
            "gh pr create --title t -F dydo/agents/plain.md",
            "gh pr create -F dydo/agents/reviewed.md -F dydo/agents/plain.md"),
        // A body file clears only the call naming it, and a line of two calls has no lone call to read.
        Rows(Outcome.Warned, ["bash", "worker", "powershell"],
            "gh pr create -F dydo/agents/reviewed.md; gh pr create --title other",
            "gh pr create --title other; gh pr create -F dydo/agents/reviewed.md",
            "gh pr create -F dydo/agents/reviewed.md; gh pr create -F dydo/agents/plain.md",
            "gh pr create -F dydo/agents/plain.md; gh pr create -F dydo/agents/reviewed.md",
            "gh pr create -F dydo/agents/reviewed.md; gh pr create -F dydo/agents/reviewed.md"),
        // Inline bodies keep the command-text check.
        Rows(Outcome.Allowed, ["bash", "worker"],
            "gh pr create -F dydo/agents/plain.md --body '## Independent review'",
            "gh pr create -F dydo/agents/reviewed.md && gh pr create --body '## Independent review'"));

    [Theory]
    [Trait("Job", "contract: guard-system-nudges.md a --body-file or -F file is read as that gh pr create's body, the last one as gh takes it, and clears only the call naming it; inline bodies keep the command-text check; trap: DYD-639 a --body-file carrying the PASS block still met the no-review warning")]
    [MemberData(nameof(BodyFiles))]
    public async Task BodyFile_IsReadAsThatCallsBody(string lane, string command, Outcome outcome)
    {
        await Checkout();

        await AssertOutcome(outcome, lane, command);
    }

    // ---- R24: the operand is written plainly ----

    public static TheoryData<string, string, Outcome> Operands() => Join(
        Rows(Outcome.Allowed, ["bash", "worker", "powershell", "codex-bash"],
            "gh pr create -F 'dydo/agents/reviewed.md'", "gh pr create -F \"dydo/agents/reviewed.md\"",
            "gh pr create -F \"dydo/agents/pr body.md\"", "gh pr create --body-file='dydo/agents/pr body.md'",
            "gh pr create -F dydo/agents/a+b_c-d.md"),
        Rows(Outcome.Warned, ["bash", "worker", "powershell", "codex-bash"],
            "gh pr create -F dydo/agents/'reviewed.md'", "gh pr create -F 'dydo/agents/'reviewed.md",
            "gh pr create -F 'dydo/agents/reviewed.md{repo}'", "gh pr create -F dydo/agents/./reviewed.md",
            "gh pr create -F dydo/agents/../agents/reviewed.md", "gh pr create -F dydo/agents/sub/../reviewed.md",
            "gh pr create -F dydo/agents//reviewed.md", "gh pr create -F dydo/agents/reviewed.md/",
            "gh pr create -F dydo/agents/reviewed.md/.", "gh pr create -F dydo/agents/reviewed.md\r",
            "gh pr create -F\u00a0dydo/agents/reviewed.md", "gh pr create -F dydo/agents/reviewed.md\u00a0--title t"),
        // In bash a backslash keeps the warning, wherever it stands.
        Rows(Outcome.Warned, BashReadLanes,
            "gh pr create -F dydo/agents\\/reviewed.md", "gh pr create -F 'dydo/agents/reviewed.md\\'",
            "gh pr create -F dydo/agents/reviewed\\\n.md"));

    [Theory]
    [Trait("Job", "contract: guard-system-nudges.md the body-file operand is read only when written plainly: bare or wholly inside one pair of quotes, of the allowed characters, between plain blanks, with no ., .. or empty name and no trailing separator; in bash a backslash keeps the warning; trap: DYD-639 R3-S1 a {repo} placeholder in the operand named a file gh would not open")]
    [MemberData(nameof(Operands))]
    public async Task Operand_IsReadOnlyWhenWrittenPlainly(string lane, string command, Outcome outcome)
    {
        await Checkout();

        await AssertOutcome(outcome, lane, command);
    }

    // ---- R25: only a lone call ----

    public static TheoryData<string, string, Outcome> LoneCalls() => Join(
        Rows(Outcome.Allowed, BashReadLanes,
            "  gh pr create -F dydo/agents/reviewed.md  ", "gh pr create -F dydo/agents/reviewed.md\n",
            "\tgh pr create -F dydo/agents/reviewed.md\t"),
        Rows(Outcome.Allowed, ["powershell"], "gh pr create -F dydo/agents/reviewed.md", " gh pr create -F dydo/agents/reviewed.md\n"),
        Rows(Outcome.Warned, BashReadLanes,
            "dydo pr-ready --body dydo/agents/reviewed.md && gh pr create --title t -F dydo/agents/reviewed.md",
            "gh pr create -F dydo/agents/reviewed.md 2>&1 | cat", "git status; gh pr create -F dydo/agents/reviewed.md",
            "gh pr create -F dydo/agents/reviewed.md\ngit status",
            "gh pr create -F dydo/agents/reviewed.md && echo done", "gh pr create -F dydo/agents/reviewed.md || true",
            "gh pr create -F dydo/agents/reviewed.md & git status", "gh pr create -F dydo/agents/reviewed.md | cat",
            "(true; gh pr create -F dydo/agents/reviewed.md)", "{ true; gh pr create -F dydo/agents/reviewed.md; }",
            "gh pr create -F dydo/agents/reviewed.md # opened", "FOO=1 gh pr create -F dydo/agents/reviewed.md",
            "env gh pr create -F dydo/agents/reviewed.md", "env -i gh pr create -F dydo/agents/reviewed.md",
            "gh pr create -F dydo/agents/reviewed.md 2>&1", "gh pr create -F dydo/agents/reviewed.md < /dev/null",
            "gh pr create -F dydo/agents/reviewed.md > dydo/agents/out.txt",
            "gh pr create -F dydo/agents/reviewed.md <<EOF\nnotes\nEOF", "gh pr create -F dydo/agents/reviewed.md <<< notes",
            "gh pr create 2>&1 -F dydo/agents/reviewed.md", "gh pr create > dydo/agents/out.txt -F dydo/agents/reviewed.md",
            "gh pr create < /dev/null -F dydo/agents/reviewed.md", "gh pr create <<< notes -F dydo/agents/reviewed.md",
            "gh pr create <<EOF -F dydo/agents/reviewed.md\nnotes\nEOF"),
        Rows(Outcome.Warned, ["powershell"],
            "git status; gh pr create -F dydo/agents/reviewed.md", "gh pr create -F dydo/agents/reviewed.md *> dydo/agents/out.txt",
            "gh pr create *> dydo/agents/out.txt -F dydo/agents/reviewed.md", "gh pr create 2>&1 -F dydo/agents/reviewed.md",
            "gh pr create -F dydo/agents/reviewed.md 2>&1 | Out-Null", "gh pr create -F dydo/agents/reviewed.md\ngit status"));

    [Theory]
    [Trait("Job", "contract: guard-system-nudges.md a body file is read only for a lone gh pr create: any joined command, subshell, group, comment, leading assignment, env prefix, redirection, heredoc or here-string means it is not read (ruling DYD-731 Option A); trap: DYD-639 a chained call's file cleared the warning for another command's line")]
    [MemberData(nameof(LoneCalls))]
    public async Task BodyFile_IsReadOnlyForALoneCall(string lane, string command, Outcome outcome)
    {
        await Checkout();

        await AssertOutcome(outcome, lane, command);
    }

    [Theory]
    [Trait("Job", "contract: guard-system-nudges.md the file is read by an absolute path and a relative one alike, only when the gh pr create is the only command on the line")]
    [InlineData("bash", "gh pr create -F '{0}'", Outcome.Allowed)]
    [InlineData("bash", "gh pr create -F {0}", Outcome.Allowed)]
    [InlineData("worker", "gh pr create -F {0}", Outcome.Allowed)]
    [InlineData("powershell", "gh pr create -F '{0}'", Outcome.Allowed)]
    [InlineData("bash", "git status --short && gh pr create -F {0}", Outcome.Warned)]
    [InlineData("bash", "printf 'Summary only' > {0} && gh pr create -F {0}", Outcome.Warned)]
    [InlineData("worker", "git status --short && gh pr create -F {0}", Outcome.Warned)]
    [InlineData("powershell", "git status; gh pr create -F '{0}'", Outcome.Warned)]
    public async Task AbsoluteBodyFile_IsReadOnlyForALoneCall(string lane, string template, Outcome outcome)
    {
        await Checkout();
        var absolute = Path.Combine(Agents, "reviewed.md");
        // The spec reads only a plainly written path: a temp folder whose path is not one, or a drive
        // in a bash reading, keeps the warning, so the row expects what the spec says of that path.
        var plain = lane == "powershell"
            ? System.Text.RegularExpressions.Regex.IsMatch(absolute, @"^(?:[A-Za-z]:[\\/])?[A-Za-z0-9._+/\\-]+$")
            : System.Text.RegularExpressions.Regex.IsMatch(absolute, "^[A-Za-z0-9._+/-]+$");
        if (!plain) outcome = Outcome.Warned;

        await AssertOutcome(outcome, lane, string.Format(template, absolute));
    }

    // ---- R26: no word may expand ----

    public static TheoryData<string, string, Outcome> Expansions() => Join(
        Rows(Outcome.Allowed, BashReadLanes,
            "gh pr create --title 'Fix $HOME * {a,b} ~ (x) `y`' -F dydo/agents/reviewed.md",
            "gh pr create --title \"Why? [WIP] * {a,b} ~ (x)\" -F dydo/agents/reviewed.md"),
        Rows(Outcome.Warned, BashReadLanes,
            "gh pr create -F dydo/agents/reviewed.md $EXTRA", "gh pr create -F dydo/agents/reviewed.md ${EXTRA}",
            "gh pr create -F dydo/agents/reviewed.md \"$@\"", "gh pr create -F dydo/agents/reviewed.md \"${EXTRA[@]}\"",
            "gh pr create -F dydo/agents/reviewed.md $'x'", "gh pr create -F dydo/agents/reviewed.md `printf x`",
            "gh pr create -F dydo/agents/reviewed.md $(printf x)", "gh pr create -F dydo/agents/reviewed.md -?",
            "gh pr create -F dydo/agents/reviewed.md *.md", "gh pr create -F dydo/agents/reviewed.md [ab]",
            "gh pr create -F dydo/agents/reviewed.md {-F,dydo/agents/plain.md}", "gh pr create -F dydo/agents/reviewed.md ~",
            "gh pr create -F dydo/agents/reviewed.md --label=a{b,c}", "gh pr create --title x{y} -F dydo/agents/reviewed.md",
            "gh pr create --title a\\ b -F dydo/agents/reviewed.md", "gh pr create --title \"$TITLE\" -F dydo/agents/reviewed.md",
            "gh pr create --title \"$(git log -1)\" -F dydo/agents/reviewed.md", "gh pr create --title \"`date`\" -F dydo/agents/reviewed.md",
            "gh pr create -F \"dydo/agents/reviewed.md$SUFFIX\"", "gh pr create -F dydo/agents/rev*.md",
            "gh pr create -F dydo/agents/rev?.md", "gh pr create -F ~/body.md"),
        Rows(Outcome.Allowed, ["powershell"],
            "gh pr create --title 'Fix $x @y `z (a) {b} c,d 5%' -F dydo/agents/reviewed.md",
            "gh pr create --title \"a, b (c) {d} 50%\" -F dydo/agents/reviewed.md"),
        Rows(Outcome.Warned, ["powershell"],
            "gh pr create -F dydo/agents/reviewed.md $extra", "gh pr create -F dydo/agents/reviewed.md @extra",
            "gh pr create -F dydo/agents/reviewed.md $extra.Trim()", "gh pr create -F dydo/agents/reviewed.md (Get-Date)",
            "gh pr create -F dydo/agents/reviewed.md {x}", "gh pr create -F dydo/agents/reviewed.md a,b",
            "gh pr create --title x{y} -F dydo/agents/reviewed.md", "gh pr create --title x(y) -F dydo/agents/reviewed.md",
            "gh pr create -F dydo/agents/reviewed.md --label=a{b}",
            "gh pr create -F dydo/agents/reviewed.md --% x", "gh pr create -F dydo/agents/reviewed.md `$x",
            "gh pr create --title \"$title\" -F dydo/agents/reviewed.md", "gh pr create --title \"@x\" -F dydo/agents/reviewed.md",
            "gh pr create --title \"a`tb\" -F dydo/agents/reviewed.md"));

    [Theory]
    [Trait("Job", "contract: guard-system-nudges.md no word in the line may expand, by the spec's bash and PowerShell lists; single-quoted text stays read in either shell")]
    [MemberData(nameof(Expansions))]
    public async Task AnExpandingWord_KeepsTheWarning(string lane, string command, Outcome outcome)
    {
        await Checkout();

        await AssertOutcome(outcome, lane, command);
    }

    // ---- R27: the file checks ----

    // Each row writes or links the file at dydo/agents/body.md unless it names another, then the call reads it.
    [Theory]
    [Trait("Job", "contract: guard-system-nudges.md the file must be a regular file inside the call directory's git work tree after every link resolves (GIT_DIR and GIT_WORK_TREE ignored), not off-limits, at most 256 KiB and valid UTF-8, and no link on its path may point through ., .. or an empty name; the guard only reads it; trap: DYD-639 a body file read through a link or past the cap cleared the warning")]
    [InlineData("in the tree", Outcome.Allowed)]
    [InlineData("relative to the tool's cwd", Outcome.Allowed)]
    [InlineData("relative to the tool's cwd, from the worker lane", Outcome.Allowed)]
    [InlineData("a link in the tree", Outcome.Allowed)]
    [InlineData("a directory link in the tree", Outcome.Allowed)]
    [InlineData("an absolute link in the tree", Outcome.Allowed)]
    [InlineData("at the cap", Outcome.Allowed)]
    [InlineData("multibyte UTF-8", Outcome.Allowed)]
    [InlineData("exported GIT_DIR and GIT_WORK_TREE, in the tree", Outcome.Allowed)]
    [InlineData("one byte over the cap", Outcome.Warned)]
    [InlineData("invalid UTF-8", Outcome.Warned)]
    [InlineData("off-limits", Outcome.Warned)]
    [InlineData("a link to an off-limits file", Outcome.Warned)]
    [InlineData("an off-limits name linked to a readable file", Outcome.Warned)]
    [InlineData("a link loop", Outcome.Warned)]
    [InlineData("a link through ..", Outcome.Warned)]
    [InlineData("a link through .", Outcome.Warned)]
    [InlineData("a link through an empty name", Outcome.Warned)]
    [InlineData("in a nested repository", Outcome.Warned)]
    [InlineData("in .git", Outcome.Warned)]
    [InlineData("exported GIT_DIR and GIT_WORK_TREE, outside the tree", Outcome.Warned)]
    public async Task BodyFile_MustBeAReadableFileInTheCallDirectorysTree(string form, Outcome outcome)
    {
        await Checkout();
        var body = Path.Combine(Agents, "body.md");
        var command = "gh pr create -F dydo/agents/body.md";
        var (lane, toolCwd) = ("bash", (string?)null);
        var saved = new[] { "GIT_DIR", "GIT_WORK_TREE" }.ToDictionary(name => name, Environment.GetEnvironmentVariable);
        try
        {
            switch (form)
            {
                case "in the tree": File.WriteAllText(body, ReviewedBody); break;
                case "relative to the tool's cwd":
                    (command, toolCwd) = ("gh pr create -F body.md", Path.Combine(Agents, "sub"));
                    body = Path.Combine(Agents, "sub", "body.md");
                    break;
                case "relative to the tool's cwd, from the worker lane":
                    (lane, command, toolCwd) = ("worker", "gh pr create -F body.md", Path.Combine(Agents, "sub"));
                    body = Path.Combine(Agents, "sub", "body.md");
                    break;
                case "a link in the tree": File.CreateSymbolicLink(body, "reviewed.md"); break;
                case "a directory link in the tree":
                    DirectoryLinks.Create(Path.Combine(Agents, "linked"), Path.Combine(Agents, "sub"));
                    (command, body) = ("gh pr create -F dydo/agents/linked/body.md", Path.Combine(Agents, "sub", "body.md"));
                    break;
                case "an absolute link in the tree": File.CreateSymbolicLink(body, Path.Combine(Agents, "reviewed.md")); break;
                case "at the cap": File.WriteAllText(body, ReviewedBody.PadRight(Cap, 'x')); break;
                case "multibyte UTF-8": File.WriteAllText(body, "DYD-1 – ő\n\n## Independent review\n\nPASS – rubric/type: code\n"); break;
                case "one byte over the cap": File.WriteAllText(body, ReviewedBody.PadRight(Cap + 1, 'x')); break;
                case "invalid UTF-8": File.WriteAllBytes(body, [.. Encoding.UTF8.GetBytes(ReviewedBody), 0xC3, 0x28]); break;
                case "off-limits": (command, body) = ("gh pr create -F dydo/agents/secrets.json", Path.Combine(Agents, "secrets.json")); break;
                case "a link to an off-limits file": File.CreateSymbolicLink(body, "secrets.json"); break;
                case "an off-limits name linked to a readable file":
                    DirectoryLinks.Create(Path.Combine(Agents, "secrets"), Path.Combine(Agents, "sub"));
                    (command, body) = ("gh pr create -F dydo/agents/secrets/body.md", Path.Combine(Agents, "sub", "body.md"));
                    break;
                case "a link loop":
                    File.CreateSymbolicLink(body, "loop.md");
                    File.CreateSymbolicLink(Path.Combine(Agents, "loop.md"), "body.md");
                    break;
                case "a link through ..": File.CreateSymbolicLink(body, "../agents/reviewed.md"); break;
                case "a link through .": File.CreateSymbolicLink(body, "./reviewed.md"); break;
                case "a link through an empty name": File.CreateSymbolicLink(body, "sub//body.md"); break;
                case "in a nested repository":
                    var nested = Path.Combine(TestDir, "nested");
                    Create(nested, Path.Combine(TestDir, "nested-origin.git"));
                    File.WriteAllText(Path.Combine(nested, "body.md"), ReviewedBody);
                    (command, body) = ("gh pr create -F nested/body.md", Path.Combine(nested, "body.md"));
                    File.AppendAllText(Path.Combine(TestDir, ".gitignore"), "/nested-origin.git/\n");
                    Commit(TestDir, "ignore the nested origin");
                    Git(TestDir, "push", "-q", "origin", "feature");
                    break;
                case "in .git":
                    body = Path.Combine(TestDir, ".git", "body.md");
                    File.WriteAllText(body, ReviewedBody);
                    command = "gh pr create -F .git/body.md";
                    break;
                default:
                    // A foreign checkout whose work tree holds the outside file, exported as git's own.
                    var foreign = Path.Combine(HostScratch, "foreign");
                    Create(foreign, Path.Combine(HostScratch, "foreign-origin.git"));
                    File.WriteAllText(Path.Combine(foreign, "body.md"), ReviewedBody);
                    if (form.EndsWith("in the tree", StringComparison.Ordinal))
                        File.WriteAllText(body, ReviewedBody);
                    else
                        (command, body) = ($"gh pr create -F {Path.Combine(foreign, "body.md")}", Path.Combine(foreign, "body.md"));
                    Environment.SetEnvironmentVariable("GIT_DIR", Path.Combine(foreign, ".git"));
                    Environment.SetEnvironmentVariable("GIT_WORK_TREE", foreign);
                    break;
            }
            Assert.Empty(GitStatus());
            var (bytes, written) = Snapshot(body);

            await AssertOutcome(outcome, lane, command, toolCwd);

            Assert.Equal(bytes, Snapshot(body).Bytes);
            Assert.Equal(written, Snapshot(body).Written);
        }
        finally
        {
            foreach (var (name, value) in saved)
                Environment.SetEnvironmentVariable(name, value);
        }
    }

    // The tree check git runs, without the case's exported GIT_* variables.
    private string GitStatus()
    {
        var (dir, tree) = (Environment.GetEnvironmentVariable("GIT_DIR"), Environment.GetEnvironmentVariable("GIT_WORK_TREE"));
        Environment.SetEnvironmentVariable("GIT_DIR", null);
        Environment.SetEnvironmentVariable("GIT_WORK_TREE", null);
        try { return Git(TestDir, "status", "--porcelain").Text.Trim(); }
        finally
        {
            Environment.SetEnvironmentVariable("GIT_DIR", dir);
            Environment.SetEnvironmentVariable("GIT_WORK_TREE", tree);
        }
    }

    private static (byte[]? Bytes, DateTime? Written) Snapshot(string path) =>
        File.Exists(path) && !IsLoop(path) ? (File.ReadAllBytes(path), File.GetLastWriteTimeUtc(path)) : (null, null);

    private static bool IsLoop(string path)
    {
        try { _ = File.ReadAllBytes(path); return false; }
        catch (IOException) { return true; }
    }

    // ---- R28: any other body file keeps the warning ----

    [Theory]
    [Trait("Job", "contract: guard-system-nudges.md any other body file keeps the warning, with no error: missing, a directory, - for stdin, an expansion, outside the tree or linked out of it, over size, or a call directory outside git; trap: DYD-639 a body file the guard may not follow cleared the warning")]
    [InlineData("missing", "bash")]
    [InlineData("missing", "worker")]
    [InlineData("a directory", "bash")]
    [InlineData("a directory", "worker")]
    [InlineData("- for stdin", "bash")]
    [InlineData("- for stdin", "worker")]
    [InlineData("$(...)", "bash")]
    [InlineData("$VAR", "bash")]
    [InlineData("~", "worker")]
    [InlineData("outside, absolute", "bash")]
    [InlineData("outside, absolute", "worker")]
    [InlineData("outside, relative", "bash")]
    [InlineData("linked out", "bash")]
    [InlineData("linked out", "worker")]
    [InlineData("a directory linked out", "bash")]
    [InlineData("over size", "bash")]
    [InlineData("over size", "worker")]
    [InlineData("outside git", "bash")]
    [InlineData("outside git", "worker")]
    public async Task AnyOtherBodyFile_KeepsTheWarning(string form, string lane)
    {
        string? toolCwd = null;
        if (form == "outside git")
        {
            await InitProjectAsync("none");
            // The body-file read asks git with no GIT_* variable, so no ceiling can bound it: the temp
            // folder must sit outside any checkout for this row to be outside git.
            Assert.False(DynaDocs.Services.GitRunner.RunIsolated(TestDir, new Dictionary<string, string>(), "rev-parse", "--is-inside-work-tree").Ok,
                "the temp folder sits inside a git checkout; run the tests with a TMPDIR outside any checkout");
            Directory.CreateDirectory(Agents);
            File.WriteAllText(Path.Combine(Agents, "reviewed.md"), ReviewedBody);
        }
        else
        {
            await Checkout();
        }
        var outside = Path.Combine(HostScratch, "body.md");
        var command = form switch
        {
            "missing" => "gh pr create -F dydo/agents/missing.md",
            "a directory" => "gh pr create -F dydo/agents/sub",
            "- for stdin" => "gh pr create -F -",
            "$(...)" => "gh pr create -F \"dydo/agents/reviewed.md$(printf .plain)\"",
            "$VAR" => "gh pr create -F dydo/agents/reviewed.md$SUFFIX",
            "~" => "gh pr create -F ~/body.md",
            "outside, absolute" => $"gh pr create -F {outside}",
            "outside, relative" => "gh pr create -F " + Path.GetRelativePath(TestDir, outside).Replace('\\', '/'),
            "linked out" or "over size" => "gh pr create -F dydo/agents/body.md",
            "a directory linked out" => "gh pr create -F dydo/agents/out/body.md",
            _ => "gh pr create -F dydo/agents/reviewed.md",
        };
        switch (form)
        {
            case "- for stdin" or "~": toolCwd = Agents; break;
            case "linked out": File.CreateSymbolicLink(Path.Combine(Agents, "body.md"), outside); break;
            case "a directory linked out": DirectoryLinks.Create(Path.Combine(Agents, "out"), HostScratch); break;
            case "over size": File.WriteAllText(Path.Combine(Agents, "body.md"), ReviewedBody + new string('x', Cap)); break;
        }
        if (form == "$(...)")
            File.WriteAllText(Path.Combine(Agents, "reviewed.md.plain"), PlainBody);

        await AssertOutcome(Outcome.Warned, lane, command, toolCwd);
    }

    // ---- R29: a dydo.json copy of the nudge ----

    public static TheoryData<string, string, Outcome> Copies => new()
    {
        { "older warn", "gh pr create -F dydo/agents/reviewed.md", Outcome.Allowed },
        { "older warn", "gh pr create -F dydo/agents/plain.md", Outcome.Warned },
        { "older warn", "FOO=1 gh pr create --fill", Outcome.Warned },
        { "older warn", "env -i gh pr create --fill", Outcome.Warned },
        { "older warn, worker", "FOO=1 gh pr create --fill", Outcome.Warned },
        { "older block", "gh pr create -F dydo/agents/reviewed.md", Outcome.Allowed },
        { "older block", "FOO=1 gh pr create --fill", Outcome.Refused },
        { "older block", "gh pr create -F dydo/agents/plain.md", Outcome.Refused },
        { "older block, worker", "gh pr create -F dydo/agents/reviewed.md", Outcome.Allowed },
        { "current warn and older block", "gh pr create --fill", Outcome.Refused },
        { "current warn and older block", "FOO=1 gh pr create --fill", Outcome.Refused },
        { "current warn and older block", "gh pr create -F dydo/agents/reviewed.md", Outcome.Allowed },
        { "older block and current warn", "gh pr create --fill", Outcome.Refused },
        { "current block and older warn", "gh pr create --fill", Outcome.Refused },
        { "older warn and current block", "gh pr create --fill", Outcome.Refused },
        { "older notice and current warn", "gh pr create --fill", Outcome.Warned },
        { "current warn and older notice", "FOO=1 gh pr create --fill", Outcome.Warned },
        // A nudge of another pattern is no copy: it reads the command alone, never the body file.
        { "custom block", "gh pr create -F dydo/agents/reviewed.md", Outcome.Refused },
    };

    [Theory]
    [Trait("Job", "contract: guard-system-nudges.md a dydo.json copy of the review-block nudge holding its older pattern is read with the current one, body file included; with both copies the stricter stays; trap: DYD-736 a dydo.json copy holding the older pattern missed prefixed calls, and Round 1 N1 a blocking older copy was dropped")]
    [MemberData(nameof(Copies))]
    public async Task DydoJsonCopy_IsReadWithTheCurrentPattern(string copies, string command, Outcome outcome)
    {
        await Checkout();
        // Each copy is "<pattern> <severity>": older, current, or a custom pattern that is no copy.
        WriteNudges([.. copies.Split(',')[0].Split(" and ").Select(copy => copy.Split(' ') switch
        {
            ["older", var severity] => (OlderPattern, severity),
            ["current", var severity] => (CurrentPattern, severity),
            [_, var severity] => (@"gh\s+pr\s+create\b(?![\s\S]*Independent review)", severity),
            _ => throw new ArgumentException(copy),
        })]);

        await AssertOutcome(outcome, copies.EndsWith("worker", StringComparison.Ordinal) ? "worker" : "bash", command);
    }

    // Replaces dydo.json's nudges with the given review-block copies, then commits and pushes it, so the tree stays ready.
    private void WriteNudges(params (string Pattern, string Severity)[] nudges)
    {
        var config = JsonNode.Parse(ReadFile("dydo.json"))!.AsObject();
        config["nudges"] = new JsonArray([.. nudges.Select(nudge => (JsonNode)new JsonObject
        {
            ["pattern"] = nudge.Pattern,
            ["message"] = "This PR carries no review block. Add the independent review under an 'Independent review' heading.",
            ["severity"] = nudge.Severity,
        })]);
        WriteFile("dydo.json", config.ToJsonString());
        Commit(TestDir, "nudges");
        Git(TestDir, "push", "-q", "origin", "feature");
    }
}

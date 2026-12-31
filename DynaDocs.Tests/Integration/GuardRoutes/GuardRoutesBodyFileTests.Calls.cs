namespace DynaDocs.Tests.Integration.GuardRoutes;

using Dytest.TestTags;

public sealed partial class GuardRoutesBodyFileTests
{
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
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md the review-block nudge fires on gh pr create, not gh pr new, behind leading assignments and a bare env with -i, -u/--unset, -C/--chdir, -- and assignments; other prefixes slip past; trap: the nudge never fired for a gh pr create behind an assignment or env")]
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
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md a --body-file or -F file is read as that gh pr create's body, the last one as gh takes it, and clears only the call naming it; inline bodies keep the command-text check; trap: a --body-file carrying the PASS block still met the no-review warning")]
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
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md the body-file operand is read only when written plainly: bare or wholly inside one pair of quotes, of the allowed characters, between plain blanks, with no ., .. or empty name and no trailing separator; in bash a backslash keeps the warning; trap: R3-S1 a {repo} placeholder in the operand named a file gh would not open")]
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
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md a body file is read only for a lone gh pr create: any joined command, subshell, group, comment, leading assignment, env prefix, redirection, heredoc or here-string means it is not read (ruling Option A); trap: a chained call's file cleared the warning for another command's line")]
    [Trait("Job", "contract: guard-system-nudges.md a body file is read only for a lone gh pr create: any joined command, subshell, group, comment, leading assignment, env prefix, redirection, heredoc or here-string means it is not read (ruling DYD-731 Option A); trap: DYD-639 a chained call's file cleared the warning for another command's line")]
    [MemberData(nameof(LoneCalls))]
    public async Task BodyFile_IsReadOnlyForALoneCall(string lane, string command, Outcome outcome)
    {
        await Checkout();

        await AssertOutcome(outcome, lane, command);
    }

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md the file is read by an absolute path and a relative one alike, only when the gh pr create is the only command on the line")]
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
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md no word in the line may expand, by the spec's bash and PowerShell lists; single-quoted text stays read in either shell")]
    [Trait("Job", "contract: guard-system-nudges.md no word in the line may expand, by the spec's bash and PowerShell lists; single-quoted text stays read in either shell")]
    [MemberData(nameof(Expansions))]
    public async Task AnExpandingWord_KeepsTheWarning(string lane, string command, Outcome outcome)
    {
        await Checkout();

        await AssertOutcome(outcome, lane, command);
    }
}

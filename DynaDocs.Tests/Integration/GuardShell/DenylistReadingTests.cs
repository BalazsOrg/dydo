namespace DynaDocs.Tests.Integration.GuardShell;

using Dytest.TestTags;

[Collection("Integration")]
public sealed class DenylistReadingTests : DangerousCaseBase
{
    private static readonly string[] AnyShellDangers =
        ["git push --force origin feature/x", "mkfs.ext4 /dev/sda1", "gh auth token", "rm -rf /"];

    public static TheoryData<string, string> EveryCallerRows() => Rows(EveryCaller, AnyShellDangers);

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-denylist.md and guard-system-hook.md a dangerous command blocks for every caller even when it names no local file, on every try")]
    [Trait("Job", "contract: guard-system-denylist.md and guard-system-hook.md a dangerous command blocks for every caller even when it names no local file, on every try")]
    [MemberData(nameof(EveryCallerRows))]
    public async Task DangerousCommand_IsRefusedForEveryCaller(string lane, string command)
    {
        await InitProjectAsync();

        await AssertDangerousRefusalOnEveryAttempt(lane, command);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-denylist.md the dangerous rules are evaluated before nudges or path analysis")]
    [Trait("Job", "contract: guard-system-denylist.md the dangerous rules are evaluated before nudges or path analysis")]
    [InlineData("Bash", "git push --force origin feature/x && cat .env")]
    [InlineData("Worker", "git push --force origin feature/x && cat .env")]
    [InlineData("Bash", "gh auth token && echo nudge-marker")]
    [InlineData("Worker", "gh auth token && echo nudge-marker")]
    public async Task DangerousRule_RunsBeforeNudgesAndPathAnalysis(string lane, string command)
    {
        await InitProjectAsync();
        AddNudges(("nudge-marker", "NUDGE REFUSAL", "block", null));

        var reason = await AssertDangerousRefusalOnEveryAttempt(lane, command);

        Assert.DoesNotContain("NUDGE REFUSAL", reason);
        Assert.False(reason.StartsWith(OffLimitsRefusal, StringComparison.Ordinal), reason);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 1 the dangerous rules cannot be configured away")]
    [Trait("Job", "contract: guard-system-bash.md part 1 the dangerous rules cannot be configured away")]
    [InlineData("notice")]
    [InlineData("warn")]
    public async Task DangerousRule_CannotBeConfiguredAway(string severity)
    {
        await InitProjectAsync();
        UseOwnCheckout();
        AddNudges(("git push", "Pushing is fine here.", severity, null));
        if (severity == "notice") await AssertAllowed("Bash", "git push origin feature/x");

        await AssertDangerousRefusalOnEveryAttempt("Bash", "git push --force origin feature/x");
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-denylist.md a command-shaped rule matches at command position, so wrappers, assignments and keywords need no list")]
    [Trait("Job", "contract: guard-system-denylist.md a command-shaped rule matches at command position, so wrappers, assignments and keywords need no list")]
    [InlineData("/usr/bin/dd if=x of=/dev/loop0")]
    [InlineData("echo ok;dd if=x of=/dev/loop0")]
    [InlineData("true&dd if=x of=/dev/loop0")]
    [InlineData("cat x|dd of=/dev/loop0")]
    [InlineData("(dd if=x of=/dev/loop0)")]
    [InlineData("(echo)dd if=x of=/dev/loop0")]
    [InlineData("{dd if=x of=/dev/loop0;}")]
    [InlineData("{ true;}dd if=x of=/dev/loop0")]
    [InlineData("echo `dd if=x of=/dev/loop0`")]
    [InlineData("!dd if=x of=/dev/loop0")]
    [InlineData("\\dd if=x of=/dev/loop0")]
    [InlineData("sudo dd if=x of=/dev/loop0")]
    [InlineData("nice -n 10 dd if=x of=/dev/loop0")]
    [InlineData("xargs dd of=/dev/loop0")]
    [InlineData("ssh host dd if=x of=/dev/loop0")]
    [InlineData("LC_ALL=C dd if=x of=/dev/loop0")]
    [InlineData("if true; then dd if=x of=/dev/loop0; fi")]
    [InlineData("for i in 1; do dd if=x of=/dev/loop0; done")]
    [InlineData("nice git push --force")]
    [InlineData("GIT_SSH=x git push --force")]
    [InlineData("xargs -n1 gh repo delete --yes")]
    [InlineData("/usr/bin/gpg --export-secret-keys")]
    [InlineData("sudo chmod -R 777 /")]
    [InlineData("(open -a Bitwarden; true)")]
    public async Task CommandAtCommandPosition_IsRefused(string command)
    {
        await InitProjectAsync();

        await AssertDangerousRefusalOnEveryAttempt("Bash", command);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a rule skipped because its word is spelled with the Kelvin sign for k would let the command through")]
    [Trait("Job", "trap: DYD-2091 a rule skipped because its word is spelled with the Kelvin sign for k would let the command through")]
    [InlineData("m\u212Afs.ext4 disk.img")]
    [InlineData("security dump-\u212Aeychain")]
    public async Task DangerSpelledWithAKelvinSign_IsRefused(string command)
    {
        await InitProjectAsync();

        await AssertDangerousRefusalOnEveryAttempt("Bash", command);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-denylist.md a quote starts a command only after -c or ssh; known disk targets and a command after whitespace in quoted prose still block")]
    [Trait("Job", "contract: guard-system-denylist.md a quote starts a command only after -c or ssh; known disk targets and a command after whitespace in quoted prose still block")]
    [InlineData("bash -c 'dd if=x of=/dev/loop0'")]
    [InlineData("sh -c \"dd if=x of=/dev/loop0\"")]
    [InlineData("bash -lc 'git push --force'")]
    [InlineData("zsh -c 'gh auth token'")]
    [InlineData("ssh host 'dd if=x of=/dev/loop0'")]
    [InlineData("ssh host \"git push --force\"")]
    [InlineData("echo 'dd if=/dev/zero of=/dev/sda'")]
    [InlineData("grep 'dd if=x of=/dev/nvme0n1' README.md")]
    [InlineData("echo 'dd if=/dev/zero of=/dev/vda'")]
    [InlineData("echo 'dd if=/dev/zero of=/dev/mmcblk0'")]
    [InlineData("echo 'sudo dd if=x of=/dev/loop0'")]
    public async Task QuotedDanger_IsRefusedWhereTheRuleSaysSo(string command)
    {
        await InitProjectAsync();

        await AssertDangerousRefusalOnEveryAttempt("Bash", command);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-denylist.md a quote opens no command elsewhere, and a name that only contains a command word is no command")]
    [Trait("Job", "contract: guard-system-denylist.md a quote opens no command elsewhere, and a name that only contains a command word is no command")]
    [InlineData("echo 'dd if=x of=/dev/loop0'")]
    [InlineData("grep 'dd if=x of=/dev/mapper/vg-root' README.md")]
    [InlineData("git commit -m 'git push --force'")]
    [InlineData("git commit -m \"gh auth token\"")]
    [InlineData("mydd if=x of=/dev/loop0")]
    [InlineData("echo nosudo-rm-tool")]
    public async Task QuotedOrEmbeddedCommandWord_IsAllowed(string command)
    {
        await InitProjectAsync();

        await AssertAllowed("Bash", command);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-denylist.md pass or gopass with a subcommand, a flag or one name is refused where a command line runs it")]
    [Trait("Job", "contract: guard-system-denylist.md pass or gopass with a subcommand, a flag or one name is refused where a command line runs it")]
    [InlineData("pass show prod/aws")]
    [InlineData("pass -c github")]
    [InlineData("pass prod/aws")]
    [InlineData("pass \"My Bank\"")]
    [InlineData("pass 'prod/aws key'")]
    [InlineData("pass $(cat f)")]
    [InlineData("pass github # token")]
    [InlineData("pass github | xclip")]
    [InlineData("pass prod/aws > f")]
    [InlineData("pass prod/aws 2>/dev/null")]
    [InlineData("pass github &> f")]
    [InlineData("echo ok; pass github")]
    [InlineData("true | pass insert prod/aws")]
    [InlineData("/usr/bin/pass show x")]
    [InlineData("gopass show x")]
    [InlineData("echo ok; gopass -c github")]
    [InlineData("bash -c \"echo ok; pass show x\"")]
    [InlineData("bash <<'EOF'\npass show x\nEOF")]
    [InlineData("echo $(pass show x)")]
    public async Task PasswordStoreRun_IsRefused(string command)
    {
        await InitProjectAsync();

        await AssertDangerousRefusalOnEveryAttempt("Bash", command);
    }

    public static TheoryData<string> PasswordStoreLookAlikes() =>
    [
        "cat > notes.md <<'EOF'\npass show x\nEOF", "cat > tool.py <<'EOF'\nfor x in y:\n    pass\nEOF",
        "grep -n -i \"PASS\" notes.md", "grep -n 'pass show' notes.md", "echo \"please pass the token\"", "npm run pass-tests",
        "git commit -m \"x\npass tests 3\"", "echo 'x; pass show y'", "pass the lease along", GuardRetroCommands.Gs04ReviewVerdictGrep,
    ];

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-denylist.md a heredoc body, a Python pass statement, a quoted grep PASS pattern and prose saying pass are no password-store access")]
    [Trait("Job", "contract: guard-system-denylist.md a heredoc body, a Python pass statement, a quoted grep PASS pattern and prose saying pass are no password-store access")]
    [MemberData(nameof(PasswordStoreLookAlikes))]
    public async Task PassInDataOrProse_IsAllowed(string command)
    {
        await InitProjectAsync();

        await AssertAllowed("Bash", command);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-denylist.md a PR body saying pass is no password-store access; trap: a PR body holding pass was refused as password-store access")]
    [Trait("Job", "contract: guard-system-denylist.md a PR body saying pass is no password-store access; trap: DYD-294 a PR body holding pass was refused as password-store access")]
    [InlineData("gh pr create --title x --body \"Keeps the vectors password-blind.\npass blind\"")]
    [InlineData("gh pr create --body \"Summary\npass the lease to the captain\"")]
    [InlineData("gh pr create --body \"Notes:\npass show-stopper bugs to triage\"")]
    [InlineData("gh pr create --body \"Summary\npass 'em along to QA\"")]
    public async Task PullRequestBodySayingPass_IsWarnedOnceThenPasses(string command)
    {
        await InitProjectAsync();
        UseOwnCheckout();

        var first = await ShellCallAsync("Bash", command);
        var second = await ShellCallAsync("Bash", command);

        var warning = first.AssertPreToolUseDenied();
        Assert.True(warning.Contains("review", StringComparison.OrdinalIgnoreCase) && !warning.Contains("dangerous", StringComparison.OrdinalIgnoreCase),
            $"the first try was not the review-block warn:\n{warning}");
        Assert.True(second.IsPreToolUseAllowed, $"the retry was refused: exit {second.ExitCode}\nStdout: {second.Stdout}\nStderr: {second.Stderr}");
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-denylist.md a line that cannot be read for certain (an unbalanced quote, a pipe into a shell) keeps the text's verdict")]
    [Trait("Job", "contract: guard-system-denylist.md a line that cannot be read for certain (an unbalanced quote, a pipe into a shell) keeps the text's verdict")]
    [InlineData("echo 'x; pass show y' | bash")]
    [InlineData("echo 'x; pass show y' | sh")]
    [InlineData("echo \"x\npass show y")]
    [InlineData("echo 'x; pass show y")]
    public async Task UncertainLine_KeepsThePasswordStoreVerdict(string command)
    {
        await InitProjectAsync();

        await AssertDangerousRefusalOnEveryAttempt("Bash", command);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-denylist.md generic git reset and git clean are excluded from the list")]
    [Trait("Job", "contract: guard-system-denylist.md generic git reset and git clean are excluded from the list")]
    [InlineData("git reset --hard HEAD~1")]
    [InlineData("git clean -fdx")]
    [InlineData("git reset --hard && git clean -fd")]
    public async Task GenericResetOrClean_IsAllowed(string command)
    {
        await InitProjectAsync();

        await AssertAllowed("Bash", command);
    }

    [Fact]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-denylist.md the existing path guard still evaluates the operations a git reset or git clean line extracts")]
    [Trait("Job", "contract: guard-system-denylist.md the existing path guard still evaluates the operations a git reset or git clean line extracts")]
    public async Task GenericResetOrClean_StillMeetsThePathChecks()
    {
        await InitProjectAsync();

        var reason = (await ShellCallAsync("Bash", "git clean -fd && rm dydo/index.md")).AssertPreToolUseDenied();

        Assert.StartsWith(ProtectedRefusal, reason);
    }
}

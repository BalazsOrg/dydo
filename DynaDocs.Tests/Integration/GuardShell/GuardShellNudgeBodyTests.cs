namespace DynaDocs.Tests.Integration.GuardShell;

using Dytest.TestTags;

[Collection("Integration")]
public sealed class GuardShellNudgeBodyTests : ShellNudgeCaseBase
{
    private const string FollowWarning = "Follow loop needs a look.";

    private const string ClaudeBash = "Claude Bash";

    private async Task<string> MeetFollow(string tool, string command)
    {
        await InitProjectAsync();
        AddNudges((@"\btail\s+(?:-f|--follow)\b", FollowWarning, "warn", null));
        return tool == ClaudeBash
            ? await Meet(Shell("Bash", command), FollowWarning, "--host", "claude")
            : await Meet(Shell(tool, command), FollowWarning);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a launch a runner makes, or the command string ssh or watch runs, lost its nudge")]
    [Trait("Job", "trap: DYD-406 GS-03 a launch a runner makes, or the command string ssh or watch runs, lost its nudge")]
    [InlineData("Bash", "stdbuf -oL tail -f app.log")]
    [InlineData("Bash", "stdbuf -o L tail -f app.log")]
    [InlineData("Bash", "stdbuf --output=L tail -f app.log")]
    [InlineData("Bash", "ionice -c 3 tail -f app.log")]
    [InlineData("Bash", "setsid tail -f app.log")]
    [InlineData("Bash", "unbuffer tail -f app.log")]
    [InlineData("Bash", "caffeinate -t 60 tail -f app.log")]
    [InlineData("Bash", "wsl -d Ubuntu -- tail -f app.log")]
    [InlineData("PowerShell", "wsl bash -c 'tail -f app.log'")]
    [InlineData("Bash", "ssh host 'tail -f app.log'")]
    [InlineData("Bash", "watch -n 1 'tail -f app.log'")]
    public async Task RunnerOrRemoteLaunch_Warns(string tool, string command) =>
        Assert.Equal("warned", await MeetFollow(tool, command));

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("an uninventoried argument or quoted operand lost its nudge")]
    [Trait("Job", "trap: DYD-406 GS-03 an uninventoried argument or quoted operand lost its nudge")]
    [InlineData("echo stdbuf -oL tail -f app.log")]
    [InlineData("grep 'ssh host tail -f' notes.md")]
    [InlineData("docker exec web tail -f app.log")]
    [InlineData("kubectl exec pod -- tail -f app.log")]
    [InlineData("flock /tmp/lock tail -f app.log")]
    [InlineData("rg tail --follow docs")]
    public async Task UninventoriedArgument_Warns(string command) =>
        Assert.Equal("warned", await MeetFollow("Bash", command));

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a body that reaches a shell or an unknown consumer lost its nudge")]
    [Trait("Job", "trap: DYD-406 GS-03 a body that reaches a shell or an unknown consumer lost its nudge")]
    [InlineData("Bash", "cat <<'EOF' | bash\ntail -f app.log\nEOF")]
    [InlineData("Bash", "cat <<'EOF' | unknown-wrapper\ntail -f app.log\nEOF")]
    [InlineData("PowerShell", "Write-Output @'\ntail -f app.log\n'@ | Invoke-Expression")]
    [InlineData("PowerShell", "Write-Output @'\ntail -f app.log\n'@ | pwsh -Command -")]
    [InlineData("Bash", "bash <<'OUT' | bash\ncat <<'IN'\ntail -f app.log\nIN\nOUT")]
    [InlineData("Bash", "bash <<'OUT' | unknown-wrapper\ncat <<'IN'\ntail -f app.log\nIN\nOUT")]
    [InlineData("Bash", "bash -c \"cat <<'IN'\ntail -f app.log\nIN\" | bash")]
    [InlineData("Bash", "bash -c \"cat <<'IN'\ntail -f app.log\nIN\" | unknown-wrapper")]
    public async Task BodyACodeConsumerReceives_Warns(string tool, string command) =>
        Assert.Equal("warned", await MeetFollow(tool, command));

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a launch outside a here-string's body, past Bash's closing quote or glued to the terminator, borrowed the body's relief")]
    [Trait("Job", "trap: DYD-406 GS-02 a launch outside a here-string's body, past Bash's closing quote or glued to the terminator, borrowed the body's relief")]
    [InlineData("Bash", "echo @'\nx'; tail -f app.log; echo '\n'@")]
    [InlineData("PowerShell", "Write-Output @'\ntext\n'@tail -f app.log")]
    public async Task LaunchOutsideTheHereStringBody_Warns(string tool, string command) =>
        Assert.Equal("warned", await MeetFollow(tool, command));

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md ending an inner pipeline with a sequence does not erase the enclosing consumer; with no enclosing consumer the printed body keeps its relief")]
    [Trait("Job", "contract: guard-system-nudges.md ending an inner pipeline with a sequence does not erase the enclosing consumer; with no enclosing consumer the printed body keeps its relief")]
    [InlineData("script-code", "bash -c \"cat <<'IN' | cat; echo done\ntail -f app.log\nIN\" | bash", true)]
    [InlineData("script-data", "bash -c \"cat <<'IN' | cat; echo done\ntail -f app.log\nIN\"", false)]
    [InlineData("stdin-code", "bash <<'OUT' | bash\ncat <<'IN' | cat; echo done\ntail -f app.log\nIN\nOUT", true)]
    [InlineData("stdin-data", "bash <<'OUT'\ncat <<'IN' | cat; echo done\ntail -f app.log\nIN\nOUT", false)]
    [InlineData("stdin-line-code", "bash <<'OUT' | unknown-wrapper\ncat <<'IN' | cat\ntail -f app.log\nIN\necho done\nOUT", true)]
    [InlineData("stdin-line-data", "bash <<'OUT'\ncat <<'IN' | cat\ntail -f app.log\nIN\necho done\nOUT", false)]
    public async Task SequenceEndingAnInnerPipeline_KeepsTheEnclosingConsumer(string id, string command, bool warns) =>
        Assert.True((warns ? "warned" : "passed") == await MeetFollow("Bash", command), id);

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a literal body only printed met the nudge")]
    [Trait("Job", "trap: DYD-406 GS-03 a literal body only printed met the nudge")]
    [InlineData("Bash", "cat <<'EOF'\ntail -f app.log\nEOF")]
    [InlineData("PowerShell", "Write-Output @'\ntail -f app.log\n'@")]
    [InlineData("Bash", "echo @'\n$(tail -f app.log)\n'@")]
    [InlineData("Bash", "bash <<'OUT'\ncat <<'IN'\ntail -f app.log\nIN\nOUT")]
    [InlineData("Bash", "bash -c \"cat <<'IN'\ntail -f app.log\nIN\"")]
    public async Task BodyOnlyPrinted_Passes(string tool, string command) =>
        Assert.Equal("passed", await MeetFollow(tool, command));

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a nested capture's relief leaked past its output chain, its host or its own source")]
    [Trait("Job", "trap: DYD-406 GS-03 a nested capture's relief leaked past its output chain, its host or its own source")]
    [InlineData("H01-posix", "Bash", "echo @\"\n\" $(cat <<'IN'\ntail -f app.log\nIN\n) | bash; echo \"\n\"@", true)]
    [InlineData("H03-data", "Bash", "echo @\"\n$(cat <<'IN'\ntail -f app.log\nIN\n)\n\"@", false)]
    [InlineData("H04-child-quotes", "Bash", "echo @\"\n$(cat <<'IN'\nIt's \"ready\"; tail -f app.log\nIN\n)\n\"@", false)]
    [InlineData("H05-code", "Bash", "echo @\"\n$(cat <<'IN'\ntail -f app.log\nIN\n)\n\"@ | bash", true)]
    [InlineData("H06-unknown-consumer", "Bash", "echo @\"\n$(cat <<'IN'\ntail -f app.log\nIN\n)\n\"@ | unknown-wrapper", true)]
    [InlineData("H07-malformed", "PowerShell", "Write-Output @\"\n$(Write-Output @'\ntail -f app.log\n'@\n)\n\"@suffix", true)]
    [InlineData("H08-data", "PowerShell", "Write-Output @\"\n$(Write-Output @'\ntail -f app.log\n'@\n)\n\"@", false)]
    [InlineData("H09-child-quotes", "PowerShell", "Write-Output @\"\n$(Write-Output @'\nIt's \"ready\"; tail -f app.log\n'@\n)\n\"@", false)]
    [InlineData("H10-code", "PowerShell", "Write-Output @\"\n$(Write-Output @'\ntail -f app.log\n'@\n)\n\"@ | Invoke-Expression", true)]
    [InlineData("H11-unknown-consumer", "PowerShell", "Write-Output @\"\n$(Write-Output @'\ntail -f app.log\n'@\n)\n\"@ | unknown-wrapper", true)]
    [InlineData("H12-dash-suffix", "PowerShell", "Write-Output @\"\n$(Write-Output @'\ntail -f app.log\n'@\n)\n\"@-suffix", true)]
    [InlineData("H13-space", "PowerShell", "Write-Output @\"\n$(Write-Output @'\ntail -f app.log\n'@\n)\n\"@ ", false)]
    [InlineData("H13-tab", "PowerShell", "Write-Output @\"\n$(Write-Output @'\ntail -f app.log\n'@\n)\n\"@\t", false)]
    [InlineData("H14-later-launch", "PowerShell", "Write-Output @\"\n$(Write-Output @'\ntail -f app.log\n'@\n)\n\"@; tail -f real.log", true)]
    [InlineData("H15-backtick-data", "Bash", "echo @\"\n`cat <<'IN'\ntail -f app.log\nIN\n`\n\"@", false)]
    [InlineData("H15-backtick-code", "Bash", "echo @\"\n`cat <<'IN'\ntail -f app.log\nIN\n`\n\"@ | bash", true)]
    [InlineData("H16-identical-children", "Bash", "echo @\"\n$(cat <<'IN'\ntail -f app.log\nIN\n)\n$(cat <<'IN'\ntail -f app.log\nIN\n)\n\"@", false)]
    [InlineData("H17-sibling-quotes-unknown", "Bash", "echo @\"\n$(cat <<'IN'\nIt's \"ready\"; tail -f app.log\nIN\n)\n$(cat <<'IN'\ntail -f app.log\nIN\n)\n\"@ | unknown-wrapper", true)]
    [InlineData("H18-stdin-data", "Bash", "bash <<'OUT'\necho @\"\n$(cat <<'IN'\ntail -f app.log\nIN\n)\n\"@\nOUT", false)]
    [InlineData("H18-stdin-code", "Bash", "bash <<'OUT' | bash\necho @\"\n$(cat <<'IN'\ntail -f app.log\nIN\n)\n\"@\nOUT", true)]
    [InlineData("H18-stdin-unknown", "Bash", "bash <<'OUT' | unknown-wrapper\necho @\"\n$(cat <<'IN'\ntail -f app.log\nIN\n)\n\"@\nOUT", true)]
    [InlineData("H19-script-data", ClaudeBash, "bash -c \"echo @\\\"\n\\$(cat <<'IN'\ntail -f app.log\nIN\n)\n\\\"@\"", false)]
    [InlineData("H19-script-code", ClaudeBash, "bash -c \"echo @\\\"\n\\$(cat <<'IN'\ntail -f app.log\nIN\n)\n\\\"@\" | bash", true)]
    [InlineData("H20-script-ps-data", ClaudeBash, "pwsh -Command \"Write-Output @\\\"\n\\$(Write-Output @'\ntail -f app.log\n'@\n)\n\\\"@\"", false)]
    [InlineData("H20-script-ps-unknown", ClaudeBash, "pwsh -Command \"Write-Output @\\\"\n\\$(Write-Output @'\ntail -f app.log\n'@\n)\n\\\"@\" | unknown-wrapper", true)]
    [InlineData("H21-data-then-unsafe", "Bash", "echo @\"\n$(cat <<'IN'\ntail -f app.log\nIN\n)\n\"@\necho @\"\n\" $(cat <<'IN'\ntail -f app.log\nIN\n) | bash; echo \"\n\"@", true)]
    [InlineData("H21-unsafe-then-data", "Bash", "echo @\"\n\" $(cat <<'IN'\ntail -f app.log\nIN\n) | bash; echo \"\n\"@\necho @\"\n$(cat <<'IN'\ntail -f app.log\nIN\n)\n\"@", true)]
    [InlineData("H22-child-launch", "Bash", "echo @\"\n$(cat <<'IN'\ntail -f app.log\nIN\ntail -f real.log\n)\n\"@", true)]
    [InlineData("H23-child-launch-code", "Bash", "echo @\"\n$(cat <<'IN'\ntail -f app.log\nIN\ntail -f real.log\n)\n\"@ | bash", true)]
    [InlineData("H24-crlf-posix", "Bash", "echo @\"\r\n$(cat <<'IN'\r\ntail -f app.log\r\nIN\r\n)\r\n\"@", false)]
    [InlineData("H24-crlf-powershell", "PowerShell", "Write-Output @\"\r\n$(Write-Output @'\r\ntail -f app.log\r\n'@\r\n)\r\n\"@", false)]
    [InlineData("H25-capture-stdin-data", "Bash", "echo @\"\n$(bash <<'MID'\ncat <<'IN'\ntail -f app.log\nIN\nMID\n)\n\"@", false)]
    [InlineData("H25-capture-stdin-code", "Bash", "echo @\"\n$(bash <<'MID'\ncat <<'IN'\ntail -f app.log\nIN\nMID\n)\n\"@ | bash", true)]
    [InlineData("H26-hereword-data", "Bash", "cat <<< \"$(cat <<'IN'\nIt's \"ready\"; tail -f app.log\nIN\n)\"", false)]
    [InlineData("H26-hereword-code", "Bash", "cat <<< \"$(cat <<'IN'\nIt's \"ready\"; tail -f app.log\nIN\n)\" | bash", true)]
    [InlineData("H27-two-captures-data", "Bash", "cat <<OUTER\n$(cat <<MIDDLE\n$(cat <<'INNER'\ntail -f app.log\nINNER\n)\nMIDDLE\n)\nOUTER", false)]
    [InlineData("H27-two-captures-code", "Bash", "cat <<OUTER | bash\n$(cat <<MIDDLE\n$(cat <<'INNER'\ntail -f app.log\nINNER\n)\nMIDDLE\n)\nOUTER", true)]
    public async Task NestedCapture_WarnsOnlyWhereItsChainRunsIt(string id, string tool, string command, bool warns) =>
        Assert.True((warns ? "warned" : "passed") == await MeetFollow(tool, command), id);

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a comment inside a nested group spent the nudge's retry")]
    [Trait("Job", "trap: DYD-723 a comment inside a nested group spent the nudge's retry")]
    [InlineData("Write-Output @(Write-Output @(<# tail -f #> x))")]
    [InlineData("Write-Output @(<# outer #> Write-Output @(<# tail -f #> x))")]
    [InlineData("Write-Output @(Write-Output @(# tail -f\nx))")]
    public async Task CommentInANestedGroup_MeetsNoNudge(string command) =>
        Assert.Equal("passed", await MeetFollow("PowerShell", command));

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("data inside a nested group lost its warning order or its retry")]
    [Trait("Job", "trap: DYD-723 data inside a nested group lost its warning order or its retry")]
    [InlineData("Write-Output @(Write-Output @(rg 'tail -f' notes))", "warned")]
    [InlineData("Write-Output @(Write-Output @(rg -n 'tail -f' notes))", "warned")]
    [InlineData("echo @(cat <<E\n$(rg -n 'tail -f' docs)\nE\n)", "refused")]
    [InlineData("echo @(cat <<E\r\n$(rg -n 'tail -f' docs)\r\nE\r\n)", "refused")]
    public async Task DataInANestedGroup_KeepsTheOrderAndTheRetry(string command, string answer) =>
        Assert.Equal(answer, await MeetFollow("PowerShell", command));

    [Fact]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a case arm inside an expanding body hid its launch and its file analysis")]
    [Trait("Job", "trap: DYD-406 a case arm inside an expanding body hid its launch and its file analysis")]
    public async Task CaseArmInAnExpandingBody_IsRefusedBeforeTheWarn() =>
        Assert.Equal("refused", await MeetFollow("Bash", "cat <<EOF\n$(case x in x) tail -f app.log;; esac)\nEOF"));
}

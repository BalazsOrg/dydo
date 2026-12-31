namespace DynaDocs.Tests.Integration.GuardRoutes;

using Dytest.TestTags;

public sealed partial class GuardPrCallCountTests
{
    // ---- R04: data versus substitutions ----

    public static TheoryData<Lane, string, Count> DataAndSubstitutions => new()
    {
        { Lane.Bash, "git commit -m \"gh pr create --fill\"", Count.NotCounted },
        { Lane.Bash, "grep -rn \"gh pr ready 12\" .", Count.NotCounted },
        { Lane.Bash, "git status # reminder; gh pr ready 12", Count.NotCounted },
        { Lane.Bash, "cat <<'EOF'\ngh pr ready 12\nEOF", Count.NotCounted },
        { Lane.Bash, "cat <<EOF\ngh pr ready 12\nEOF", Count.NotCounted },
        { Lane.Bash, "cat <<'EOF'\n$(gh pr ready 12)\nEOF", Count.NotCounted },
        { Lane.Bash, "echo '$(gh pr ready 12)'", Count.NotCounted },
        { Lane.Bash, "echo '`gh pr ready 12`'", Count.NotCounted },
        { Lane.Bash, "echo $(gh pr ready 12)", Count.Counted },
        { Lane.Bash, "git commit -m \"$(gh pr ready 12)\"", Count.Counted },
        { Lane.Bash, "echo `gh pr ready 12`", Count.Counted },
        { Lane.Bash, "git commit -m \"`gh pr ready 12`\"", Count.Counted },
        { Lane.Bash, "cat <<EOF\n$(gh pr ready 12)\nEOF", Count.Counted },
        { Lane.PowerShell, "Write-Output \"$(gh pr ready 12)\"", Count.Counted },
        { Lane.PowerShell, "Write-Output '$(gh pr ready 12)'", Count.NotCounted },
        { Lane.PowerShell, "Write-Host \"`gh pr ready 12`\"", Count.NotCounted },
        { Lane.PowerShell, "Write-Output @'\ngh pr ready 12\n'@", Count.NotCounted },
        { Lane.PowerShell, "Write-Output 'x' # note; gh pr ready 12", Count.NotCounted },
        { Lane.PowerShell, "Write-Output 'x' <# note; #> ; gh pr ready 12", Count.Counted },
        { Lane.PowerShell, "Write-Output 'x' <# note; gh pr ready 12 #>", Count.NotCounted },
    };

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md PR-ready check, quoted text, comments and heredoc bodies are data; a command substitution runs wherever its shell expands it")]
    [Trait("Job", "contract: guard-system-enforcement.md PR-ready check, quoted text, comments and heredoc bodies are data; a command substitution runs wherever its shell expands it")]
    [MemberData(nameof(DataAndSubstitutions))]
    public Task QuotedCall_IsData_ButASubstitutionRuns(Lane lane, string line, Count count) => AssertCount(lane, line, count);

    // ---- R05: wrappers refused unread ----

    public static TheoryData<Lane, string, Count> Wrappers => new()
    {
        { Lane.Bash, "pwsh -Command \"gh pr ready 12\"", Count.Wrapped },
        { Lane.Bash, "powershell -c \"gh pr create --fill\"", Count.Wrapped },
        { Lane.Bash, "bash -c 'gh pr ready 12'", Count.Wrapped },
        { Lane.Bash, "sh -c 'gh pr ready 12'", Count.Wrapped },
        { Lane.Bash, "zsh -c 'gh pr ready 12'", Count.Wrapped },
        { Lane.Bash, "dash -c 'gh pr ready 12'", Count.Wrapped },
        { Lane.Bash, "ksh -c 'gh pr ready 12'", Count.Wrapped },
        { Lane.Bash, "cmd /c gh pr ready 12", Count.Wrapped },
        { Lane.Bash, "cmd /k gh pr ready 12", Count.Wrapped },
        { Lane.Bash, "eval \"gh pr ready 12\"", Count.Wrapped },
        { Lane.PowerShell, "iex 'gh pr ready 12'", Count.Wrapped },
        { Lane.PowerShell, "Invoke-Expression 'gh pr ready 12'", Count.Wrapped },
        { Lane.Bash, "env -S 'gh pr ready 12'", Count.Wrapped },
        { Lane.Bash, "env --split-string='gh pr ready 12'", Count.Wrapped },
        { Lane.Bash, "ssh build-host gh pr ready 12", Count.Wrapped },
        { Lane.Bash, "watch gh pr ready 12", Count.Wrapped },
        { Lane.Bash, "bash -c \"pwsh -Command 'gh pr ready 12'\"", Count.Wrapped },
        { Lane.Bash, "pwsh -EncodedCommand " + EncodedGhPrReady, Count.Wrapped },
        { Lane.Bash, "powershell.exe -ec " + EncodedGitStatus, Count.Wrapped },
        { Lane.PowerShell, "pwsh -enc " + EncodedGitStatus, Count.Wrapped },
        { Lane.Bash, "bash -c 'gh pr view 12'", Count.NotCounted },
        { Lane.Bash, "pwsh -Command \"git status\"", Count.NotCounted },
        { Lane.Bash, "eval \"git status\"", Count.NotCounted },
        { Lane.Bash, "ssh build-host ls", Count.NotCounted },
        { Lane.Bash, "watch git status", Count.NotCounted },
        { Lane.Bash, "env -S 'gh pr view 12'", Count.NotCounted },
    };

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md PR-ready check, a wrapper whose command string makes a PR call, and any -EncodedCommand, is refused unread, asking to run gh directly")]
    [Trait("Job", "contract: guard-system-enforcement.md PR-ready check, a wrapper whose command string makes a PR call, and any -EncodedCommand, is refused unread, asking to run gh directly")]
    [MemberData(nameof(Wrappers))]
    public Task WrappedCall_IsRefusedUnread(Lane lane, string line, Count count) => AssertCount(lane, line, count);

    // ---- R06: lines the check cannot finish ----

    public static TheoryData<Lane, string, Count> UnfinishedLines => new()
    {
        { Lane.Bash, "gh pr create --title \"unfinished", Count.Unreadable },
        { Lane.Bash, EchoCase + " && gh pr ready 12", Count.Unreadable },
        { Lane.Bash, EchoCase + "; gh pr view 12", Count.Unreadable },
        { Lane.Bash, EchoCase + "; /usr/bin/GH.EXE --version", Count.Unreadable },
        { Lane.Bash, EchoCase + "; pwsh -NoProfile -File x.ps1", Count.Unreadable },
        { Lane.Bash, EchoCase + "; PowerShell.exe -File x.ps1", Count.Unreadable },
        { Lane.Bash, EchoCase, Count.NotCounted },
        { Lane.Bash, EchoCase + "; echo ghost", Count.NotCounted },
        { Lane.Bash, "echo \"unfinished gh", Count.NotCounted },
        { Lane.Bash, "arch=\"$(case \"$(uname -m)\" in\n  x86_64) echo amd64;;\n  *) echo other;;\nesac)\"\necho \"$arch\"", Count.NotCounted },
    };

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md PR-ready check, a line it cannot finish is refused when it holds a partial call or a nested part and gh, pwsh or powershell; else it makes no call; trap: an unreadable line without a gh word was refused as a PR call")]
    [Trait("Job", "contract: guard-system-enforcement.md PR-ready check, a line it cannot finish is refused when it holds a partial call or a nested part and gh, pwsh or powershell; else it makes no call; trap: DYD-515 an unreadable line without a gh word was refused as a PR call")]
    [MemberData(nameof(UnfinishedLines))]
    public Task UnfinishedLine_IsRefusedOnlyWhenItMayHideACall(Lane lane, string line, Count count) => AssertCount(lane, line, count);

    // ---- R07: aliases, functions and other programs ----

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md PR-ready check, aliases, functions and other programs are not followed")]
    [Trait("Job", "contract: guard-system-enforcement.md PR-ready check, aliases, functions and other programs are not followed")]
    [InlineData("alias prr='gh pr ready'; prr 12")]
    [InlineData("prr 12")]
    [InlineData("./scripts/open-pr.sh")]
    [InlineData("./scripts/run.sh 'gh pr ready 12'")]
    [InlineData("make pr")]
    [InlineData("npm run open-pr")]
    public Task AliasOrProgram_IsNotFollowed(string line) => AssertCount(Lane.Bash, line, Count.NotCounted);

    // ---- R08: Codex argv arrays ----

    public static TheoryData<string, Count> ArgvArrays => new()
    {
        { Argv("bash", "-lc", "gh pr ready 12"), Count.Counted },
        { Argv("sh", "-c", "git status && gh pr new --fill"), Count.Counted },
        { Argv("/bin/zsh", "-c", "gh pr ready 12"), Count.Counted },
        { Argv("pwsh", "-NoProfile", "-Command", "gh pr ready 12"), Count.Counted },
        { Argv(@"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe", "-NoProfile", "-Command", "gh pr create --fill"), Count.Counted },
        { Argv("bash", "-lc", BashOnlyCall), Count.Counted },
        { Argv("pwsh", "-Command", BashOnlyCall), Count.NotCounted },
        { Argv("pwsh", "-Command", PowerShellOnlyCall), Count.Counted },
        { Argv("bash", "-lc", "gh pr view 12"), Count.NotCounted },
        { Argv("gh", "pr", "ready", "12"), Count.Counted },
        { Argv("gh", "pr", "view", "12"), Count.NotCounted },
        { Argv("cmd", "/c", "gh pr ready 12"), Count.Wrapped },
        { Argv("bash", "-lc", "bash -c 'gh pr ready 12'"), Count.Wrapped },
        { Argv("pwsh", "-Command", "gh", "pr", "ready", "12"), Count.Wrapped },
        { Argv("git", "commit", "-m", "gh pr ready 12"), Count.Wrapped },
        { Argv("echo", "gh pr create --fill"), Count.Wrapped },
        { Argv("grep", "-rn", "gh pr view", "."), Count.NotCounted },
        { Argv("git", "commit", "-m", "fix the hook"), Count.NotCounted },
    };

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md PR-ready check, a Codex shell envelope is its script; any other argv array is refused when its program wraps a call or a word reads as one (admiral ruling 2026-10-27)")]
    [Trait("Job", "contract: guard-system-enforcement.md PR-ready check, a Codex shell envelope is its script; any other argv array is refused when its program wraps a call or a word reads as one (admiral ruling 2026-10-27)")]
    [MemberData(nameof(ArgvArrays))]
    public Task ArgvArray_IsReadByItsEnvelope(string words, Count count) => AssertCount(Lane.Argv, words, count);

    // ---- R09: help requests ----

    public static TheoryData<string, Count> HelpRequests => new()
    {
        { "gh pr create --help", Count.NotCounted },
        { "gh pr new -h", Count.NotCounted },
        { "gh pr ready --help", Count.NotCounted },
        { "gh pr ready 12 -h", Count.NotCounted },
        { "gh -R acme/lc pr create --fill --help", Count.NotCounted },
        { "gh pr create --title --help --fill", Count.Counted },
        { "gh pr new --title -h --fill", Count.Counted },
        { "gh pr create --fill -- --help", Count.Counted },
        { "gh pr create --help; gh pr ready 12", Count.Counted },
        { "gh pr ready -h && gh pr new --fill", Count.Counted },
    };

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md PR-ready check, --help or -h as its own flag on create, new or ready is no PR; as a flag's value, after --, or before a real call it still counts")]
    [Trait("Job", "contract: guard-system-enforcement.md PR-ready check, --help or -h as its own flag on create, new or ready is no PR; as a flag's value, after --, or before a real call it still counts")]
    [MemberData(nameof(HelpRequests))]
    public Task HelpRequest_IsNoPr(string line, Count count) => AssertCount(Lane.Bash, line, count);
}

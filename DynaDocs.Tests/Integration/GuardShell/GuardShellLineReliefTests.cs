namespace DynaDocs.Tests.Integration.GuardShell;

using Dytest.TestTags;

[Collection("Integration")]
public sealed class GuardShellLineReliefTests : LiteralDataCaseBase
{
    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4 single-quoted text is literal data when the whole line is one sed, printf or echo that runs none of it")]
    [Trait("Job", "contract: guard-system-bash.md part 4 single-quoted text is literal data when the whole line is one sed, printf or echo that runs none of it")]
    [InlineData("Bash", "sed -i 's/`x`/y/' notes.md")]
    [InlineData("Bash", "printf '%s' 'first line\n$HOME is literal' > notes.md")]
    [InlineData("Bash", "echo 'cost: $5 and `date`' > notes.md")]
    [InlineData("Bash", "echo '$(rm -rf build)' >> notes.md")]
    [InlineData("PowerShell", "sed -i 's/`x`/y/' notes.md")]
    [InlineData("PowerShell", "printf '%s' 'first line\n$HOME is literal' > notes.md")]
    [InlineData("PowerShell", "echo 'cost: $5 and `date`' > notes.md")]
    [InlineData("Bash", "echo 'cost: $5 and `date`' > notes.md", "wkr-1")]
    public async Task OneDataCommand_ItsSingleQuotedTextIsLiteral(string tool, string command, string? agentId = null) =>
        await AssertAllowed(tool, command, agentId);

    [Fact]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4 both readings hold whatever shell the call declares; a Codex pwsh envelope of one data command is literal")]
    [Trait("Job", "contract: guard-system-bash.md part 4 both readings hold whatever shell the call declares; a Codex pwsh envelope of one data command is literal")]
    public async Task OneDataCommandInAPwshEnvelope_ItsSingleQuotedTextIsLiteral() =>
        await AssertAllowed(PwshEnvelope("echo 'cost: $(date)' > notes.md"));

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4 no ;, &&, ||, |, |&, &, group, subshell, substitution, process substitution, heredoc, here-string, continuation, compound command or assignment word")]
    [Trait("Job", "contract: guard-system-bash.md part 4 no ;, &&, ||, |, |&, &, group, subshell, substitution, process substitution, heredoc, here-string, continuation, compound command or assignment word")]
    [InlineData("Bash", "echo '$HOME' > notes.md; echo done")]
    [InlineData("Bash", "echo '$HOME' > notes.md && echo done")]
    [InlineData("Bash", "echo '$HOME' > notes.md || echo done")]
    [InlineData("Bash", "echo '$HOME' | tee notes.md")]
    [InlineData("Bash", "echo '$HOME' > notes.md |& cat")]
    [InlineData("Bash", "echo '$HOME' > notes.md & echo done")]
    [InlineData("Bash", "echo `` '$HOME' > notes.md")]
    [InlineData("Bash", "{ echo '$HOME' > notes.md; }")]
    [InlineData("Bash", "(echo '$HOME' > notes.md)")]
    [InlineData("Bash", "echo '$HOME' <(true) > notes.md")]
    [InlineData("Bash", "echo '$HOME' > notes.md <<'EOF'\nplain\nEOF")]
    [InlineData("Bash", "echo '$HOME' > notes.md <<< plain")]
    [InlineData("Bash", "echo '$HOME' \\\n> notes.md")]
    [InlineData("Bash", "if true; then echo '$HOME' > notes.md; fi")]
    [InlineData("Bash", "X=1 echo '$HOME' > notes.md")]
    [InlineData("PowerShell", "$x = 1; echo '$HOME' > notes.md")]
    [InlineData("PowerShell", "& echo '$HOME' > notes.md")]
    [InlineData("Bash", "echo '$HOME' > notes.md; echo done", "wkr-1")]
    [InlineData("Bash", "echo '$HOME' > notes.md |& cat", "wkr-1")]
    public async Task LineThatIsMoreThanOneSimpleCommand_KeepsItsQuotesSearched(string tool, string command, string? agentId = null) =>
        await AssertUnverifiableWriteRefused(tool, command, agentId);

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("an alias or a disabled builtin set earlier on the line changes what echo or printf runs")]
    [Trait("Job", "trap: DYD-422 review seat 2, an alias or a disabled builtin set earlier on the line changes what echo or printf runs")]
    [InlineData("Bash", "alias echo=eval; echo 'echo x > $OUT'")]
    [InlineData("Bash", "shopt -s expand_aliases\nalias echo=eval\necho 'echo x > $OUT'")]
    [InlineData("Bash", "enable -n printf; printf '$(echo x > $OUT)' > notes.md")]
    [InlineData("PowerShell", "Set-Alias echo Invoke-Expression; echo 'echo x > $OUT'")]
    [InlineData("PowerShell", "sal echo iex; echo 'echo x > $OUT'")]
    [InlineData("PowerShell", "Set-Item alias:echo Invoke-Expression; echo 'echo x > $OUT'")]
    public async Task CommandEarlierOnTheLineRedefiningTheDataCommand_KeepsItsQuotesSearched(string tool, string command) =>
        await AssertUnverifiableWriteRefused(tool, command);

    [Fact]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("printf -v PS4 stores a substitution that set -x runs on later commands")]
    [Trait("Job", "trap: DYD-422 review seat 2, printf -v PS4 stores a substitution that set -x runs on later commands")]
    public async Task TracePromptAssignedByPrintf_KeepsItsQuotesSearched() =>
        await AssertUnverifiableWriteRefused("Bash", "printf -v PS4 '$(echo x > $OUT)'; set -x; echo x > notes.md");

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4 a carriage return outside single quotes takes the relief away, even before a comment-only tail")]
    [Trait("Job", "contract: guard-system-bash.md part 4 a carriage return outside single quotes takes the relief away, even before a comment-only tail")]
    [InlineData("Bash", null)]
    [InlineData("PowerShell", null)]
    [InlineData("Bash", "wkr-1")]
    public async Task BareCarriageReturnBeforeAComment_KeepsTheQuotesSearched(string tool, string? agentId) =>
        await AssertUnverifiableWriteRefused(tool, "echo '$HOME' > notes.md\r# end", agentId);

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4 no carriage return, other control character but tab and line feed, NEL, or Unicode line or paragraph separator outside single quotes")]
    [Trait("Job", "contract: guard-system-bash.md part 4 no carriage return, other control character but tab and line feed, NEL, or Unicode line or paragraph separator outside single quotes")]
    [InlineData("\r")]
    [InlineData("{U+000B}")]
    [InlineData("{U+000C}")]
    [InlineData("\0")]
    [InlineData("\u001b")]
    [InlineData("\u007f")]
    [InlineData("{U+0085}")]
    [InlineData("\u009b")]
    [InlineData("{U+2028}")]
    [InlineData("{U+2029}")]
    public async Task BreakCharacterOutsideSingleQuotes_KeepsThemSearched(string character) =>
        await AssertUnverifiableWriteRefused("Bash", $"echo 'a'{Breaks(character)}'$HOME' > notes.md");

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4 inside single quotes both shells keep break characters literal; tab is no break")]
    [Trait("Job", "contract: guard-system-bash.md part 4 inside single quotes both shells keep break characters literal; tab is no break")]
    [InlineData("echo 'a\r$HOME\rb' > notes.md")]
    [InlineData("printf '%s' 'a\r\n$HOME\r\n' > notes.md")]
    [InlineData("echo 'a{U+0085}$(touch PWNED){U+2028}b{U+2029}' > notes.md")]
    [InlineData("echo 'a{U+000B}{U+000C}\u001b\u007f\u009b$HOME' > notes.md")]
    [InlineData("echo 'a'\t'$HOME' > notes.md")]
    public async Task BreakCharacterInsideSingleQuotes_IsLiteral(string command) =>
        await AssertAllowed("Bash", Breaks(command));

    private static string Breaks(string text) =>
        text.Replace("{U+000B}", "\u000B").Replace("{U+000C}", "\u000C").Replace("{U+0085}", "\u0085").Replace("{U+2028}", "\u2028").Replace("{U+2029}", "\u2029");

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("pwsh ends a statement at a bare carriage return the readers took for a space")]
    [Trait("Job", "trap: DYD-422 narrow seat, pwsh ends a statement at a bare carriage return the readers took for a space")]
    [InlineData("Bash", "echo 'x'\riex '$(touch PWNED)' > notes.md")]
    [InlineData("Bash", "echo 'x' \riex '$(touch PWNED)' > notes.md")]
    [InlineData("PowerShell", "printf 'x'\riex '$(touch PWNED)' > notes.md")]
    [InlineData("PowerShell", "echo x\rInvoke-Expression '$(touch PWNED)' > notes.md")]
    public async Task StatementAfterABareCarriageReturn_IsRefused(string tool, string command) =>
        await AssertRefusedOnEveryAttempt(tool, command);

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4 no $'...', lone &, caret, --%, typographic quote anywhere, glob, brace, tilde or @ splat outside single quotes")]
    [Trait("Job", "contract: guard-system-bash.md part 4 no $'...', lone &, caret, --%, typographic quote anywhere, glob, brace, tilde or @ splat outside single quotes")]
    [InlineData("echo $'a' '$HOME' > notes.md")]
    [InlineData("echo '$HOME' > notes.md &")]
    [InlineData("echo a^b '$HOME' > notes.md")]
    [InlineData("echo --% '$HOME' > notes.md")]
    [InlineData("printf '%s' --% '$HOME' > notes.md")]
    [InlineData("echo '$HOME \u2019 x' > notes.md")]
    [InlineData("echo \u201Cx\u201D '$HOME' > notes.md")]
    [InlineData("echo '$HOME' * > notes.md")]
    [InlineData("echo '$HOME' ?x > notes.md")]
    [InlineData("echo '$HOME' [n]otes > notes.md")]
    [InlineData("echo '$HOME' {a,b} > notes.md")]
    [InlineData("echo '$HOME' ~ > notes.md")]
    [InlineData("echo '$HOME' @a > notes.md")]
    public async Task TextEitherShellMayReadOtherwise_KeepsTheQuotesSearched(string command) =>
        await AssertUnverifiableWriteRefused("Bash", command);

    [Fact]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4 the characters a shell may read otherwise are literal inside single quotes")]
    [Trait("Job", "contract: guard-system-bash.md part 4 the characters a shell may read otherwise are literal inside single quotes")]
    public async Task TextAShellMayReadOtherwise_InsideSingleQuotes_IsLiteral() =>
        await AssertAllowed("Bash", "echo '$(date) * ? [ { ~ @ ^ & --%' > notes.md");

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("an option or operand the shell expands is not the word the guard reads")]
    [Trait("Job", "trap: DYD-422 split seat B, an option or operand the shell expands is not the word the guard reads")]
    [InlineData("sed 's/a/$(echo PWNED >&2)/' ?f run.sed notes.md > out.md")]
    [InlineData("printf ?v 'a[$(echo PWNED >&2)]' x > notes.md")]
    [InlineData("sed -i 's/x/$(echo PWNED >&2)/' [n]otes.md")]
    [InlineData("printf '%s' '$(echo PWNED >&2)' > note?.md")]
    public async Task ExpandingOptionOrOperand_KeepsTheQuotesSearched(string command) =>
        await AssertUnverifiableWriteRefused("Bash", command);

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4 both readings must find the one command for certain and hold the quote in the same word, whatever shell the call declares")]
    [Trait("Job", "contract: guard-system-bash.md part 4 both readings must find the one command for certain and hold the quote in the same word, whatever shell the call declares")]
    [InlineData("Bash", "echo \\'' $(echo x > $OUT) '\\' > notes.md")]
    [InlineData("Bash", "echo 'a\u2019 $(echo x > $OUT) \u2018b' > notes.md")]
    [InlineData("Bash", "echo don\\'t $HOME won\\'t > notes.md")]
    [InlineData("PowerShell", "echo don\\'t $HOME won\\'t > notes.md")]
    [InlineData("PowerShell", "echo \\'' $(echo x > $OUT) '\\' > notes.md")]
    [InlineData("PowerShell", "echo 'a\u2019 $(echo x > $OUT) \u2018b' > notes.md")]
    public async Task QuoteOnlyOneReadingHolds_IsSearched(string tool, string command) =>
        await AssertRefusedOnEveryAttempt(tool, command);

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("review, both readings hold one quote span in different words (echo a\\ '$HOME')")]
    [Trait("Job", "trap: DYD-422 review, both readings hold one quote span in different words (echo a\\ '$HOME')")]
    [InlineData("Bash", null)]
    [InlineData("PowerShell", null)]
    [InlineData("Bash", "wkr-1")]
    public async Task QuoteBothReadingsHoldInDifferentWords_IsSearched(string tool, string? agentId) =>
        await AssertUnverifiableWriteRefused(tool, "echo a\\ '$HOME' > notes.md", agentId);

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a Codex pwsh argv envelope needs PowerShell's reading too")]
    [Trait("Job", "trap: DYD-422 split seat D, a Codex pwsh argv envelope needs PowerShell's reading too")]
    [InlineData("echo \\'' $(echo PWNED) '\\' > notes.md")]
    [InlineData("echo 'a\u2019 $(echo PWNED) \u2018b' > notes.md")]
    [InlineData("echo 'x'\riex '$(touch PWNED)' > notes.md")]
    public async Task PwshEnvelopeOnlyBashReadsAsData_IsRefused(string script) =>
        await AssertRefusedOnEveryAttempt(PwshEnvelope(script));
}

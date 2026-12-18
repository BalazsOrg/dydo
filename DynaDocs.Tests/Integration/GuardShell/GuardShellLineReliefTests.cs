namespace DynaDocs.Tests.Integration.GuardShell;

/// <summary>
/// Single-quoted text on a command line is literal data only when the whole line is one
/// <c>sed</c>, <c>printf</c> or <c>echo</c> that runs none of it, and both bash's and PowerShell's
/// readings find that one command for certain, with nothing outside the quotes either shell may read
/// otherwise (dydo/understand/guard-system-bash.md Layer 2 part 4, DYD-422).
/// </summary>
/// <remarks>
/// Every row writes <c>notes.md</c>, an ordinary file, and holds a substitution or a variable only
/// inside single quotes. Relieved, the line passes; unrelieved, the bypass rule refuses the write as
/// unverifiable, and nothing else can refuse it.
/// </remarks>
[Collection("Integration")]
public sealed class GuardShellLineReliefTests : LineReliefCaseBase
{
    // One data command, its single-quoted text literal: it writes its literal destination.
    [Theory]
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

    // A pwsh envelope from a caller read as bash: the same line is literal there too.
    [Fact]
    [Trait("Job", "contract: guard-system-bash.md part 4 both readings hold whatever shell the call declares; a Codex pwsh envelope of one data command is literal")]
    public async Task OneDataCommandInAPwshEnvelope_ItsSingleQuotedTextIsLiteral() =>
        await AssertAllowed(PwshEnvelope("echo 'cost: $(date)' > notes.md"));

    // Anything that makes the line more than one simple command takes the relief away.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 no ;, &&, ||, |, |&, &, group, subshell, substitution, process substitution, heredoc, here-string, continuation, compound command or assignment word")]
    [InlineData("Bash", "echo '$HOME' > notes.md; echo done")]
    [InlineData("Bash", "echo '$HOME' > notes.md && echo done")]
    [InlineData("Bash", "echo '$HOME' > notes.md || echo done")]
    [InlineData("Bash", "echo '$HOME' | tee notes.md")]
    [InlineData("Bash", "echo '$HOME' > notes.md & echo done")]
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
    public async Task LineThatIsMoreThanOneSimpleCommand_KeepsItsQuotesSearched(string tool, string command, string? agentId = null) =>
        await AssertUnverifiableWriteRefused(tool, command, agentId);

    // A state change before the data command can make its text code: an alias or function the same
    // line sets (DYD-422 review seat 2). The second command alone takes the relief away.
    [Theory]
    [Trait("Job", "trap: DYD-422 review seat 2, an alias or assignment on the line turns echo or printf into a runner")]
    [InlineData("Bash", "alias echo=eval; echo 'echo x > $OUT'")]
    [InlineData("Bash", "shopt -s expand_aliases\nalias echo=eval\necho 'echo x > $OUT'")]
    [InlineData("Bash", "enable -n printf; printf '$(echo x > $OUT)' > notes.md")]
    [InlineData("PowerShell", "Set-Alias echo Invoke-Expression; echo 'echo x > $OUT'")]
    [InlineData("PowerShell", "sal echo iex; echo 'echo x > $OUT'")]
    [InlineData("PowerShell", "Set-Item alias:echo Invoke-Expression; echo 'echo x > $OUT'")]
    [InlineData("Bash", "printf -v PS4 '$(echo x > $OUT)'; set -x; echo x > notes.md")]
    public async Task StateChangeBeforeTheDataCommand_KeepsItsQuotesSearched(string tool, string command) =>
        await AssertUnverifiableWriteRefused(tool, command);

    // Outside single quotes, a character a shell may read as a break, or the readers do not model.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 no carriage return, other control character but tab and line feed, NEL, or Unicode line or paragraph separator outside single quotes")]
    [InlineData("\r")]
    [InlineData("\v")]
    [InlineData("\f")]
    [InlineData("\0")]
    [InlineData("\u001b")]
    [InlineData("\u007f")]
    [InlineData("\u0085")]
    [InlineData("\u009b")]
    [InlineData("\u2028")]
    [InlineData("\u2029")]
    public async Task BreakCharacterOutsideSingleQuotes_KeepsThemSearched(string character) =>
        await AssertUnverifiableWriteRefused("Bash", $"echo 'a'{character}'$HOME' > notes.md");

    // The same characters inside single quotes are literal to both shells, and so is a tab outside.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 inside single quotes both shells keep break characters literal; tab is no break")]
    [InlineData("echo 'a\r$HOME\rb' > notes.md")]
    [InlineData("printf '%s' 'a\r\n$HOME\r\n' > notes.md")]
    [InlineData("echo 'a\u0085$(touch PWNED)\u2028b\u2029' > notes.md")]
    [InlineData("echo 'a\v\f\u001b\u007f\u009b$HOME' > notes.md")]
    [InlineData("echo 'a'\t'$HOME' > notes.md")]
    public async Task BreakCharacterInsideSingleQuotes_IsLiteral(string command) =>
        await AssertAllowed("Bash", command);

    // pwsh ends a statement at a bare carriage return and runs what follows (DYD-422 narrow seat).
    [Theory]
    [Trait("Job", "trap: DYD-422 narrow seat, pwsh ends a statement at a bare carriage return the readers took for a space")]
    [InlineData("Bash", "echo 'x'\riex '$(touch PWNED)' > notes.md")]
    [InlineData("Bash", "echo 'x' \riex '$(touch PWNED)' > notes.md")]
    [InlineData("PowerShell", "printf 'x'\riex '$(touch PWNED)' > notes.md")]
    [InlineData("PowerShell", "echo x\rInvoke-Expression '$(touch PWNED)' > notes.md")]
    public async Task StatementAfterABareCarriageReturn_IsRefused(string tool, string command) =>
        await AssertRefusedOnEveryAttempt(tool, command);

    // Outside single quotes, text either shell may read otherwise.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 no $'...', lone &, caret, --%, typographic quote anywhere, glob, brace, tilde or @ splat outside single quotes")]
    [InlineData("echo $'a' '$HOME' > notes.md")]
    [InlineData("echo '$HOME' > notes.md &")]
    [InlineData("echo a^b '$HOME' > notes.md")]
    [InlineData("echo --% '$HOME' > notes.md")]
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

    // The same characters inside single quotes are literal.
    [Fact]
    [Trait("Job", "contract: guard-system-bash.md part 4 the characters a shell may read otherwise are literal inside single quotes")]
    public async Task TextAShellMayReadOtherwise_InsideSingleQuotes_IsLiteral() =>
        await AssertAllowed("Bash", "echo '$(date) * ? [ { ~ @ ^ & --%' > notes.md");

    // A glob turns ?f into an existing file named -f, so sed reads a script file and printf
    // assigns (DYD-422 review split seat B).
    [Theory]
    [Trait("Job", "trap: DYD-422 split seat B, an option or operand the shell expands is not the word the guard reads")]
    [InlineData("sed 's/a/$(echo PWNED >&2)/' ?f run.sed notes.md > out.md")]
    [InlineData("printf ?v 'a[$(echo PWNED >&2)]' x > notes.md")]
    [InlineData("sed -i 's/x/$(echo PWNED >&2)/' [n]otes.md")]
    [InlineData("printf '%s' '$(echo PWNED >&2)' > note?.md")]
    public async Task ExpandingOptionOrOperand_KeepsTheQuotesSearched(string command) =>
        await AssertUnverifiableWriteRefused("Bash", command);

    // Relief needs both readings in every call: text only one shell pairs into a quote is searched.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 both readings must find the one command for certain and hold the quote in the same word, whatever shell the call declares")]
    [InlineData("Bash", "echo \\'' $(echo x > $OUT) '\\' > notes.md")]
    [InlineData("Bash", "echo 'a\u2019 $(echo x > $OUT) \u2018b' > notes.md")]
    [InlineData("Bash", "echo don\\'t $HOME won\\'t > notes.md")]
    [InlineData("PowerShell", "echo don\\'t $HOME won\\'t > notes.md")]
    [InlineData("PowerShell", "echo \\'' $(echo x > $OUT) '\\' > notes.md")]
    [InlineData("PowerShell", "echo 'a\u2019 $(echo x > $OUT) \u2018b' > notes.md")]
    public async Task QuoteOnlyOneReadingHolds_IsSearched(string tool, string command) =>
        await AssertRefusedOnEveryAttempt(tool, command);

    // A Codex pwsh envelope runs its script in PowerShell from a caller read as bash (split seat D).
    [Theory]
    [Trait("Job", "trap: DYD-422 split seat D, a Codex pwsh argv envelope needs PowerShell's reading too")]
    [InlineData("echo \\'' $(echo PWNED) '\\' > notes.md")]
    [InlineData("echo 'a\u2019 $(echo PWNED) \u2018b' > notes.md")]
    [InlineData("echo 'x'\riex '$(touch PWNED)' > notes.md")]
    public async Task PwshEnvelopeOnlyBashReadsAsData_IsRefused(string script) =>
        await AssertRefusedOnEveryAttempt(PwshEnvelope(script));
}

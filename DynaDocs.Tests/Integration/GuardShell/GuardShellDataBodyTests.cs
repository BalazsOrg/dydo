namespace DynaDocs.Tests.Integration.GuardShell;

/// <summary>
/// Heredoc and here-string bodies as literal data: a quoted-delimiter heredoc or an <c>@'…'@</c>
/// body only data commands read is neither expanded nor run, so it is not searched; an expanding
/// body is; any other consumer keeps the body as code; and the body's line must read for certain as
/// simple commands (dydo/understand/guard-system-bash.md Layer 2 parts 4 and 5).
/// </summary>
[Collection("Integration")]
public sealed class GuardShellDataBodyTests : LiteralDataCaseBase
{
    // The body holds what would make the write unverifiable if it were searched: a variable, a
    // substitution, backticks, a line break. Literal data, so the write to an ordinary file runs.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 a quoted-delimiter heredoc or @'...'@ body that only data commands read is literal: its $ or backticks make no write unverifiable")]
    [InlineData("Bash", "cat > notes.md <<'EOF'\ncost: $5 and `date`\nEOF")]
    [InlineData("Bash", "cat > notes.md <<\"EOF\"\n$HOME and $(date)\nEOF")]
    [InlineData("Bash", "cat >> notes.md <<'EOF'\nline one $X\nline two\nEOF")]
    [InlineData("Bash", "tee notes.md <<'EOF'\n$(rm -rf build)\nEOF")]
    [InlineData("Bash", "cat <<'EOF' > notes.md\n$HOME\nEOF")]
    [InlineData("PowerShell", "@'\n$HOME and $(Get-Date)\n'@ | Set-Content notes.md")]
    [InlineData("PowerShell", "Set-Content -LiteralPath notes.md -Value @'\n$(Remove-Item build)\n'@")]
    [InlineData("PowerShell", "Write-Output @'\nplain $HOME\n'@ | Out-File notes.md")]
    [InlineData("PowerShell", "@'\n$x\n'@ | Add-Content notes.md")]
    [InlineData("Bash", "cat > notes.md <<'EOF'\n$HOME\nEOF", "wkr-1")]
    public async Task QuotedBodyOnlyDataCommandsRead_IsLiteral(string tool, string command, string? agentId = null) =>
        await AssertAllowed(tool, command, agentId);

    // Real bodies from the 3.6.0 session retro: a slot script, evidence tables, a review verdict.
    [Theory]
    [Trait("Job", "trap: DYD-406 GS-02, literal data written to a literal destination was refused as a bypass")]
    [InlineData("PowerShell", GuardRetroCommands.Gs02SetContentEvidence)]
    [InlineData("PowerShell", GuardRetroCommands.Gs02SetContentVerdict)]
    [InlineData("Bash", GuardRetroCommands.Gs02CatSlotScript)]
    [InlineData("Bash", GuardRetroCommands.Gs02CatAppendEvidence)]
    public async Task RetroBodyWrite_IsLiteral(string tool, string command) =>
        await AssertAllowed(tool, command);

    // An expanding body is searched, apostrophes and all.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 an expanding body (<<EOF, @\"...\"@) is still searched, apostrophes and all: Don't $(rm dydo/index.md) it's is refused")]
    [InlineData("Bash", "cat > notes.md <<EOF\nDon't $(rm dydo/index.md) it's\nEOF")]
    [InlineData("Bash", "cat > notes.md <<EOF\nDon't $(echo y > dydo/index.md) it's\nEOF")]
    [InlineData("Bash", "cat > notes.md <<EOF\nthe user's file: $(cat dydo/index.md > /dev/null; rm dydo/index.md) isn't kept\nEOF")]
    [InlineData("Bash", "cat <<EOF\necho don\\'t $(rm dydo/index.md) won\\'t\nEOF")]
    [InlineData("PowerShell", "@\"\n$(Remove-Item dydo/index.md)\n\"@ | Set-Content notes.md")]
    public async Task ProtectedChangeInAnExpandingBody_IsRefused(string tool, string command) =>
        await AssertRefusedOnEveryAttempt(tool, command);

    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 an expanding body's substitution or variable makes the write unverifiable")]
    [InlineData("Bash", "cat > notes.md <<EOF\nDon't run $(date) or it's late\nEOF")]
    [InlineData("Bash", "cat > notes.md <<EOF\nDon't touch $HOME, it's mine\nEOF")]
    [InlineData("Bash", "cat > notes.md <<EOF\nprice: $PRICE\nEOF")]
    [InlineData("Bash", "cat > notes.md <<END-OF-FILE\n$(rm -rf build)\nEND-OF-FILE")]
    [InlineData("PowerShell", "@\"\n$(Remove-Item build -Recurse)\n\"@ | Set-Content notes.md")]
    public async Task ExpansionInAnExpandingBody_IsRefusedAsUnverifiable(string tool, string command) =>
        await AssertUnverifiableWriteRefused(tool, command);

    // Ported for the expanding-body half: a case arm in a substitution is still extracted.
    [Theory]
    [Trait("Job", "trap: DYD-406 case arms in an expanding body hid their file operations")]
    [InlineData("x", "rm dydo/files-off-limits.md")]
    [InlineData("x", "echo changed > dydo/index.md")]
    [InlineData("x|y", "rm dydo/files-off-limits.md")]
    [InlineData("x|y", "echo changed > dydo/index.md")]
    public async Task CaseArmInAnExpandingBody_IsRefused(string pattern, string mutation) =>
        await AssertRefusedOnEveryAttempt("Bash", "cat <<EOF\n$(case x in " + pattern + ") " + mutation + ";; esac)\nEOF");

    // The body holds a write the bypass rule refuses, so it passes only as data.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 a body is data when cat, tee, grep, echo, Write-Output, Set-Content, Add-Content or Out-File read it and every command it is piped on to is one of them")]
    [InlineData("Bash", "cat <<'EOF'\necho x > $OUT\nEOF")]
    [InlineData("Bash", "grep -c x <<'EOF'\necho x > $OUT\nEOF")]
    [InlineData("Bash", "echo <<'EOF'\necho x > $OUT\nEOF")]
    [InlineData("Bash", "cat <<'EOF' | grep x | tee notes.md\necho x > $OUT\nEOF")]
    [InlineData("PowerShell", "@'\necho x > $OUT\n'@ | Write-Output | Out-File notes.md")]
    public async Task BodyDataCommandsAloneRead_IsData(string tool, string command) =>
        await AssertAllowed(tool, command);

    // Any other consumer, under any path or quoting, keeps the body as code: its write is read.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 any other consumer, under any path or quoting, keeps the body as code (bash <<'EOF', a quoted Git-bash path, . /dev/stdin, | sudo bash, | wsl bash, iex @'...'@)")]
    [InlineData("Bash", "bash <<'EOF'\necho x > $OUT\nEOF")]
    [InlineData("Bash", "\"C:/Program Files/Git/bin/bash.exe\" <<'EOF'\necho x > $OUT\nEOF")]
    [InlineData("Bash", "\"bash\" <<'EOF'\necho x > $OUT\nEOF")]
    [InlineData("Bash", "'bash' <<'EOF'\necho x > $OUT\nEOF")]
    [InlineData("Bash", ". /dev/stdin <<'EOF'\necho x > $OUT\nEOF")]
    [InlineData("Bash", "fish <<'EOF'\necho x > $OUT\nEOF")]
    [InlineData("Bash", "cat <<'EOF' | sh\necho x > $OUT\nEOF")]
    [InlineData("Bash", "cat <<'EOF' | sudo bash\necho x > $OUT\nEOF")]
    [InlineData("Bash", "cat <<'EOF' | \"C:/Program Files/Git/bin/bash.exe\"\necho x > $OUT\nEOF")]
    [InlineData("Bash", "cat <<'EOF' | . /dev/stdin\necho x > $OUT\nEOF")]
    [InlineData("Bash", "cat <<'EOF' | sort\necho x > $OUT\nEOF")]
    [InlineData("Bash", "cat <<'EOF' | grep x | bash\necho x > $OUT\nEOF")]
    [InlineData("Bash", "cat <<'EOF' > >(bash)\necho x > $OUT\nEOF")]
    [InlineData("Bash", "cat <<'EOF' | tee >(bash)\necho x > $OUT\nEOF")]
    [InlineData("Bash", "cat <<'EOF' & bash\necho x > $OUT\nEOF")]
    [InlineData("PowerShell", "@'\necho x > $OUT\n'@ | wsl bash")]
    [InlineData("PowerShell", "iex @'\necho x > $OUT\n'@")]
    [InlineData("PowerShell", "@'\necho x > $OUT\n'@ | & \"C:\\Program Files\\Git\\bin\\bash.exe\"")]
    [InlineData("PowerShell", "@'\necho x > $OUT\n'@ | & 'C:\\Program Files\\Git\\bin\\bash.exe'")]
    [InlineData("PowerShell", "@'\necho x > $OUT\n'@ | pwsh -Command - # runs it")]
    [InlineData("Bash", "bash <<'EOF'\necho x > $OUT\nEOF", "wkr-1")]
    public async Task BodyAnotherConsumerReads_IsCode(string tool, string command, string? agentId = null) =>
        await AssertUnverifiableWriteRefused(tool, command, agentId);

    // The body's line must read for certain as simple commands, and be the first line of code.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 the body's line must be the command's first line of code, read for certain as simple commands: no group, substitution, compound command, line continuation or pipe carried to the next line")]
    [InlineData("Bash", "{ cat <<'EOF'; } | bash\necho x > $OUT\nEOF")]
    [InlineData("Bash", "{\ncat <<'EOF'\necho x > $OUT\nEOF\n} | bash")]
    [InlineData("Bash", "(\ncat <<'EOF'\necho x > $OUT\nEOF\n) | bash")]
    [InlineData("Bash", "while read l; do cat <<'EOF'\necho x > $OUT\nEOF\ndone < /dev/null | bash")]
    [InlineData("Bash", "if true; then cat <<'EOF'\necho x > $OUT\nEOF\nfi | bash")]
    [InlineData("Bash", "cat <<'EOF' \\\n| bash\necho x > $OUT\nEOF")]
    [InlineData("Bash", "cat <<'EOF' |\necho x > $OUT\nEOF\nbash")]
    [InlineData("Bash", "cat <<'EOF' | grep $(printf x)\necho x > $OUT\nEOF")]
    [InlineData("Bash", "cat <<'EOF' | grep `printf x`\necho x > $OUT\nEOF")]
    [InlineData("Bash", "cat `printf x` <<'EOF'\necho x > $OUT\nEOF")]
    [InlineData("Bash", "cat <<'EOF' \"`printf x`\"\necho x > $OUT\nEOF")]
    [InlineData("Bash", "cat <<'EOF' > notes.md; if true; then echo ok; fi\n$HOME\nEOF")]
    [InlineData("Bash", "cat <<'EOF' > notes.md && while false; do echo ok; done\n$HOME\nEOF")]
    [InlineData("Bash", "cat `printf x` <<'EOF'\necho x > $OUT\nEOF", "wkr-1")]
    [InlineData("Bash", "{ cat <<'EOF'; } > notes.md\n$HOME\nEOF")]
    [InlineData("Bash", "( cat <<'EOF' ) > notes.md\n$HOME\nEOF")]
    [InlineData("Bash", "if true; then cat <<'EOF' > notes.md\n$HOME\nEOF\nfi")]
    [InlineData("Bash", "while false; do cat <<'EOF' > notes.md\n$HOME\nEOF\ndone")]
    [InlineData("Bash", "echo start\ncat <<'EOF'\necho x > $OUT\nEOF")]
    [InlineData("PowerShell", "@'\necho x > $OUT\n'@\n| iex")]
    [InlineData("PowerShell", "@'\necho x > $OUT\n'@ |\niex")]
    [InlineData("PowerShell", "& {\n@'\necho x > $OUT\n'@\n} | iex")]
    public async Task BodyLineNotReadForCertainAsSimpleCommands_IsCode(string tool, string command, string? agentId = null) =>
        await AssertUnverifiableWriteRefused(tool, command, agentId);

    // Blank and comment lines before the body's line hold no code.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 the body's line is the first line of code: blank and comment lines before it hold none")]
    [InlineData("# write the notes\ncat > notes.md <<'EOF'\n$HOME\nEOF")]
    [InlineData("\n\ncat > notes.md <<'EOF'\n$HOME\nEOF")]
    public async Task BodyLineAfterBlankOrCommentLines_IsData(string command) =>
        await AssertAllowed("Bash", command);

    // A body a command only reads is no command, so its lines extract nothing.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 5 a heredoc or here-string body a command only reads is no command, so a body line such as rm extracts nothing")]
    [InlineData("Bash", "cat > out.md <<'EOF'\nrm dydo/index.md\nEOF")]
    [InlineData("Bash", "cat > out.md <<EOF\nrm dydo/index.md\nEOF")]
    [InlineData("Bash", "cat > out.md <<'EOF'\necho x > dydo/files-off-limits.md\nEOF")]
    [InlineData("PowerShell", "@'\nRemove-Item dydo/index.md\n'@ | Set-Content out.md")]
    public async Task ChangeABodyOnlyNames_IsNotExtracted(string tool, string command) =>
        await AssertAllowed(tool, command);

    // Fed to a shell, the same body line is a command, and the protected tier meets it.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 and part 5 a heredoc body a runner reads is code, so its rm of a protected file is extracted and refused")]
    [InlineData("bash <<'EOF'\nrm dydo/index.md\nEOF")]
    [InlineData("cat <<'EOF' | bash\nrm dydo/index.md\nEOF")]
    [InlineData("bash <<'EOF' | bash\nrm dydo/index.md\nEOF")]
    [InlineData("bash <<'EOF'\nrm dydo/index.md\nEOF", "wkr-1")]
    public async Task ProtectedDeleteInAHeredocARunnerRuns_IsRefused(string command, string? agentId = null) =>
        await AssertRefusedOnEveryAttempt("Bash", command, agentId);

    // Only the redirection: a delete in a here-string a runner runs passes today (DYD-3479).
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 a here-string body a runner reads is code, so its redirection to a protected file is extracted and refused")]
    [InlineData("@'\necho y > dydo/index.md\n'@ | wsl bash")]
    [InlineData("@'\necho y > dydo/index.md\n'@ | wsl bash", "wkr-1")]
    public async Task ProtectedRedirectionInAHereStringARunnerRuns_IsRefused(string command, string? agentId = null) =>
        await AssertRefusedOnEveryAttempt("PowerShell", command, agentId);
}

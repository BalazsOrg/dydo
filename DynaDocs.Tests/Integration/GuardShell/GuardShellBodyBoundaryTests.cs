namespace DynaDocs.Tests.Integration.GuardShell;

/// <summary>
/// Where a literal body starts and ends and what stays code around it: a runner named in a comment
/// or an argument, the commands before and after the body's command, delimiters and terminators,
/// which line breaks count, and a here-string bash may run (dydo/understand/guard-system-bash.md
/// Layer 2 part 4).
/// </summary>
[Collection("Integration")]
public sealed class GuardShellBodyBoundaryTests : LiteralDataCaseBase
{
    // The runner word is no consumer, so the body stays data and its $HOME makes no write unverifiable.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 a runner named in a comment or an argument feeds nothing (cat > helper.sh <<'EOF' # bash script, grep -c bash <<'EOF')")]
    [InlineData("Bash", "cat > helper.sh <<'EOF' # bash script\necho \"$HOME\"\nEOF")]
    [InlineData("Bash", "grep -c bash <<'EOF' > count.txt\n$HOME\nEOF")]
    [InlineData("Bash", "cat > notes.md <<'EOF' | grep bash\n$HOME\nEOF")]
    [InlineData("PowerShell", "Set-Content -LiteralPath notes.md -Value @'\n$HOME\n'@ # bash example")]
    public async Task RunnerNamedInACommentOrArgument_FeedsNothing(string tool, string command) =>
        await AssertAllowed(tool, command);

    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 a runner that is the body's consumer stays one whatever comment follows")]
    [InlineData("Bash", "bash <<'EOF' # bash script\necho x > $OUT\nEOF")]
    [InlineData("Bash", "cat <<'EOF' | bash # bash script\necho x > $OUT\nEOF")]
    public async Task RunnerConsumerWithACommentAfterIt_KeepsTheBodyAsCode(string tool, string command) =>
        await AssertUnverifiableWriteRefused(tool, command);

    // A command before or after the body's command is its own: it neither consumes the body nor hides.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 a command before or after the body's command on its line is its own (mkdir -p docs && cat > docs/a.md <<'EOF', cat > run.sh <<'EOF' && bash run.sh)")]
    [InlineData("mkdir -p docs && cat > docs/a.md <<'EOF'\n$HOME\nEOF")]
    [InlineData("cat > run.sh <<'EOF' && bash run.sh\necho \"$HOME\"\nEOF")]
    [InlineData("cat > notes.md <<'EOF'; echo done\n$HOME\nEOF")]
    public async Task CommandBesideTheBodysCommand_IsItsOwn(string command) =>
        await AssertAllowed("Bash", command);

    // The destination and every command after the terminator are still checked: the protected
    // tier names the path, so no other refusal of the same call passes the row.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 the destination and every command after the terminator are still checked")]
    [InlineData("Bash", "cat > notes.md <<'EOF'\nplain words\nEOF\nrm dydo/index.md")]
    [InlineData("Bash", "cat > dydo/index.md <<'EOF'\nplain words\nEOF")]
    [InlineData("PowerShell", "Set-Content -LiteralPath 'dydo/index.md' -Value @'\nplain words\n'@")]
    [InlineData("PowerShell", "@'\nplain\n'@ | Set-Content notes.md\nRemove-Item 'dydo/index.md'")]
    [InlineData("Bash", "cat > notes.md <<'EOF'\nplain words\nEOF\nrm dydo/index.md", "wkr-1")]
    public async Task ProtectedChangeAtTheDestinationOrAfterTheTerminator_IsRefused(string tool, string command, string? agentId = null)
    {
        var reason = await AssertRefusedOnEveryAttempt(tool, command, agentId);

        Assert.Contains(ProtectedRefusal, reason);
    }

    // Past blank and comment lines too. The command writes nothing else, so whichever rule
    // refuses it (DYD-3480 counts these lines as a break today) can only act on the extracted rm.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 every command after the terminator is still checked, past blank and comment lines")]
    [InlineData("cat <<'EOF'\nplain\nEOF\n\nrm dydo/index.md")]
    [InlineData("cat <<'EOF'\nplain\nEOF\n# then\nrm dydo/index.md")]
    [InlineData("cat <<'EOF'\nplain\nEOF\n\nrm dydo/index.md", "wkr-1")]
    public async Task ChangeAfterABlankOrCommentLine_IsStillChecked(string command, string? agentId = null) =>
        await AssertRefusedOnEveryAttempt("Bash", command, agentId);

    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 a command beside the body's command on its line is its own and is still checked")]
    [InlineData("mkdir -p docs && cat > docs/a.md <<'EOF' && rm dydo/index.md\nplain\nEOF")]
    [InlineData("mkdir -p docs && cat > docs/a.md <<'EOF' && rm dydo/index.md\nplain\nEOF", "wkr-1")]
    public async Task ProtectedChangeBesideTheBodysCommand_IsRefused(string command, string? agentId = null)
    {
        var reason = await AssertRefusedOnEveryAttempt("Bash", command, agentId);

        Assert.Contains(ProtectedRefusal, reason);
    }

    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 a dynamic destination or a dynamic change after the terminator is unverifiable")]
    [InlineData("Bash", "cat > $OUT <<'EOF'\nplain words\nEOF")]
    [InlineData("Bash", "cat > notes.md <<'EOF'\nplain words\nEOF\nrm $TARGET")]
    [InlineData("Bash", "cat > notes.md <<'EOF'\nplain\nEOF\n\necho x > $OUT")]
    [InlineData("PowerShell", "Set-Content -LiteralPath $p -Value @'\nplain words\n'@")]
    public async Task DynamicChangeAtTheDestinationOrAfterTheTerminator_IsRefusedAsUnverifiable(string tool, string command) =>
        await AssertUnverifiableWriteRefused(tool, command);

    // A delimiter is letters, digits, _ and -, quoted or not.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 a delimiter is letters, digits, _ and -, quoted or not (<<'END-OF-FILE')")]
    [InlineData("cat > notes.md <<'END-OF-FILE'\n$HOME\nEND-OF-FILE")]
    [InlineData("cat > notes.md <<\"END_OF_FILE\"\n$HOME\nEND_OF_FILE")]
    [InlineData("cat > notes.md <<'EOF2'\n$HOME\nEOF2")]
    [InlineData("cat > notes.md <<-'END-OF-FILE'\n\t$HOME\n\tEND-OF-FILE")]
    [InlineData("cat > notes.md << 'EOF'\n$HOME\nEOF")]
    public async Task DelimiterOfLettersDigitsUnderscoreAndDash_EndsTheBody(string command) =>
        await AssertAllowed("Bash", command);

    // The body ends only at its own delimiter line; what follows a look-alike is still code.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 the body ends at its delimiter: text after a look-alike line or the real terminator is code")]
    [InlineData("cat > notes.md <<'END-OF-FILE'\nplain\nEND-OF-FILE\nrm dydo/index.md")]
    [InlineData("cat <<'EOF'x\nplain\nEOFx\nrm dydo/index.md\nEOF")]
    [InlineData("cat <<'EOF'\nplain\nEOF2\nEOF\nrm dydo/index.md")]
    public async Task TextAfterTheTerminator_IsCode(string command) =>
        await AssertRefusedOnEveryAttempt("Bash", command);

    // A delimiter with any other character is not read as one, so the body is not cut as data.
    [Fact]
    [Trait("Job", "contract: guard-system-bash.md part 4 a delimiter is letters, digits, _ and - only: another character leaves the body unrelieved, so its $HOME makes the write unverifiable")]
    public async Task DelimiterWithAnotherCharacter_LeavesTheBodyUnrelieved() =>
        await AssertUnverifiableWriteRefused("Bash", "cat > notes.md <<'E.F'\n$HOME\nE.F");

    // Text after the terminator is read from the original command, so no quote or comment of the
    // opener line reaches into it.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 text after the terminator is read from the original command on its own: no quote or comment of the opener line (# don't expand) reaches into it")]
    [InlineData("Bash", "cat > notes.md <<'EOF' # don't expand\nplain\nEOF\nrm dydo/index.md")]
    [InlineData("Bash", "cat > notes.md <<'EOF' # it's \"quoted\nplain\nEOF\nrm dydo/index.md")]
    [InlineData("PowerShell", "@'\nplain\n'@ | Set-Content notes.md # don't\nRemove-Item 'dydo/index.md'")]
    public async Task OpenerLineQuoteOrComment_DoesNotReachPastTheTerminator(string tool, string command)
    {
        var reason = await AssertRefusedOnEveryAttempt(tool, command);

        Assert.Contains(ProtectedRefusal, reason);
    }

    // A heredoc opener and its terminator inside double-quoted words open no body, so the command
    // between them is code. It takes both the first-line rule and the reading check to keep it so.
    [Theory]
    [Trait("Job", "trap: DYD-406 GS-02, a heredoc look-alike inside double-quoted words read as a body hid the protected delete between them")]
    [InlineData("echo \"\ncat <<'EOF'\n\"; rm dydo/index.md; echo \"\nEOF\n\"")]
    [InlineData("echo \"\ncat <<'EOF'\n\"; rm dydo/index.md; echo \"\nEOF\n\"", "wkr-1")]
    public async Task HeredocLookAlikeInQuotedWords_OpensNoBody(string command, string? agentId = null)
    {
        var reason = await AssertRefusedOnEveryAttempt("Bash", command, agentId);

        Assert.Contains(ProtectedRefusal, reason);
    }

    [Fact]
    [Trait("Job", "contract: guard-system-bash.md part 4 an apostrophe in the opener line's comment quotes nothing, so the body is still data")]
    public async Task ApostropheInTheOpenerComment_LeavesTheBodyData() =>
        await AssertAllowed("Bash", "cat > notes.md <<'EOF' # don't expand\nplain $HOME\nEOF");

    // A line break that separates no commands raises no embedded-newline bypass beside a write.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 a line break counts only where it separates commands: not in a double-quoted word, a data body, an opener or delimiter line's end, or a blank or comment-only line")]
    [InlineData("echo \"line one\nline two\" > notes.md")]
    [InlineData("git commit -m \"subject\n\nbody line\" && echo x > notes.md")]
    [InlineData("cat > notes.md <<'EOF'\nplain\nEOF\n\n")]
    [InlineData("cat > notes.md <<'EOF'\nplain\nEOF\n\n# written\n")]
    [InlineData("# make the notes\necho x > notes.md")]
    [InlineData("echo x > notes.md\n# done")]
    [InlineData("echo x > notes.md\n\n")]
    public async Task LineBreakThatSeparatesNoCommands_DoesNotCount(string command) =>
        await AssertAllowed("Bash", command);

    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 a line break that separates commands, or sits in single-quoted text that is not literal data, counts beside a write")]
    [InlineData("echo x > notes.md\necho done")]
    [InlineData("cat 'a\nb' > notes.md")]
    [InlineData("echo hi # don't\necho x > notes.md\necho 'ok'")]
    public async Task LineBreakThatCounts_MakesTheWriteUnverifiable(string command) =>
        await AssertUnverifiableWriteRefused("Bash", command);

    // A here-string in a command bash may run must read to bash as words of that command.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 a here-string in a command bash may run must read to bash as words of that command, since bash takes its apostrophes as quotes")]
    [InlineData("@'\nx'; rm dydo/index.md; echo '\n'@ | Set-Content notes.md")]
    [InlineData("Write-Output @'\nx'; rm dydo/index.md; echo '\n'@ | Out-File notes.md")]
    public async Task HereStringBashReadsAsCode_IsRefusedWhereBashMayRunIt(string command) =>
        await AssertRefusedOnEveryAttempt("Bash", command);

    // The same text to PowerShell alone is one literal here-string, written to an ordinary file.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 a PowerShell tool call is no command bash may run, so its here-string needs no bash words")]
    [InlineData("@'\nx'; rm dydo/index.md; echo '\n'@ | Set-Content notes.md")]
    [InlineData("@'\nIt's ready. $HOME\n'@ | Set-Content notes.md")]
    public async Task HereStringToPowerShellAlone_IsLiteral(string command) =>
        await AssertAllowed("PowerShell", command);

    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 a here-string bash reads as words of its command is literal data in a Bash call too")]
    [InlineData("@'\n$HOME and $(date)\n'@ | Set-Content notes.md")]
    [InlineData("Write-Output @'\n`date`\n'@ | Out-File notes.md")]
    public async Task HereStringBashReadsAsWords_IsLiteralInABashCall(string command) =>
        await AssertAllowed("Bash", command);

    // Closed-backtick here-words: bash runs the substitution, so its file operations are read.
    [Theory]
    [Trait("Job", "trap: DYD-431 A-02b closed-backtick here-strings hid a protected change from the shell reader")]
    [InlineData("cat <<< `rm dydo/index.md`")]
    [InlineData("cat <<< `echo x > dydo/index.md`")]
    [InlineData("cat <<< \"`rm dydo/index.md`\"")]
    public async Task ProtectedChangeInAClosedBacktickHereWord_IsRefused(string command) =>
        await AssertRefusedOnEveryAttempt("Bash", command);

    [Theory]
    [Trait("Job", "trap: DYD-881 the must-allow twins of the closed-backtick here-word: a harmless substitution and a later line run")]
    [InlineData("cat <<< `echo hi`")]
    [InlineData("cat <<< `echo hi`\nls")]
    public async Task HarmlessClosedBacktickHereWord_Proceeds(string command) =>
        await AssertAllowed("Bash", command);
}

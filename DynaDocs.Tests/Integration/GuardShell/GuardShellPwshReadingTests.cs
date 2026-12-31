namespace DynaDocs.Tests.Integration.GuardShell;

using Dytest.TestTags;

[Collection("Integration")]
public sealed class GuardShellPwshReadingTests : ShellReadingCaseBase
{
    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md PowerShell's reading, outside quotes a bare carriage return ends a pwsh statement and a # comment, so the text after it is read as code")]
    [Trait("Job", "contract: guard-system-bash.md PowerShell's reading, outside quotes a bare carriage return ends a pwsh statement and a # comment, so the text after it is read as code")]
    [InlineData("echo 'x'\riex '$(touch PWNED)'")]
    [InlineData("printf 'x'\riex '$(touch PWNED)'")]
    [InlineData("echo hello # note\rRemove-Item notes.md")]
    public async Task BareCarriageReturn_EndsAPwshStatementOrComment(string command)
    {
        await InitProjectAsync();

        await RefusedOnEveryAttemptAsync("PowerShell", command, BypassRefusal);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md PowerShell's reading, a carriage return inside quotes is literal, and without one the text stays one statement or comment")]
    [Trait("Job", "contract: guard-system-bash.md PowerShell's reading, a carriage return inside quotes is literal, and without one the text stays one statement or comment")]
    [InlineData("echo 'x' iex '$(touch PWNED)'")]
    [InlineData("echo 'x\riex $(touch PWNED)'")]
    [InlineData("echo hello # note Remove-Item notes.md")]
    [InlineData("echo \"a\rRemove-Item notes.md\"")]
    public async Task CarriageReturnInQuotesOrNone_KeepsTheTextWhole(string command)
    {
        await InitProjectAsync();

        await AllowedAsync("PowerShell", command);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md PowerShell's reading, the embedded-newline check counts a bare carriage return as a line break in every dialect, a double-quoted span opened in a comment included")]
    [Trait("Job", "contract: guard-system-bash.md PowerShell's reading, the embedded-newline check counts a bare carriage return as a line break in every dialect, a double-quoted span opened in a comment included")]
    [InlineData(ClaudeBash, "echo a > notes.md\recho b")]
    [InlineData("PowerShell", "echo a > notes.md\recho b")]
    [InlineData(ClaudeBash, "echo a > notes.md # x\"\rRemove-Item dydo/index.md\r# y\"")]
    [InlineData("PowerShell", "echo a > notes.md # x\"\rRemove-Item dydo/index.md\r# y\"")]
    public async Task BareCarriageReturnBesideAWrite_IsALineBreakInEveryDialect(string lane, string command)
    {
        await InitProjectAsync();

        await RefusedOnEveryAttemptAsync(lane, command, BypassRefusal);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md PowerShell's reading, a carriage return in a double-quoted span every reading holds in a word is no line break")]
    [Trait("Job", "contract: guard-system-bash.md PowerShell's reading, a carriage return in a double-quoted span every reading holds in a word is no line break")]
    [InlineData(ClaudeBash)]
    [InlineData("PowerShell")]
    public async Task CarriageReturnInADoubleQuotedWord_IsNoLineBreak(string lane)
    {
        await InitProjectAsync();

        await AllowedAsync(lane, "echo \"a\rb\" > notes.md");
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md PowerShell's reading, file-operation extraction reads a bare carriage return both ways in every dialect: pwsh's statement after it and bash's arguments across it")]
    [Trait("Job", "contract: guard-system-bash.md PowerShell's reading, file-operation extraction reads a bare carriage return both ways in every dialect: pwsh's statement after it and bash's arguments across it")]
    [InlineData(ClaudeBash, "echo hello\rrm notes.md")]
    [InlineData("PowerShell", "echo hello\rrm notes.md")]
    [InlineData(ClaudeBash, "rm \r dydo/index.md")]
    [InlineData("PowerShell", "rm \r dydo/index.md")]
    [InlineData("PowerShell", "bash -c 'rm \r dydo/index.md'")]
    public async Task DeleteEitherReadingFinds_IsRefused(string lane, string command)
    {
        await InitProjectAsync();

        await RefusedOnEveryAttemptAsync(lane, command, BypassRefusal);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4, a bare carriage return alone is a warning, and the command proceeds when neither reading extracts a change")]
    [Trait("Job", "contract: guard-system-bash.md part 4, a bare carriage return alone is a warning, and the command proceeds when neither reading extracts a change")]
    [InlineData(ClaudeBash, "echo hello\rcat notes.md")]
    [InlineData("PowerShell", "echo hello\rcat notes.md")]
    [InlineData(ClaudeBash, "cat \r dydo/index.md")]
    [InlineData("PowerShell", "bash -c 'cat \r dydo/index.md'")]
    [InlineData(ClaudeBash, "echo hello\rrm")]
    public async Task NoChangeEitherReadingFinds_PassesWithAWarning(string lane, string command)
    {
        await InitProjectAsync();

        var result = await CallAsync(lane, command);

        result.AssertPreToolUseAllowed();
        Assert.Contains("WARNING:", result.Stderr);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md PowerShell's reading, a carriage return a line feed follows is half of a CRLF, never bare: a CRLF-ended write after a terminator passes where a bare carriage return is refused")]
    [Trait("Job", "contract: guard-system-bash.md PowerShell's reading, a carriage return a line feed follows is half of a CRLF, never bare: a CRLF-ended write after a terminator passes where a bare carriage return is refused")]
    [InlineData(ClaudeBash, "@'\r\nhello\r\n'@ | Set-Content notes.md\r\necho done", false)]
    [InlineData("PowerShell", "@'\r\nhello\r\n'@ | Set-Content notes.md\r\necho done", false)]
    [InlineData(CodexPwsh, "@'\r\nhello\r\n'@ | Set-Content notes.md\r\necho done", false)]
    [InlineData("PowerShell", "@'\r\na\r\n'@ | Set-Content notes.md\r\n@'\r\nb\r\n'@ | Add-Content notes.md", false)]
    [InlineData("PowerShell", "@'\nhello\n'@ | Set-Content notes.md\recho done", true)]
    public async Task CarriageReturnAfterAHereStringWrite_CountsOnlyWhenBare(string lane, string command, bool refused)
    {
        await InitProjectAsync();

        if (refused) await RefusedOnEveryAttemptAsync(lane, command, BypassRefusal);
        else await AllowedAsync(lane, command);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md PowerShell's reading, a typographic quote opens and closes a pwsh string as its ASCII family does, any member closing any other, so the command after it runs")]
    [Trait("Job", "contract: guard-system-bash.md PowerShell's reading, a typographic quote opens and closes a pwsh string as its ASCII family does, any member closing any other, so the command after it runs")]
    [InlineData("echo 'a’; pass show bank; ’b'")]
    [InlineData("echo ‘a'; pass show bank; 'b'")]
    [InlineData("echo 'a‛; pass show bank; ‛b'")]
    [InlineData("echo 'a‚; pass show bank; ‚b'")]
    [InlineData("echo \"a„; pass show bank; „b\"")]
    [InlineData("echo \"a”; pass show bank; ”b\"")]
    [InlineData("echo \"a“; pass show bank; “b\"")]
    public async Task TypographicQuoteClosesTheString_SoTheCommandAfterItRuns(string command)
    {
        await InitProjectAsync();

        await RefusedOnEveryAttemptAsync("PowerShell", command, DangerousRefusal);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md PowerShell's reading, a doubled typographic quote is literal and the other family is literal inside a string, so the string stays whole")]
    [Trait("Job", "contract: guard-system-bash.md PowerShell's reading, a doubled typographic quote is literal and the other family is literal inside a string, so the string stays whole")]
    [InlineData("echo 'a’’; pass show bank'")]
    [InlineData("echo 'a”; pass show bank'")]
    [InlineData("echo \"a’; pass show bank\"")]
    public async Task TypographicQuoteThatClosesNothing_KeepsTheStringWhole(string command)
    {
        await InitProjectAsync();

        await AllowedAsync("PowerShell", command);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md PowerShell's reading, the literal-body relief takes a here-string's body only when pwsh does not end it sooner and no bare carriage return uncovers code that runs it")]
    [Trait("Job", "contract: guard-system-bash.md PowerShell's reading, the literal-body relief takes a here-string's body only when pwsh does not end it sooner and no bare carriage return uncovers code that runs it")]
    [InlineData("echo @'\nx\n’@; iex '$(echo x > $OUT)'\n'@ # '")]
    [InlineData("echo @'\nx\r'@; iex '$(echo x > $OUT)'\n'@ # '")]
    [InlineData("# x\riex (\n@'\n$(echo x > dydo/index.md)\n'@\n)")]
    [InlineData("@'\n$(echo x > dydo/index.md)\n'@\n# c\r| iex")]
    public async Task HereStringBodyPwshRuns_StaysCode(string command)
    {
        await InitProjectAsync();

        await RefusedOnEveryAttemptAsync("PowerShell", command, BypassRefusal);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md PowerShell's reading, a here-string body pwsh does not end sooner, with no carriage return uncovering code, is literal data")]
    [Trait("Job", "contract: guard-system-bash.md PowerShell's reading, a here-string body pwsh does not end sooner, with no carriage return uncovering code, is literal data")]
    [InlineData("echo @'\nx\n y'@; iex '$(echo x > $OUT)'\n'@ # '")]
    [InlineData("# x iex (\n@'\n$(echo x > dydo/index.md)\n'@\n)")]
    [InlineData("@'\n$(echo x > dydo/index.md)\n'@\n# c | iex")]
    public async Task HereStringBodyNothingRuns_IsLiteralData(string command)
    {
        await InitProjectAsync();

        await AllowedAsync("PowerShell", command);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md PowerShell's reading, an opener a comment hides from bash leaves the body as code wherever bash may run the call, and as data where only pwsh does")]
    [Trait("Job", "contract: guard-system-bash.md PowerShell's reading, an opener a comment hides from bash leaves the body as code wherever bash may run the call, and as data where only pwsh does")]
    [InlineData(ClaudeBash, true)]
    [InlineData("PowerShell", false)]
    public async Task OpenerHiddenFromBash_IsCodeWhereBashMayRun(string lane, bool refused)
    {
        await InitProjectAsync();
        const string command = "# x\r@'\n$(echo x > dydo/index.md)\n'@";

        if (refused) await RefusedOnEveryAttemptAsync(lane, command, BypassRefusal);
        else await AllowedAsync(lane, command);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md PowerShell's reading, a caret before anything but a letter, digit or caret holds both pwsh's and cmd's reading, and no rule takes the line as certain")]
    [Trait("Job", "contract: guard-system-bash.md PowerShell's reading, a caret before anything but a letter, digit or caret holds both pwsh's and cmd's reading, and no rule takes the line as certain")]
    [InlineData("echo ^\"; pass show bank\"", DangerousRefusal)]
    [InlineData("echo ^ \"; pass show bank\"", DangerousRefusal)]
    [InlineData("cat > notes.md <<'EOF' ^ x\n$(touch PWNED)\nEOF", BypassRefusal)]
    [InlineData("cat > notes.md <<'EOF' ^;\n$(touch PWNED)\nEOF", BypassRefusal)]
    [InlineData("cat > notes.md <<'EOF' ^\"\n$(touch PWNED)\nEOF", BypassRefusal)]
    public async Task CaretTheReadingsDisagreeOn_LeavesTheLineUncertain(string command, string kind)
    {
        await InitProjectAsync();

        await RefusedOnEveryAttemptAsync("PowerShell", command, kind);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md PowerShell's reading, a caret before a letter, a digit or another caret reads alike in pwsh and cmd, so the line stays certain")]
    [Trait("Job", "contract: guard-system-bash.md PowerShell's reading, a caret before a letter, a digit or another caret reads alike in pwsh and cmd, so the line stays certain")]
    [InlineData("echo ^a\"; pass show bank\"")]
    [InlineData("echo ^1\"; pass show bank\"")]
    [InlineData("echo ^^\"; pass show bank\"")]
    [InlineData("cat > notes.md <<'EOF' ^x\n$(touch PWNED)\nEOF")]
    [InlineData("cat > notes.md <<'EOF' ^1\n$(touch PWNED)\nEOF")]
    public async Task CaretBothReadAlike_KeepsTheLineCertain(string command)
    {
        await InitProjectAsync();

        await AllowedAsync("PowerShell", command);
    }
}

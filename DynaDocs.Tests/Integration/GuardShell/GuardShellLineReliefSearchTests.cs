namespace DynaDocs.Tests.Integration.GuardShell;

using Dytest.TestTags;

[Collection("Integration")]
public sealed class GuardShellLineReliefSearchTests : LiteralDataCaseBase
{
    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4 the relief changes the search only: a decode, $'\\n' or %0a is still found in literal data")]
    [Trait("Job", "contract: guard-system-bash.md part 4 the relief changes the search only: a decode, $'\\n' or %0a is still found in literal data")]
    [InlineData("echo 'base64 -d blob' > notes.md")]
    [InlineData("echo 'xxd -r blob' > notes.md")]
    [InlineData("echo 'a$'\\n'b' > notes.md")]
    [InlineData("printf '%s' 'a%0ab' > notes.md")]
    public async Task DecodeOrEncodedBreakInLiteralData_IsStillFound(string command) =>
        await AssertUnverifiableWriteRefused("Bash", command);

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4 the file operations of a substitution in literal data are still extracted (sed -i 's#`rm dydo/index.md`#y#' notes.md is a protected delete)")]
    [Trait("Job", "contract: guard-system-bash.md part 4 the file operations of a substitution in literal data are still extracted (sed -i 's#`rm dydo/index.md`#y#' notes.md is a protected delete)")]
    [InlineData("Bash", "sed -i 's#`rm dydo/index.md`#y#' notes.md")]
    [InlineData("Bash", "echo '$(rm dydo/index.md)' > notes.md")]
    [InlineData("PowerShell", "printf '%s' '$(rm dydo/index.md)' > notes.md")]
    [InlineData("Bash", "sed -i 's#`rm dydo/index.md`#y#' notes.md", "wkr-1")]
    public async Task ProtectedChangeASubstitutionInLiteralDataWouldMake_IsRefused(string tool, string command, string? agentId = null)
    {
        var reason = await AssertRefusedOnEveryAttempt(tool, command, agentId);

        Assert.Contains(ProtectedRefusal, reason);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4 a relieved line's destination is checked like any other")]
    [Trait("Job", "contract: guard-system-bash.md part 4 a relieved line's destination is checked like any other")]
    [InlineData("printf '%s' 'first line\n$HOME is literal' > dydo/index.md", ProtectedRefusal)]
    [InlineData("sed -i 's/`x`/y/' dydo/index.md", ProtectedRefusal)]
    [InlineData("printf '%s' '$HOME' > .env", "off-limits")]
    public async Task GuardedDestinationOfALiteralLine_IsRefused(string command, string refusal)
    {
        var reason = await AssertRefusedOnEveryAttempt("Bash", command);

        Assert.Contains(refusal, reason);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("sed -i writes chained with git diff, add, status, commit or log stay refused")]
    [Trait("Job", "trap: DYD-406 GS-02, sed -i writes chained with git diff, add, status, commit or log stay refused")]
    [InlineData(GuardRetroCommands.Gs02SedBacktickCommit)]
    [InlineData(GuardRetroCommands.Gs02SedBacktickSingleLine)]
    [InlineData("sed -i 's/`x`/y/' notes.md && git diff notes.md")]
    [InlineData("sed -i 's/`x`/y/' notes.md && git add notes.md")]
    [InlineData("sed -i 's/`x`/y/' notes.md; git status --short")]
    [InlineData("sed -i 's/`x`/y/' notes.md && git commit -qm 'docs: note'")]
    [InlineData("sed -i 's/`x`/y/' notes.md && git log -1 --format=%h")]
    public async Task Gs02SedWriteChainedWithGit_IsRefused(string command) =>
        await AssertUnverifiableWriteRefused("Bash", command);

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4 double-quoted text, a redirect target or <<< word, a comment, grep, head, git and awk are searched as before")]
    [Trait("Job", "contract: guard-system-bash.md part 4 double-quoted text, a redirect target or <<< word, a comment, grep, head, git and awk are searched as before")]
    [InlineData("echo \"$HOME\" > notes.md")]
    [InlineData("echo 'x' > \"$OUT\"")]
    [InlineData("echo 'x' > '$HOME.md'")]
    [InlineData("printf '%s' 'x' > $(echo notes.md)")]
    [InlineData("sed -i 's/`x`/y/' $FILE")]
    [InlineData("sed -i 's/x/y/' '$HOME.md'")]
    [InlineData("grep x <<< '$HOME' > notes.md")]
    [InlineData("echo 'x' > notes.md # $HOME")]
    [InlineData("grep -e '$HOME' -- notes.md > out.md")]
    [InlineData("head -n 5 '$HOME' > out.md")]
    [InlineData("git log -1 --format='$HOME' > out.md")]
    [InlineData("awk '{print $NF}' notes.md > out.md")]
    public async Task TextOutsideARelievedLine_IsSearchedAsBefore(string command) =>
        await AssertUnverifiableWriteRefused("Bash", command);

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4 a command string or runner (bash -c, eval, iex, cmd /c, env -S, pwsh -Command, ssh, watch, su -c, script -c, xargs, find -exec, docker or kubectl exec, tmux) is searched as before")]
    [Trait("Job", "contract: guard-system-bash.md part 4 a command string or runner (bash -c, eval, iex, cmd /c, env -S, pwsh -Command, ssh, watch, su -c, script -c, xargs, find -exec, docker or kubectl exec, tmux) is searched as before")]
    [InlineData("Bash", "bash -c 'echo x > $OUT'")]
    [InlineData("Bash", "eval 'echo x' '> $OUT'")]
    [InlineData("PowerShell", "iex 'echo x > $OUT'")]
    [InlineData("Bash", "cmd /c echo 'x > $OUT'")]
    [InlineData("Bash", "env -S 'echo x' '> $OUT'")]
    [InlineData("Bash", "pwsh -Command 'echo x' '> $OUT'")]
    [InlineData("Bash", "ssh host 'echo x' '> $OUT'")]
    [InlineData("Bash", "watch -n 1 'echo x > $OUT'")]
    [InlineData("Bash", "su -c 'echo x > $OUT'")]
    [InlineData("Bash", "script -c 'echo x > $OUT'")]
    [InlineData("Bash", "xargs sh -c 'echo x > $OUT'")]
    [InlineData("Bash", "find . -exec sh -c 'echo x > $OUT' \\;")]
    [InlineData("Bash", "docker exec box sh -c 'echo x > $OUT'")]
    [InlineData("Bash", "kubectl exec pod -- sh -c 'echo x > $OUT'")]
    [InlineData("Bash", "tmux send-keys 'echo x > $OUT' Enter")]
    [InlineData("Bash", "bash -c 'echo x > $OUT'", "wkr-1")]
    public async Task CommandStringOrRunner_IsSearchedAsBefore(string tool, string command, string? agentId = null) =>
        await AssertRefusedOnEveryAttempt(tool, command, agentId);

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4 data piped or fed to any program is searched (printf '%s' '$(...)' | sh, source <(...))")]
    [Trait("Job", "contract: guard-system-bash.md part 4 data piped or fed to any program is searched (printf '%s' '$(...)' | sh, source <(...))")]
    [InlineData("printf '%s' '$(echo x > $OUT)' | sh")]
    [InlineData("echo '$(echo x > $OUT)' | tee notes.md | bash")]
    [InlineData("source <(echo '$(echo x > $OUT)')")]
    [InlineData("sh <(printf '%s' '$(echo x > $OUT)')")]
    [InlineData("printf '%s' '$(echo x > $OUT)' > >(sh)")]
    [InlineData("{ printf '%s' '$(echo x > $OUT)'; } | sh")]
    [InlineData("echo '$(echo x > $OUT)' \\\n| sh")]
    public async Task DataFedToAProgram_IsSearched(string command) =>
        await AssertRefusedOnEveryAttempt("Bash", command);

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4 echo don\\'t $(rm dydo/index.md) won\\'t is refused for every caller, since bash's reading is always required")]
    [Trait("Job", "contract: guard-system-bash.md part 4 echo don\\'t $(rm dydo/index.md) won\\'t is refused for every caller, since bash's reading is always required")]
    [InlineData("Bash", null)]
    [InlineData("PowerShell", null)]
    [InlineData("Bash", "wkr-1")]
    public async Task EscapedApostrophesAroundASubstitution_AreRefusedForEveryCaller(string tool, string? agentId) =>
        await AssertRefusedOnEveryAttempt(tool, "echo don\\'t $(rm dydo/index.md) won\\'t", agentId);

    [Fact]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4 echo don\\'t $(rm dydo/index.md) won\\'t is refused for every caller, a Codex pwsh envelope included")]
    [Trait("Job", "contract: guard-system-bash.md part 4 echo don\\'t $(rm dydo/index.md) won\\'t is refused for every caller, a Codex pwsh envelope included")]
    public async Task EscapedApostrophesAroundASubstitution_AreRefusedInAPwshEnvelope() =>
        await AssertRefusedOnEveryAttempt(PwshEnvelope("echo don\\'t $(rm dydo/index.md) won\\'t"));
}

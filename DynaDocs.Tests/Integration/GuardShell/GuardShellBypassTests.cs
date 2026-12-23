namespace DynaDocs.Tests.Integration.GuardShell;

/// <summary>
/// Bypass detection: command substitution, a base64 or hex decode, variable expansion and embedded
/// newlines each warn and the command proceeds; with an extracted write, delete, move, copy or
/// permission change the command is refused, since the path it would touch cannot be verified
/// (dydo/understand/guard-system-bash.md Layer 2 part 4).
/// </summary>
[Collection("Integration")]
public sealed class GuardShellBypassTests : LiteralDataCaseBase
{
    // Each pattern alone, next to a read or nothing at all: a WARNING naming it, and the call runs.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 command substitution, base64 or hex decode, variable expansion and embedded newlines each warn on stderr and the command proceeds (cat $FILE)")]
    [InlineData("Bash", "cat $FILE", "variable")]
    [InlineData("Bash", "cat \"${FILE}\"", "variable")]
    [InlineData("Bash", "echo $(cat readme.txt)", "substitution")]
    [InlineData("Bash", "ls `pwd`", "substitution")]
    [InlineData("Bash", "base64 -d blob.txt", "decode")]
    [InlineData("Bash", "base64 --decode blob.txt", "decode")]
    [InlineData("Bash", "xxd -r -p hex.txt", "decode")]
    [InlineData("Bash", "echo one\necho two", "newline")]
    [InlineData("PowerShell", "Get-Content $FILE", "variable")]
    [InlineData("Bash", "cat $FILE", "variable", "wkr-1")]
    public async Task PatternAlone_WarnsAndProceeds(string tool, string command, string named, string? agentId = null)
    {
        var result = await AssertAllowed(tool, command, agentId);

        var warning = Assert.Single(result.Stderr.Split('\n'), line => line.Contains(named, StringComparison.OrdinalIgnoreCase));
        Assert.StartsWith("WARNING:", warning.Trim());
    }

    // With each kind of extracted change the destination cannot be verified: refused outright. No
    // row names a guarded path, so only the bypass rule can refuse it.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 any bypass pattern with an extracted write, delete, move, copy or permission change is blocked outright (echo x > $OUT)")]
    [InlineData("Bash", "echo x > $OUT")]
    [InlineData("Bash", "echo x >> \"$OUT\"")]
    [InlineData("Bash", "echo $PAYLOAD > src/output.txt")]
    [InlineData("Bash", "rm $TARGET")]
    [InlineData("Bash", "mv notes.md $DEST")]
    [InlineData("Bash", "cp notes.md $DEST")]
    [InlineData("Bash", "chmod +x $SCRIPT")]
    [InlineData("Bash", "echo $(date) > notes.md")]
    [InlineData("Bash", "base64 -d blob.txt > out.bin")]
    [InlineData("Bash", "xxd -r -p hex.txt > out.bin")]
    [InlineData("Bash", "echo hello\nrm secret.txt")]
    [InlineData("Bash", "echo $(cp secret.txt /tmp/leak.txt)")]
    [InlineData("PowerShell", "Set-Content $p 'x'")]
    [InlineData("PowerShell", "Remove-Item $target")]
    [InlineData("Bash", "echo x > $OUT", "wkr-1")]
    public async Task PatternWithAnExtractedChange_IsRefusedAsUnverifiable(string tool, string command, string? agentId = null) =>
        await AssertUnverifiableWriteRefused(tool, command, agentId);

    // The same changes to literal paths, with no pattern: nothing to verify, so they run.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4 the refusal needs the bypass pattern: the same change to a literal path with no pattern proceeds")]
    [InlineData("echo x > out.md")]
    [InlineData("rm build.log")]
    [InlineData("mv notes.md docs/notes.md")]
    [InlineData("chmod +x run.sh")]
    public async Task ChangeToALiteralPath_Proceeds(string command) =>
        await AssertAllowed("Bash", command);
}

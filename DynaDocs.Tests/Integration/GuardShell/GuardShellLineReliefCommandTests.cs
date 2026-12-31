namespace DynaDocs.Tests.Integration.GuardShell;

using Dytest.TestTags;

[Collection("Integration")]
public sealed class GuardShellLineReliefCommandTests : LiteralDataCaseBase
{
    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4 sed qualifies with one s script, flags g p i I m M or a count, and options on its closed list")]
    [Trait("Job", "contract: guard-system-bash.md part 4 sed qualifies with one s script, flags g p i I m M or a count, and options on its closed list")]
    [InlineData("sed -i 's/$x/y/' notes.md")]
    [InlineData("sed -E -i 's/`x`/y/' notes.md")]
    [InlineData("sed -n -E -i 's/$x/y/p' notes.md")]
    [InlineData("sed -r -s -z -u -i 's/$x/y/' notes.md")]
    [InlineData("sed -n -E 's/`x`/y/p' notes.md > out.md")]
    [InlineData("sed --in-place --posix 's/`x`/y/' notes.md")]
    [InlineData("sed --regexp-extended --separate --null-data --unbuffered -i 's/$x/y/' notes.md")]
    [InlineData("sed --quiet --silent --sandbox 's/$x/y/p' notes.md > out.md")]
    [InlineData("sed 's/$x/y/' -i notes.md")]
    [InlineData("sed -i 's/$x/y/gpiImM' notes.md")]
    [InlineData("sed -i 's/$x/y/2' notes.md")]
    [InlineData("sed -i 's#$x#y#g' notes.md")]
    public async Task SedOnTheClosedList_IsLiteral(string command) =>
        await AssertAllowed("Bash", command);

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4 sed option clusters of -n -E -r -s -z -u may end in a bare -i")]
    [Trait("Job", "contract: guard-system-bash.md part 4 sed option clusters of -n -E -r -s -z -u may end in a bare -i")]
    [InlineData("sed -nEi 's/$x/y/p' notes.md > out.md")]
    [InlineData("sed -Ei 's/`x`/y/' notes.md > out.md")]
    public async Task SedClusterEndingInABareI_IsLiteral(string command) =>
        await AssertAllowed("Bash", command);

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4 sed takes no -i backup suffix, no --in-place=SUFFIX and no other long option")]
    [Trait("Job", "contract: guard-system-bash.md part 4 sed takes no -i backup suffix, no --in-place=SUFFIX and no other long option")]
    [InlineData("sed -ni.bak 's/$x/y/' notes.md > out.md")]
    [InlineData("sed --in-place=.bak 's/$x/y/' notes.md > out.md")]
    [InlineData("sed --in 's/$x/y/' notes.md > out.md")]
    public async Task SedClusterSuffixOrAbbreviation_KeepsItsQuotesSearched(string command) =>
        await AssertUnverifiableWriteRefused("Bash", command);

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4 sed takes no backup suffix, no -e, -f, -l or other option, and no e or w flag")]
    [Trait("Job", "contract: guard-system-bash.md part 4 sed takes no backup suffix, no -e, -f, -l or other option, and no e or w flag")]
    [InlineData("sed -i.bak 's/$x/y/' notes.md")]
    [InlineData("sed -ibak 's/$x/y/' notes.md")]
    [InlineData("sed -is 's/$x/y/' notes.md")]
    [InlineData("sed -n -i.bak 's/$x/y/' notes.md")]
    [InlineData("sed -e 's/$x/y/' -i notes.md")]
    [InlineData("sed --expression='s/$x/y/' -i notes.md")]
    [InlineData("sed -l 5 -i 's/$x/y/' notes.md")]
    [InlineData("sed --follow-symlinks -i 's/$x/y/' notes.md")]
    [InlineData("sed -i 's/$x/y/;s/a/b/' notes.md")]
    [InlineData("sed -i 'y/$a/bc/' notes.md")]
    [InlineData("sed -i '1d;s/$x/y/' notes.md")]
    [InlineData("sed -i 's/$x/y/e' notes.md")]
    [InlineData("sed -i 's/$x/y/w out.md' notes.md")]
    public async Task SedOffTheClosedList_KeepsItsQuotesSearched(string command) =>
        await AssertUnverifiableWriteRefused("Bash", command);

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a sed script that runs or writes, or a backup suffix into .git")]
    [Trait("Job", "trap: DYD-422 review seats 1 and 4, a sed script that runs or writes, or a backup suffix into .git")]
    [InlineData("sed -i 's/x/$TARGET/e' notes.md")]
    [InlineData("sed -i '1e rm $TARGET' notes.md")]
    [InlineData("sed -i 's/`x`/y/;e rm dydo/index.md' notes.md")]
    [InlineData("sed -e 's/`x`/y/' -e '1e rm dydo/index.md' -i notes.md")]
    [InlineData("sed -i -f run.sed 's/`x`/y/' notes.md")]
    [InlineData("sed -i 's/`x`/y/w dydo/index.md' notes.md")]
    [InlineData("sed -i'.git/*' 's/$x/ok/' config")]
    [InlineData("sed 's/$x/ok/' -i.git/x config")]
    public async Task SedThatRunsOrRenames_IsRefused(string command) =>
        await AssertRefusedOnEveryAttempt("Bash", command);

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4 printf with no option and no %n qualifies")]
    [Trait("Job", "contract: guard-system-bash.md part 4 printf with no option and no %n qualifies")]
    [InlineData("Bash", "printf '%s %d\\n' '$HOME' 5 > notes.md")]
    [InlineData("Bash", "printf '$HOME' > notes.md")]
    [InlineData("PowerShell", "printf '%s' '$HOME' > notes.md")]
    public async Task PrintfWithNoOptionAndNoN_IsLiteral(string tool, string command) =>
        await AssertAllowed(tool, command);

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4 printf takes no option at all and no %n conversion")]
    [Trait("Job", "contract: guard-system-bash.md part 4 printf takes no option at all and no %n conversion")]
    [InlineData("printf -v x '%s' '$HOME' > notes.md")]
    [InlineData("printf -v'x' '%s' '$HOME' > notes.md")]
    [InlineData("printf -- '%s' '$HOME' > notes.md")]
    [InlineData("printf '%n' '$HOME' > notes.md")]
    [InlineData("printf '%5n' '$HOME' > notes.md")]
    [InlineData("printf '%s' '$HOME %n' > notes.md")]
    public async Task PrintfWithAnOptionOrN_KeepsItsQuotesSearched(string command) =>
        await AssertUnverifiableWriteRefused("Bash", command);

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("printf -v evaluates the subscript of the variable it assigns")]
    [Trait("Job", "trap: DYD-422 review seat 2, printf -v evaluates the subscript of the variable it assigns")]
    [InlineData("printf -v 'a[$(echo x > $OUT)]' '%s' x")]
    [InlineData("printf -v'a[$(echo x > $OUT)]' '%s' x")]
    [InlineData("printf -v 'a[`echo x > $OUT`]' '%s' x")]
    [InlineData("\\printf -v 'a[$(echo x > $OUT)]' '%s' x")]
    public async Task PrintfAssigningThroughASubscript_IsRefused(string command) =>
        await AssertRefusedOnEveryAttempt("Bash", command);

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4 echo takes no word PowerShell reads as a parameter, so -n, -e and -E remove the relief")]
    [Trait("Job", "contract: guard-system-bash.md part 4 echo takes no word PowerShell reads as a parameter, so -n, -e and -E remove the relief")]
    [InlineData("Bash", "echo -n '$HOME' > notes.md")]
    [InlineData("Bash", "echo -e '$HOME' > notes.md")]
    [InlineData("Bash", "echo -E '$HOME' > notes.md")]
    [InlineData("Bash", "echo -ne '$HOME' > notes.md")]
    [InlineData("Bash", "echo -x '$HOME' > notes.md")]
    [InlineData("Bash", "echo '$HOME' -OutVariable a > notes.md")]
    [InlineData("Bash", "echo '$HOME' \u2013ov a > notes.md")]
    [InlineData("PowerShell", "echo -n '$HOME' > notes.md")]
    [InlineData("PowerShell", "echo '$HOME' -OutVariable a > notes.md")]
    public async Task EchoWithAParameterWord_KeepsItsQuotesSearched(string tool, string command) =>
        await AssertUnverifiableWriteRefused(tool, command);

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4 the line relief is for one sed, printf or echo only")]
    [Trait("Job", "contract: guard-system-bash.md part 4 the line relief is for one sed, printf or echo only")]
    [InlineData("tee notes.md '$HOME'")]
    [InlineData("cat '$HOME' > notes.md")]
    [InlineData("/bin/echo '$HOME' > notes.md")]
    public async Task OtherCommand_KeepsItsQuotesSearched(string command) =>
        await AssertUnverifiableWriteRefused("Bash", command);
}

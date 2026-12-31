namespace DynaDocs.Tests.Services;

using DynaDocs.Tests.Integration;
using Dytest.TestTags;

[Collection("Integration")]
[Trait("Job", "contract: DYD-499 installing a library or tool needs the user's permission")]
public partial class InstallNudgeTests : GuardHookTestBase
{
    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a redirect hid a package or its target counted as a package")]
    [Trait("Job", "trap: DYD-3278 a redirect hid a package or its target counted as a package")]
    [InlineData("pnpm install --frozen-lockfile --store-dir=/tmp/s 2>/dev/null", "pnpm install")]
    [InlineData("pnpm install --frozen-lockfile --store-dir '2'>log", "pnpm install")]
    [InlineData("pnpm install --frozen-lockfile --store-dir '2'<<<x", "pnpm install")]
    [InlineData("pnpm install --frozen-lockfile --store-dir=\"2\"<<< 'input text'", "pnpm install")]
    [InlineData("pnpm install --frozen-lockfile --store-dir 2<<<x /tmp/s", "pnpm install")]
    [InlineData("pnpm install --frozen-lockfile --store-dir 2&>log", "pnpm install")]
    [InlineData("pnpm install --frozen-lockfile --store-dir=2&>>log", "pnpm install")]
    [InlineData("npm ci --cache \"12\"<<<x 2>log", "npm ci")]
    [InlineData("npm install 2>>log", "npm install")]
    [InlineData("npm install 0<<<x", "npm install")]
    [InlineData("npm install &>log", "npm install")]
    [InlineData("pnpm install --frozen-lockfile --store-dir \"2\">log", "pnpm install")]
    [InlineData("pnpm install --frozen-lockfile --store-dir='2'>log", "pnpm install")]
    [InlineData("pnpm install --frozen-lockfile --store-dir=2>log", "pnpm install")]
    [InlineData("pnpm install --frozen-lockfile --store-dir 2>log /tmp/s", "pnpm install")]
    [InlineData("pnpm install --frozen-lockfile 2>log", "pnpm install")]
    [InlineData("npm ci --cache '12'>>log", "npm ci")]
    [InlineData("pnpm -C 'my viewer' install --frozen-lockfile --store-dir '/tmp/my store' > 'my log' 2>&1", "pnpm -C 'my viewer' install")]
    [InlineData("pnpm install --frozen-lockfile 2>&1", "pnpm install")]
    [InlineData("pnpm --store-dir '/tmp/my store' install --frozen-lockfile 2>log", "pnpm --store-dir '/tmp/my store' install")]
    [InlineData("pnpm 2>log install --frozen-lockfile", "pnpm 2>log install")]
    [InlineData("env CI=1 pnpm -C viewer install --frozen-lockfile 2>log --", "pnpm -C viewer install")]
    [InlineData("npm ci --cache=/tmp/c >>log", "npm ci")]
    [InlineData("npm ci --cache 2>/dev/null '/tmp/my cache'", "npm ci")]
    [InlineData("npm ci 2>&1>build.log", "npm ci")]
    [InlineData("pnpm install --frozen-lockfile 2>&1>>log", "pnpm install")]
    [InlineData("npm install --cache '2'>&1>log", "npm install")]
    [InlineData("npm ci --cache 2&>1>log", "npm ci")]
    [InlineData("dotnet restore 2>/dev/null 'my app.sln'", "dotnet restore")]
    public async Task Redirect_LeavesRestoreQuietAndPackageVisible(string restore, string capture)
    {
        await InitProjectAsync("none");
        AssertAllowed("Bash", await ShellAsync("Bash", restore));

        foreach (var package in new[] { "left-pad", "'left-pad'", "\"left-pad\"" })
        {
            var command = $"{restore} {package}";
            var first = await ShellAsync("Bash", command);
            Assert.Contains($"needs the user's permission ({capture}).", first.AssertPreToolUseDenied());
            AssertAllowed("Bash", await ShellAsync("Bash", command));
        }
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("only the documented restore options qualify, with either value separator")]
    [Trait("Job", "contract: DYD-3279 only the documented restore options qualify, with either value separator")]
    [InlineData("dotnet restore --no-cache")]
    [InlineData("npm ci --offline")]
    [InlineData("pnpm install --frozen-lockfile --offline=false")]
    public async Task UnlistedRestoreOption_MeetsTheInstallWarning(string command)
    {
        await InitProjectAsync("none");
        var first = await ShellAsync("Bash", command);
        Assert.Contains("Installing or adding a library or tool", first.AssertPreToolUseDenied());
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("quoted test data or an option value stole the real install verb")]
    [Trait("Job", "trap: DYD-3280 quoted test data or an option value stole the real install verb")]
    [InlineData("npm run test -- -t \"should install dependencies\"")]
    [InlineData("npm --offline false run test -- -t 'should install dependencies'")]
    [InlineData("npm --silent run test -- -t 'should install dependencies'")]
    [InlineData("npm --loglevel warn run test -- -t 'should install dependencies'")]
    [InlineData("yarn --cwd \"my project\" test -t 'should add dependencies'")]
    [InlineData("pnpm --filter 'add' run test -- 'install dependencies'")]
    [InlineData("npm --cache='/tmp/my cache' run test -- -t 'should update dependencies'")]
    public async Task TestData_IsQuietAndDoesNotStealTheNextCapture(string test)
    {
        await InitProjectAsync("none");
        AssertAllowed("Bash", await ShellAsync("Bash", test));

        var first = await ShellAsync("Bash", $"{test}; pnpm --store-dir /tmp/s add left-pad");
        Assert.Contains("needs the user's permission (pnpm --store-dir /tmp/s add).", first.AssertPreToolUseDenied());
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("incomplete shell words or option values hid a package from the first warning")]
    [Trait("Job", "trap: DYD-3676 incomplete shell words or option values hid a package from the first warning")]
    [InlineData("npm install {chalk,ora}", "npm install")]
    [InlineData("pnpm install --frozen-lockfile 2>log {chalk,ora}", "pnpm install")]
    [InlineData("npm install '2'>log", "npm install")]
    [InlineData("npm install '2'<<<x", "npm install")]
    [InlineData("npm install 2&>log", "npm install")]
    [InlineData("npm install '2'>&1>log", "npm install")]
    [InlineData("npm install 2&>1>log", "npm install")]
    [InlineData("npm install 12&>>log", "npm install")]
    [InlineData("npm install 2>log 3&>other", "npm install")]
    [InlineData("npm --global true install 'left-pad'", "npm --global true install")]
    [InlineData("npm --global false install left-pad", "npm --global false install")]
    [InlineData("npm --global install 'left-pad'", "npm --global install")]
    [InlineData("npm -g false install 'left-pad'", "npm -g false install")]
    [InlineData("npm --offline true --global false install 2>log left-pad", "npm --offline true --global false install")]
    [InlineData("npm --ignore-scripts true add left-pad", "npm --ignore-scripts true add")]
    [InlineData("npm --loglevel warn install 'left-pad'", "npm --loglevel warn install")]
    [InlineData("npm --loglevel warn install left-pad", "npm --loglevel warn install")]
    [InlineData("yarn --cwd \"my project\" add left-pad", "yarn --cwd \"my project\" add")]
    [InlineData("yarn --cwd client add left-pad", "yarn --cwd client add")]
    [InlineData("npm --fetch-retries 2 install 'left-pad'", "npm --fetch-retries 2 install")]
    [InlineData("npm --fetch-retries 2 install left-pad", "npm --fetch-retries 2 install")]
    public async Task IncompleteArguments_CannotClearAPackageWarning(string command, string capture)
    {
        await InitProjectAsync("none");
        var first = await ShellAsync("Bash", command);
        Assert.Contains($"needs the user's permission ({capture}).", first.AssertPreToolUseDenied());
        AssertAllowed("Bash", await ShellAsync("Bash", command));
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("expansion could supply a package or change the verb")]
    [Trait("Job", "trap: DYD-3681 expansion could supply a package or change the verb")]
    [InlineData("npm install 2>log --cache './artifacts/'*", "npm install")]
    [InlineData("npm install 2>log --cache=\"./artifacts/\"?", "npm install")]
    [InlineData("npm install --cache './artifacts/'[ab]", "npm install")]
    [InlineData("npm install --cache './artifacts/'\\\\*", "npm install")]
    [InlineData("pnpm install --frozen-lockfile --store-dir=./cache/$STORE", "pnpm install")]
    [InlineData("npm --global false --cache $CACHE run install 'left-pad'", "npm --global false --cache $CACHE run install")]
    [InlineData("env CI=$FLAGS npm run install 'left-pad'", "npm run install")]
    [InlineData("npm install $PACKAGE", "npm install")]
    [InlineData("npm install ./packages/*.tgz", "npm install")]
    [InlineData("npm ci --cache $HOME/.npm", "npm ci")]
    [InlineData("npm ci --cache \"$(pwd)/.npm\"", "npm ci")]
    [InlineData("npm ci --cache \"$@\"", "npm ci")]
    [InlineData("pnpm install --frozen-lockfile --store-dir \"${stores[@]}\"", "pnpm install")]
    [InlineData("npm ci --cache \"$HOME/.npm\" 2>/dev/null left-pad", "npm ci")]
    public async Task ExpandingWord_KeepsTheFirstWarning(string command, string capture)
    {
        await InitProjectAsync("none");
        var first = await ShellAsync(ClaudeBashLane, command);
        Assert.Contains($"needs the user's permission ({capture}).", first.AssertPreToolUseDenied());
        AssertAllowed(ClaudeBashLane, await ShellAsync(ClaudeBashLane, command));
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("an expansion that cannot change the arguments stays quiet")]
    [Trait("Job", "trap: DYD-3681 an expansion that cannot change the arguments stays quiet")]
    [InlineData("npm install 2>log --cache './artifacts/*'")]
    [InlineData("npm install 2>log --cache=\"./artifacts/?[ab]\"")]
    [InlineData("npm install 2>log --cache './artifacts/'\\*")]
    [InlineData("pnpm install --frozen-lockfile --store-dir=./cache/'$STORE'")]
    [InlineData("npm --global false --cache '$CACHE' run install 'left-pad'")]
    [InlineData("env CI='$FLAGS' npm run install 'left-pad'")]
    [InlineData("npm --global false --cache \\$CACHE run install 'left-pad'")]
    [InlineData("npm --cache \"\\$CACHE\" run test -- -t 'should install $VAR *'")]
    [InlineData("pnpm install --frozen-lockfile --store-dir ~/.pnpm-store")]
    [InlineData("npm ci --cache=~/.npm 2>&1 | tail -3")]
    [InlineData("NPM_TOKEN=$TOKEN npm ci 2>&1")]
    [InlineData("npm ci --cache \"$HOME/.npm\" 2>/dev/null")]
    [InlineData("pnpm install --frozen-lockfile --store-dir \"$HOME/.pnpm-store\"")]
    [InlineData("npm ci --cache=\"${TMPDIR:-/tmp}/npm\" 2>&1 | tail -3")]
    [InlineData("npm --cache \"${CACHE}\" run install 'left-pad'")]
    public async Task StableArguments_KeepRestoresAndTestsQuiet(string command)
    {
        await InitProjectAsync("none");
        AssertAllowed(ClaudeBashLane, await ShellAsync(ClaudeBashLane, command));
    }

    [Fact]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md a quoted variable is no proof of one argument in PowerShell")]
    [Trait("Job", "contract: guard-system-nudges.md a quoted variable is no proof of one argument in PowerShell")]
    public async Task QuotedVariable_StillWarnsInPowerShell()
    {
        await InitProjectAsync("none");
        var first = await ShellAsync("PowerShell", "npm ci --cache \"$env:TEMP/npm\"");
        Assert.Contains("needs the user's permission (npm ci).", first.AssertPreToolUseDenied());
        AssertAllowed("PowerShell", await ShellAsync("PowerShell", "npm ci --cache \"C:/temp/my npm\""));
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a longer option name swallowed a following package")]
    [Trait("Job", "trap: DYD-3276 a longer option name swallowed a following package")]
    [InlineData("npm install --cache-min=9999")]
    [InlineData("npm install --cache-max=0")]
    public async Task CacheLimit_DoesNotTakeAnotherValue(string install)
    {
        await InitProjectAsync("none");
        AssertAllowed("Bash", await ShellAsync("Bash", install));

        var first = await ShellAsync("Bash", $"{install} 2>log 'left-pad'");
        Assert.Contains("needs the user's permission (npm install).", first.AssertPreToolUseDenied());
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md the first matching command supplies the capture")]
    [Trait("Job", "contract: guard-system-nudges.md the first matching command supplies the capture")]
    [InlineData("pip install requests; pnpm install 2>log left-pad", "pip install")]
    [InlineData("pnpm install 2>log left-pad; pip install requests", "pnpm install")]
    [InlineData("dotnet package list; dotnet package add Newtonsoft.Json", "dotnet package add")]
    [InlineData("npm ci --cache '/tmp/my cache' | pnpm add left-pad", "pnpm add")]
    public async Task FirstInstall_SuppliesTheCapture(string command, string capture)
    {
        await InitProjectAsync("none");
        var first = await ShellAsync("Bash", command);
        Assert.Contains($"needs the user's permission ({capture}).", first.AssertPreToolUseDenied());
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("installing a library or tool needs the user's permission")]
    [MemberData(nameof(InstallCommands))]
    public async Task Install_MeetsTheNudgeOnce_AndTheSameRetryPasses(string command)
    {
        await InitProjectAsync("none");

        AssertRefused("Bash", await ShellAsync("Bash", command));
        AssertAllowed("Bash", await ShellAsync("Bash", command));
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("installing a library or tool needs the user's permission")]
    [MemberData(nameof(OtherCommands))]
    public async Task RestoreOrOtherCommand_NeverMeetsTheNudge(string command)
    {
        await InitProjectAsync("none");

        AssertAllowed("Bash", await ShellAsync("Bash", command));
    }
}

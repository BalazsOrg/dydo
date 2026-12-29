namespace DynaDocs.Tests.Services;

using DynaDocs.Tests.Integration;

/// <summary>
/// DYD-499: the default library-install warn nudge, at the hook. An install or add meets it once and
/// the identical retry passes; restoring locked dependencies, and everything else, never meets it.
/// A chain after cd is the cd-chain coaching's, so no row starts with cd.
/// </summary>
[Collection("Integration")]
[Trait("Job", "contract: DYD-499 installing a library or tool needs the user's permission")]
public class InstallNudgeTests : GuardHookTestBase
{
    private static readonly string[] Installs =
    [
        "dotnet add App.csproj package Example", "dotnet add package reference",
        "dotnet restore --locked-mode App.csproj extra", "npm ci --ignore-scripts extra",
        "pnpm -C viewer install --offline --frozen-lockfile extra",
        "pnpm install --frozen-lockfile --ignore-scripts extra", "npm ci --prefer-offline extra",
        "pnpm add left-pad", "pnpm add -D vitest", "pnpm -C client add x", "pnpm --filter web add x",
        "pnpm -r add x", "pnpm dlx create-vite", "pnpm create vite", "pnpm update", "pnpm up left-pad",
        "pnpm upgrade", "pnpm link ../x", "pnpm install left-pad", "pnpm i left-pad", "npm install left-pad",
        "npm install -D vitest", "npm i left-pad", "npm update", "yarn add left-pad", "bun add left-pad",
        "yarn global add typescript", "yarn workspace web add left-pad",
        "npx -y cowsay", "npx --yes cowsay", "pnpx -p x y", "uv add requests", "uv remove requests",
        "uv pip install requests", "uv tool install ruff", "uv run --with rich python x.py", "uvx ruff",
        "pipx install black", "pip install x", "pip3 install x", ".venv/bin/pip install x",
        "python -m pip install x", "python3.12 -m pip install x", "py -m pip install x",
        "tools/world/.venv/bin/python -m pip install x", "dotnet add package Newtonsoft.Json",
        "dotnet tool install -g dotnet-ef", "dotnet tool update -g dotnet-ef", "dotnet workload install wasm-tools",
        "dotnet package add Newtonsoft.Json", "git pull && dotnet package add Newtonsoft.Json",
        "(cd src && dotnet package add Newtonsoft.Json)", "dotnet package update Newtonsoft.Json",
        "dotnet tool exec dotnetsay", "dnx dotnetsay", "dnx --yes dotnetsay",
        // DYD-2091: read from the command's words alone; it holds no text the nudge's pattern needs.
        "dnx cowsay",
        "dotnet new install Foo.Templates", "apt install x", "apt-get install x", "sudo apt install x",
        "snap install x", "flatpak install x", "cargo install ripgrep", "go install example.com/x@latest",
        "gem install rails", "brew install jq", "env FOO=1 pip install x", "FOO=1 pip install x",
        "git pull | pnpm add x", "PNPM ADD x",
        // DYD-3270: each allow-listed restore form, plus a package, bare or quoted.
        "pnpm -C viewer install --frozen-lockfile --store-dir /tmp/s left-pad",
        "pnpm install --frozen-lockfile --store-dir=/tmp/s \"left-pad\"",
        "pnpm install --frozen-lockfile --store-dir '/tmp/my store' left-pad",
        "pnpm -C \"my viewer\" install --frozen-lockfile 'left-pad'", "pnpm install --frozen-lockfile 'left-pad'",
        "npm ci left-pad", "npm ci \"left-pad\"", "npm ci --cache /tmp/c left-pad", "npm ci --cache=/tmp/c 'left-pad'",
        "npm ci 2>/dev/null left-pad", "dotnet restore DynaDocs.sln left-pad", "dotnet restore \"my app.sln\" 'left-pad'",
        // DYD-3270: options outside the allow-list, and quoted paths before the verb (DYD-3277).
        "npm install --cache-min=9999 left-pad", "npm install --cache-max=0 left-pad",
        "pnpm --store-dir \"/tmp/my store\" add left-pad", "pnpm --store-dir='/tmp/my store' update left-pad",
        "npm --cache='/tmp/my cache' install \"left-pad\"", "npm --cache \"/tmp/my cache\" install left-pad",
        "pnpm install --store-dir /tmp/s left-pad", "npm install --cache /tmp/c \"left-pad\"",
        "pnpm install --store-dir=/tmp/s 'left-pad'", "npm install -g typescript", "pnpm add -g x",
        // DYD-3270: a hook can't read a requirements file, so a pip restore stays the user's call.
        "pip install -r requirements.lock requests", "pip install -U requests", "python -m pip install -e .",
        "pip install -r DynaDocs.Tests/coverage/requirements.lock",
        "python -m pip install --require-hashes -r DynaDocs.Tests/coverage/requirements.lock",
    ];

    private static readonly string[] NoInstalls =
    [
        "dotnet add reference ../Lib/Lib.csproj", "dotnet add src/App/App.csproj reference src/Lib/Lib.csproj",
        "dotnet restore --locked-mode", "dotnet restore App.csproj --locked-mode",
        "dotnet restore -v q", "dotnet restore -r linux-x64", "dotnet restore --locked-mode && dotnet build --no-restore",
        "npm ci --ignore-scripts", "npm ci --no-audit --no-fund",
        "pnpm -C viewer install --offline --frozen-lockfile", "pnpm install --frozen-lockfile --offline --dir viewer",
        "pnpm install --frozen-lockfile --prefer-offline",
        "pnpm install --frozen-lockfile --ignore-scripts", "npm ci --prefer-offline",
        "pnpm install --frozen-lockfile --store-dir=/tmp/s --offline",
        "pnpm install --frozen-lockfile --store-dir /tmp/s --offline",
        "pnpm --store-dir /tmp/s install --offline --frozen-lockfile",
        "pnpm install", "npm install", "pnpm install --frozen-lockfile",
        "pnpm install --frozen-lockfile --dir client", "pnpm install --frozen-lockfile; pnpm test",
        "pnpm install 2>&1 | tail -5", "pnpm install > log.txt", "npm install 2>&1", "npm ci",
        "yarn install --frozen-lockfile", "yarn workspace web test", "bun install", "uv sync", "uv sync --frozen", "uv sync --locked",
        "uv run pytest", "dotnet restore", "dotnet tool restore", "pnpm test", "pnpm run build",
        "npm run install-hooks", "pip list", "pip freeze", "npm ls", "pnpm list", "uv pip list", "dotnet build",
        "dotnet test", "dotnet list package", "dotnet package list", "dotnet package search json",
        "dotnet package remove Newtonsoft.Json", "dotnet tool list", "dnx --help", "apt list --installed", "brew list", "cargo build", "go build ./...",
        "git commit -m 'pip install x'", "echo pnpm add x", "grep -r \"pip install\" docs",
        // DYD-3270: the allow-listed locked restores, with a temp or worktree-local store, cache or path.
        "pnpm -C viewer install --frozen-lockfile --store-dir /tmp/dyd-3270-store",
        "pnpm install --frozen-lockfile --store-dir=/tmp/s", "pnpm install --frozen-lockfile --store-dir=.pnpm-store",
        "pnpm -C \"my viewer\" install --frozen-lockfile --store-dir \"/tmp/my store\"",
        "pnpm install --frozen-lockfile --store-dir='/tmp/my store'",
        "pnpm install --frozen-lockfile --store-dir /tmp/s 2>&1 | tail -3",
        "npm ci --cache /tmp/npm-cache", "npm ci --cache=\"/tmp/my cache\"", "npm ci 2>&1 | tail -3",
        "dotnet restore DynaDocs.sln", "dotnet restore \"my app/app.sln\"", "dotnet restore; dotnet build",
    ];

    public static TheoryData<string> InstallCommands => [.. Installs];

    public static TheoryData<string> OtherCommands => [.. NoInstalls];

    [Theory]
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
    [Trait("Job", "contract: guard-system-nudges.md a quoted variable is no proof of one argument in PowerShell")]
    public async Task QuotedVariable_StillWarnsInPowerShell()
    {
        await InitProjectAsync("none");
        var first = await ShellAsync("PowerShell", "npm ci --cache \"$env:TEMP/npm\"");
        Assert.Contains("needs the user's permission (npm ci).", first.AssertPreToolUseDenied());
        AssertAllowed("PowerShell", await ShellAsync("PowerShell", "npm ci --cache \"C:/temp/my npm\""));
    }

    [Theory]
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
    [MemberData(nameof(InstallCommands))]
    public async Task Install_MeetsTheNudgeOnce_AndTheSameRetryPasses(string command)
    {
        await InitProjectAsync("none");

        AssertRefused("Bash", await ShellAsync("Bash", command));
        AssertAllowed("Bash", await ShellAsync("Bash", command));
    }

    [Theory]
    [MemberData(nameof(OtherCommands))]
    public async Task RestoreOrOtherCommand_NeverMeetsTheNudge(string command)
    {
        await InitProjectAsync("none");

        AssertAllowed("Bash", await ShellAsync("Bash", command));
    }
}

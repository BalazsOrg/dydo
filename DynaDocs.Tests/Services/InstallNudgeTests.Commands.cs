namespace DynaDocs.Tests.Services;

public partial class InstallNudgeTests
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
        "dnx cowsay",
        "dotnet new install Foo.Templates", "apt install x", "apt-get install x", "sudo apt install x",
        "snap install x", "flatpak install x", "cargo install ripgrep", "go install example.com/x@latest",
        "gem install rails", "brew install jq", "env FOO=1 pip install x", "FOO=1 pip install x",
        "git pull | pnpm add x", "PNPM ADD x",
        "pnpm -C viewer install --frozen-lockfile --store-dir /tmp/s left-pad",
        "pnpm install --frozen-lockfile --store-dir=/tmp/s \"left-pad\"",
        "pnpm install --frozen-lockfile --store-dir '/tmp/my store' left-pad",
        "pnpm -C \"my viewer\" install --frozen-lockfile 'left-pad'", "pnpm install --frozen-lockfile 'left-pad'",
        "npm ci left-pad", "npm ci \"left-pad\"", "npm ci --cache /tmp/c left-pad", "npm ci --cache=/tmp/c 'left-pad'",
        "npm ci 2>/dev/null left-pad", "dotnet restore DynaDocs.sln left-pad", "dotnet restore \"my app.sln\" 'left-pad'",
        "npm install --cache-min=9999 left-pad", "npm install --cache-max=0 left-pad",
        "pnpm --store-dir \"/tmp/my store\" add left-pad", "pnpm --store-dir='/tmp/my store' update left-pad",
        "npm --cache='/tmp/my cache' install \"left-pad\"", "npm --cache \"/tmp/my cache\" install left-pad",
        "pnpm install --store-dir /tmp/s left-pad", "npm install --cache /tmp/c \"left-pad\"",
        "pnpm install --store-dir=/tmp/s 'left-pad'", "npm install -g typescript", "pnpm add -g x",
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
}

---
explains: ["Commands/GuardCommand*.cs", "Models/NudgeConfig.cs", "Services/BashCommandAnalyzer.cs", "Services/BashAnalysis/*.cs", "Services/InstallCommandAnalysis.cs"]
area: understand
type: concept
---

# Guard System: Nudges

[Guard System](./guard-system.md)

## Layer 3: Nudges

Nudges are project-configurable rules in `dydo.json`: a pattern plus a message, at one of three severities.

| Severity | Behavior |
|----------|----------|
| `notice` | `NOTICE:` on stderr, never blocks (exit 0) |
| `warn` | Blocks once with "(Run the same command again to proceed anyway.)"; the retry passes. The pass-through marker lives in `dydo/_system/.local/` (gitignored). A command warn's is keyed by the nudge's pattern hash and the command with whitespace runs collapsed, so only the same command, retried, passes; a different command matching the same nudge is warned on its own. Global, with no agent or session in the key ([Decision 041](../project/decisions/041-dydo-cedes-orchestration-becomes-authoring-knowledge-layer.md)). A marker has no expiry and stays until its retry spends it. |
| `block` | Always blocks |

An executing `dydo mode set` has a built-in warning on every host and direct guard invocation:
run it only as the chief of staff readying overnight mode or ending it; otherwise stop. The first
attempt stops, then the same command's retry passes through the existing command-warn mechanism.
The full command is keyed with whitespace runs normalized, so the opposite transition and other
commands each receive their own warning. Hard blocks run first and leave warning markers intact.
This prevents accidents; it authenticates no role or human approval. After actual execution,
the chief of staff independently runs `dydo mode show` and verifies on/off before announcing it.

- **Command nudges** - regex matched against shell command text. Capture groups substitute into the message (`$1`, `$2`, …) from the first raw match that counts. Every unquoted match counts, including arguments of `rg`, `echo` and unfamiliar wrappers. Unknown quoted operands count too: `script -c`, `su -c`, `tmux` and unfamiliar command-string consumers cannot silence a warning by quoting it. Quoted-data relief is limited to four recorded forms: the single-quoted positional pattern after `rg -n` (with following `--glob` values and paths), the single-quoted positional pattern after `git grep -n -E` or `git grep -n -i -E`, the double-quoted positional pattern after `grep -iE`, and the quoted `-match` right operand in the recorded `Get-CimInstance Win32_Process | Where-Object` predicates on `$_.CommandLine` or `([string]$_.CommandLine)`. Other operands, option forms and quoted text do not inherit that relief. Interpolation, concatenation and malformed syntax earn no exemption. Comments and literal data bodies keep their scoped relief; executable or unknown script bodies count. Known shell/eval/remote command strings are read recursively, so an inner recognized data operand can be exempt while other code in the same string still counts. Quoted executable paths and substitutions retain their warnings. In `rg -n 'text; npm install example' docs; npm install real`, the capture belongs to the real launch. A line that cannot be read for certain matches as its text does.

Body relief follows the complete output chain, including the consumer of an enclosing shell. A literal body printed by `cat` stays counted when that output reaches a shell or an unknown consumer, even through a nested shell's stdin or command string. Ending an inner pipeline with a sequence does not erase that enclosing consumer. Direct harmless nested bodies retain relief. Each body and executable expansion retains its own source ranges and host; identical text in another body cannot lend it an exemption. A PowerShell-shaped here-string in Bash must also place the particular launch inside Bash's quoted text. Unsupported flow or uncertain occurrence transport counts. This bounded analysis does not resolve aliases, follow script files or evaluate file-descriptor routing.

Two shipped nudges carry policy. The **review-block nudge**: a `gh pr create` whose command text has no `Independent review` in it is warned once, because nothing reaches the user that an independent agent has not reviewed and the PR body is where that proof lands ([Decision 045](../project/decisions/045-flow-map-hats-review-tiers-and-working-tree-contract.md) §3). The nudge fires on `gh pr create`; `gh pr new` does not trigger it. It fires the same way behind leading assignments such as `FOO=1`, `TOKEN=$(...)` or `TITLE=a\ b`, and behind a bare `env` with any of the options `-i`, `-u`/`--unset`, `-C`/`--chdir` and `--`, and assignments. Other prefixes slip past it, such as `env -S '...'`, `env -a name`, `/usr/bin/env` and `sudo env`. A `dydo.json` copy of the nudge that still holds its older pattern, which saw only a plain `gh`, is read with the current pattern. When the file holds both copies, the stricter one stays. A body given by file is read too, but only for a lone call. When a `gh pr create` takes its body from `--body-file` or `-F`, the nudge reads that file as that call's body, the same way it reads an inline `--body`. A body file clears only the call that names it, so one call's reviewed file never clears another call in the same command; inline bodies keep the command-text check above. The guard does not emulate the shell to find the file; it reads only what an allowlist admits, so it never reads a different file than the one gh opens. The operand must be written plainly: bare, or wholly inside one pair of single or double quotes, using only letters, digits, `.`, `_`, `-`, `+` and `/`, plus space when quoted. A PowerShell reading also admits `\` and a leading drive such as `C:\`; in a bash reading a backslash keeps the warning. Every reading of the line must give the same operand, standing between plain blanks. The path may hold no `.` or `..` name, no empty name and no trailing separator, and no link on it may point through one either. The guard reads the file as it stands when the hook runs, so nothing else in the line may change it before gh opens it. So the file is read, by an absolute path and a relative one alike, only when the `gh pr create` is the only command on the line. Every reading of the line must hold exactly that one command, with only blanks before it and only blanks or a final line break after it. Any other command joined to it by `;`, `&&`, `||`, a line break, a pipe or `&`, before or after, means the file is not read. So do a subshell, a `{ }` group, a comment, a leading assignment such as `FOO=1`, an `env` prefix, a redirection of any kind (`2>&1` and `<` included), and a heredoc or here-string. The chained form `dydo pr-ready --body f && gh pr create … -F f` therefore warns, and so does `gh pr create … 2>&1 | cat`. Run `dydo pr-ready` as its own command first, then the lone call. No word anywhere in the line may expand, quoted or not. Inside the call, an expansion may hand gh another body file, because gh takes the last one it is given and an `$EXTRA` holding `-F other.md` names another file. Elsewhere, an expansion may run a command the guard cannot see. In a bash reading that rules out a backslash outside single quotes, and an unquoted `$` (`${...}` and `$'...'` among them), backtick, `*`, `?`, `[`, `{`, `}`, `~` or parenthesis. Inside double quotes no `$` or backtick may stand, so `"$TITLE"` and `"$(...)"` keep the warning too. In a PowerShell reading no `$`, `@` or backtick may stand outside single quotes, and no parenthesis, brace, comma or `%` outside any quotes. That rules out a variable or its methods, a splat, a group, a comma list and `--%`. Single-quoted text stays read in either shell. The file must then be a regular file inside the call directory's git work tree after every link resolves, not off-limits, at most 256 KiB and valid UTF-8. Git decides the work tree with any exported `GIT_DIR` or `GIT_WORK_TREE` ignored. The guard only reads the file. Any other body file keeps the warning, with no error: a missing file, a directory, `-` for stdin, an operand with an expansion such as `$(...)`, `$VAR` or `~`, a file outside the tree or reached by a link out of it, an over-size file, or a call directory outside git. At `warn` an honest exception costs one retry; raising it to `block` is the user's edit to `dydo.json`, made only if the discipline erodes.

The **install nudge** warns once when a command installs or adds a library or tool. Retry only
with the user's permission in this conversation or an approved plan or ticket that names the
install. Otherwise stop and ask. A quiet command grants no permission.

The shipped warning reads the shell's command words for `pnpm`, `npm`, `yarn`, `bun`, `dotnet` and
`dnx`. It distinguishes the verb from option values and later arguments. For example,
`npm run test -- -t "should install dependencies"` runs a test. A redirect and its target
consume no argument. In `pnpm install --frozen-lockfile 2>log 'left-pad'`, the package still
triggers the warning. The message quotes the first matching command from the program through
its verb, with the original spelling and quotes.

| Command | When the warning stays quiet |
|---|---|
| `pnpm install --frozen-lockfile` | No package. Supports a project directory (`-C` or `--dir`), `--store-dir`, `--offline`, `--prefer-offline` and `--ignore-scripts`. |
| `npm ci` | No package. Supports `--cache`, `--ignore-scripts`, `--prefer-offline`, `--no-audit` and `--no-fund`. |
| `dotnet restore` | At most one project or solution path. Supports `--locked-mode`, `-v level` and `-r runtime`. |

Each path is one shell word, which can include quoted spaces. In Bash it can also hold a
double-quoted plain variable, as in `npm ci --cache "$HOME/.npm"`. The store and cache options
accept both `--name path` and `--name=path`. Unlisted options such as `dotnet restore --no-cache`
still warn. Bare `pnpm install` and `npm install` stay quiet.
`dotnet add [project.csproj] reference other.csproj` connects projects without an install warning.
`dotnet add [project.csproj] package Name` still warns.
The JavaScript package managers warn on `add`, `dlx`, `create`, `update`, `up`, `upgrade`,
`link` and `install` or `i` with a package. Yarn's `global` and `workspace <name>` may come first.
.NET's noun-first `dotnet package add` and `dotnet package update` warn. So do `dotnet tool exec` and
`dnx`, which fetch and run a package. `dotnet package list`, `search`, `remove` and `download` stay quiet.

In Bash, a quoted number stays an argument. Both `--store-dir '2'>log` and
`--store-dir '2'<<<x` give pnpm a directory named `2`. A package after either form warns.
In `--store-dir 2>log /tmp/s`, the unquoted `2` selects stderr and `/tmp/s` is the directory.
In `npm ci 2>&1>build.log`, the `1` belongs to the first of two adjacent redirects. This
restore stays quiet. A package after `build.log` still warns.
The combined output redirects `&>` and `&>>` take no leading descriptor, so
`npm install 2&>log` requests the package `2`. A brace list such as `npm install {chalk,ora}`
also warns, even when the shell reader stops at the opening brace.

Before the verb, npm's `--loglevel` and Yarn's `--cwd` each take a value. An npm flag such as
`--global` can stand alone or take an explicit `true` or `false`. All three forms leave the
following install verb visible.

The guard checks the spelling of each command word before treating a restore as quiet.
In Bash, `--cache './artifacts/'*` can supply both a cache path and a package. Quoting the
whole path as `'./artifacts/*'` or escaping the star as `./artifacts/\*` keeps it literal.
An unset variable in `--cache $CACHE run install 'left-pad'` can leave `run` as the cache
path and `install` as the verb. In Bash, `"$CACHE"`, `"${CACHE}"` and `"${CACHE:-/tmp}"` always stay
one argument, so they keep a restore quiet, as do a `~` path and a leading `NAME=$VALUE`. `"$(...)"`,
`"$@"` and `"${array[@]}"` keep the warning. PowerShell can drop an empty quoted variable, so there
every variable outside single quotes warns. The guard never looks up variables or expands paths.
A separate check still refuses a variable beside a write to a file, as in
`npm ci --cache "$HOME/.npm" 2>build.log`. Write the path out there.

Possible expansion, an uncertain option value or a gap in the shell reading keeps the
stored warning. For an unknown shell, both readings must support clearing it. Unfamiliar
syntax can therefore warn even on a restore, such as one split over lines with `\`.

Other installers and commands the shell reader cannot resolve still use the stored pattern.
It covers `npx -y`, `uv add`, `uv pip install`, `uv tool install`, `uvx`, `pipx`, `pip install`,
`dotnet add`, `dotnet tool install`, `dotnet workload install`, `dotnet new install`, and installs
with `apt`, `snap`, `flatpak`, `cargo`, `go`, `gem` and `brew`. A `pip install -r` still warns
because the hook cannot establish whether the file names a new dependency. `uv sync --frozen`
stays quiet.

This check stops accidents, and it is best effort. It knowingly misses a command in a shell script
or an unfamiliar wrapper, a program or verb the shell builds from a variable, `npx` without `-y`,
`npm exec`, and rare verb aliases such as `npm in`.

`dydo init` ships the warning. `dydo adopt` adds it when crossing 3.6.0 unless the same
command pattern is already present. The guard recognizes the shipped warning by that pattern
and its `warn` severity. Older patterns, edited patterns and other severities keep their regex
behavior. The guard leaves the project's `dydo.json` untouched.

**Shipped defaults and self-healing:** the indirect-dydo-invocation nudges (`npx dydo`, `dotnet dydo`, `python dydo`, …) are severity-pinned - `MergeSystemNudges` reconciles config against the shipped set on every nudge evaluation, in memory and without rewriting `dydo.json`: a deleted block-default is re-added, a downgraded severity is restored to `block`, and a nudge still carrying a known-stale shipped message is healed to the current text or dropped if its default was retired. A message the user customized matches no known-stale text and is never clobbered.

---

## Related

- [Guard System](./guard-system.md)

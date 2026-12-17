---
area: project
type: reference
---

# DYD-3319 - The guard-shell tests, rebuilt from the spec

[DYD-3319](https://linear.app/bodnar-balazs/issue/DYD-3319) is the guard-shell area of
[DYD-1741](https://linear.app/bodnar-balazs/issue/DYD-1741). It follows the method in
[dyd-1734-guard-hook-rebuild.md](./dyd-1734-guard-hook-rebuild.md). Base:
`origin/feature/dydo-4-0-0` at `e32ce33b10044dc0e272ec3420e2c86764c48017`. The trap pass reads the
old tests from that commit.

This is the skeleton written by L0 ([DYD-3442](https://linear.app/bodnar-balazs/issue/DYD-3442)).
Each leaf fills in its own rows. L7, the join, writes the counts and the final text.

## Leaves

| Leaf | Scope |
|---|---|
| L1 | Dangerous commands: the built-in denylist and how it anchors a command |
| L2 | Hidden programs: inline interpreter code and a Python program on stdin |
| L3 | Bypass detection and literal data |
| L4 | Shell readings: PowerShell's reading, dialect choice, the reader's bounds |
| L5 | File operations and the path tiers, through the shell |
| L6 | Nudges through the shell, and the refusal order |
| L7 | Join: this record, unused `GuardRetroCommands.cs` members, `GUARD_CLASSES`, full suite, the area PR |

Every case drives `dydo guard` as a hook call: `Bash`, `PowerShell` or a Codex shell tool name.
None uses the CLI `--command` lane, which DYD-3321 owns. Every case must survive DYD-2257's
rebuild of the shell analysis, so no case calls `BashCommandAnalyzer` or `ShellReader` directly.

## Spec sources

- `dydo/understand/guard-system-bash.md` (Layer 2: Bash Command Analysis), cited below as **bash**.
- `dydo/understand/guard-system-denylist.md`, cited as **denylist**.
- `dydo/understand/guard-system-paths.md`, cited as **paths**, and `dydo/files-off-limits.md`,
  cited as **off-limits**, where a shell command reaches the path tiers.
- `dydo/reference/configuration.md` (Nudges), cited as **config**.
- `dydo/understand/guard-system-nudges.md` (Command nudges, Body relief, Shipped defaults), cited
  as **nudges**. It is L6's spec source by the coordinator's ruling on gap G1: it holds the
  launch-word and indirect-dydo text the carried-in rows test.
- DR 055, cited as **DR 055**.

## Behaviour list

Each behaviour gets at least one boundary row. Where the spec names a must-pass twin, the twin is
part of the behaviour. Expected values come from the spec text, never from the code.

### L1 - Dangerous commands

| # | Behaviour | Source |
|---|---|---|
| B01 | A dangerous command is refused outright, before nudges and path analysis, for every caller, even when it names no local file. The identical retry is refused too. | bash 1; denylist |
| B02 | Recursive root or home delete is refused: `rm -rf /`, `~`, `/*`, `*`, `./`, `/Users`, `"$HOME"`, `--no-preserve-root`, PowerShell `Remove-Item -Recurse -Force /`, `C:\`, `~`. `rm -rf /tmp/build-cache` passes. | bash 1; denylist |
| B03 | Fork bombs are refused. | bash 1 |
| B04 | Disk writes and formats are refused: `dd` to any `/dev/*` but `/dev/null`, a redirect onto a disk device, `mkfs*`, destructive `diskutil` verbs. `dd … of=backup.img` and `of=/dev/null` pass. | bash 1; denylist |
| B05 | Download-and-execute is refused: `curl`/`wget` piped into a shell (`sudo zsh` included), `iwr`/`Invoke-WebRequest` or `DownloadString` into `iex`. `curl … \| jq` passes. | bash 1; denylist |
| B06 | base64 or hex decoded into an interpreter is refused. | bash 1 |
| B07 | `eval` of variable content is refused. | bash 1 |
| B08 | History clearing (`history -c`, truncating the history file, deleting PowerShell's history) is refused. | bash 1 |
| B09 | Security disables (`setenforce 0`, firewall flush) and shadow or passwd access are refused. | bash 1 |
| B10 | Privileged delete (`sudo` with optional flags, values or `--`, then `rm`) is refused. `sudo brew services restart` passes. | bash 1; denylist |
| B11 | Destructive Git pushes are refused: `-f`, `--force`, `--delete`, `-d`, `+ref`, `:ref`. `--force-with-lease`, a normal push and a dry run pass. | bash 1; denylist |
| B12 | Git recovery removal is refused: reflog expiry `now`, gc prune `now` or `all`. Dated expiry and prune pass. | denylist |
| B13 | System-wide permission changes (`chmod -R 777 /`, `chown -R … /`) are refused. A named file or directory passes. | bash 1; denylist |
| B14 | Destructive GitHub CLI calls are refused: repo, release, secret and key delete, API DELETE, public visibility, `gh auth token`. Repo view, API GET/POST and auth status pass. | bash 1; denylist |
| B15 | Credential stores are refused: named password CLIs, sensitive `op` subcommands, keychain password verbs, GPG secret export, `.password-store` paths, named password `.app` bundles at any path, and their launch or removal. `op --version`, a certificate lookup, a public GPG export and unrelated apps pass. | bash 1; denylist |
| B16 | `pass`/`gopass` is refused only where a command line runs it: with a subcommand, a flag or one name, whatever quoting or redirection follows, including inside `bash -c`, a heredoc a shell runs, or `$(…)`. A heredoc body, a Python `pass` statement, a quoted `grep PASS` and a PR body saying "pass" are no access. | denylist |
| B17 | A command-shaped rule matches at command position: path-qualified, or after line start, whitespace or a separator (`;`, `&`, `\|`, `(`, `)`, `{`, `}`, backtick, `!`, `\`). So `sudo`, `nice`, `xargs`, `ssh host`, assignments and keywords need no wrapper list. | denylist |
| B18 | A quote starts a command only after a shell `-c` flag or an `ssh` remote command: `echo 'dd … of=/dev/loop0'` passes. `dd` writes to `sd*`, `nvme*`, `vd*` and `mmcblk*` still block anywhere in the text, and a command named after whitespace in quoted prose (`echo 'sudo dd … of=/dev/sda'`) fails closed. | denylist |
| B19 | A line that cannot be read for certain (an unbalanced quote, a pipe into a shell) keeps the text's verdict for the password-store rule. | denylist |
| B20 | Every dangerous rule has a 250 ms match timeout. A command that exceeds it is refused as too complex to verify. | denylist |
| B21 | Generic `git reset` and `git clean` are not on the list; the path checks still apply to what they extract. | denylist |
| B22 | The rules cannot be configured away. | bash 1 |
| B23 | The rules match the same under every process culture (the DYD-610 Turkish and Azeri casing trap). | denylist (case-insensitive rules); trap |

Raw worktree removal (bash 1) is not in this area. Its tests, `GuardWorktreeRemovalTests.cs`, stay
with DYD-3320.

### L2 - Hidden programs

| # | Behaviour | Source |
|---|---|---|
| B24 | Inline interpreter code is refused whatever it touches: `python -c`, `node -e`, `ruby -e`, `perl -e`, `php -r`. | bash 1; paths; off-limits |
| B25 | A Python program on stdin is refused: `python -` or `py -`, or `python` given no script while a heredoc, here-string, pipe or `<` redirection feeds it. The refusal says to use the file tools or a script file, and that a protected-file change goes to the user. | bash 1; paths |
| B26 | Python started by a runner's `run` subcommand is read by one shape: the runner's first operand is `run` and Python is the first operand after it, options allowed before each, and a word after an option may be its value. `uv run python -`, `poetry run python3 -`, `uv --directory tools run python -` and `uv --directory run run python -` are refused. `uv run python script.py`, `uv run python -m pytest`, `poetry run pytest` and `uv pip install …` pass. | paths |
| B27 | Not recognised: Python behind a runner with no `run` subcommand (`uvx python -`, `pyenv exec python -`) or behind a second runner (`uv run poetry run python -`). A fed `python` word another tool's `run` receives is refused (`echo x \| cargo run -- python`). | paths; off-limits |
| B28 | The feed is read as the shell reads the line: a `<` or `\|` in a comment or quoted text feeds nothing. A pipe feeds the first command of a `( )` or `{ }` group and the inside of a `$(…)` or backtick substitution, quoted or not. | paths |
| B29 | Nothing is fed, so these pass: a bare `python`, `command -v python3`, `xargs python3`, a quoted mention, `ps aux \| grep python`, `python # < input`. | bash 1; paths |
| B30 | Any other interpreter reading a program from stdin (`node - <<'EOF'`, `cat x.js \| node`, `ruby`, `perl`) gets no blanket refusal and its program is not followed. The raw-text and path checks still read its line and body as shell text: a `perl <<'EOF'` body with `open F, '>', 'notes.md'` is refused as an unverifiable write, while a `node -` body calling `writeFileSync` passes with a warning. | paths |
| B31 | A script file runs unfollowed: `python tools/x.py` that writes a protected file is not stopped. | paths; off-limits |

### L3 - Bypass detection and literal data

| # | Behaviour | Source |
|---|---|---|
| B32 | Command substitution, base64 or hex decode, variable expansion and embedded newlines each warn on stderr, and the command proceeds (`cat $FILE`). | bash 4 |
| B33 | Any of them with an extracted write, delete, move, copy or permission change is refused outright (`echo x > $OUT`). | bash 4 |
| B34 | A quoted-delimiter heredoc body (`<<'EOF'`, `<<"EOF"`) or a `@'…'@` body that only data commands read is literal: `cat > notes.md <<'EOF'` holding `$5` or backticks writes its literal destination. | bash 4 |
| B35 | An expanding body (`<<EOF`, `@"…"@`) is still searched, apostrophes and all: `Don't $(rm dydo/index.md) it's` in a `<<EOF` body is refused. | bash 4 |
| B36 | A body is data only when its consumers are `cat`, `tee`, `grep`, `echo`, `Write-Output`, `Set-Content`, `Add-Content` or `Out-File`, named as such, and every command it is piped on to is one of them. Any other consumer, under any path or quoting, keeps the body as code (`bash <<'EOF'`, a quoted Git-bash path, `. /dev/stdin`, `\| sudo bash`, `\| wsl bash`, `iex @'…'@`, `{ cat …; } \| bash`, `bash` after the terminator). | bash 4 |
| B37 | The body's line must be the command's first line of code, read for certain by every shell as simple commands joined by `;`, `&&`, `\|\|` or pipes: no group, substitution, compound command, line continuation or pipe carried to the next line. | bash 4 |
| B38 | A runner named in a comment or argument feeds nothing (`cat > helper.sh <<'EOF' # bash script`, `grep -c bash <<'EOF'`). A command before or after the body's command is its own (`mkdir -p docs && cat > docs/a.md <<'EOF'`, `cat > run.sh <<'EOF' && bash run.sh`). | bash 4 |
| B39 | A delimiter is letters, digits, `_` and `-`, quoted or not (`<<'END-OF-FILE'`). Text after the terminator is read from the original command, so no quote or comment of the opener line reaches into it. | bash 4 |
| B40 | A line break counts only where it separates commands. One in a double-quoted word, in a data body, ending an opener or delimiter line, or a blank or comment-only line (trailing breaks after a terminator) does not. One in single-quoted text counts unless that text is literal data. | bash 4 |
| B41 | A here-string in a command bash may run must read to bash as words of that command. | bash 4 |
| B42 | Single-quoted text is literal data only when the whole line is one `sed`, `printf` or `echo` that runs none of it, and both bash's and PowerShell's readings find that one command for certain: no `;`, `&&`, `\|\|`, `\|`, `\|&`, `&`, group, subshell, substitution, process substitution, heredoc, here-string, continuation, compound command or assignment word. Both readings hold whatever shell the call declares, and must hold the quote in the same word. | bash 4 |
| B43 | No character outside single quotes may read as a break or be unmodelled: a carriage return, any other control character but tab and line feed, NEL, a Unicode line or paragraph separator. | bash 4 |
| B44 | `sed` qualifies only with one `s` script, flags limited to `g`, `p`, `i`, `I`, `m`, `M` or a count, and options on the closed list (clusters of `-n -E -r -s -z -u` that may end in a bare `-i`; `--in-place`, `--posix`, `--regexp-extended`, `--separate`, `--null-data`, `--unbuffered`, `--quiet`, `--silent`, `--sandbox`). No backup suffix, no `-e`, `-f`, `-l` or other option, no `e` or `w` flag. | bash 4 |
| B45 | `printf` takes no option and no `%n`. `echo` takes no word PowerShell reads as a parameter, so `-n`, `-e` and `-E` remove the relief. | bash 4 |
| B46 | No text outside single quotes either shell may read otherwise: `$'…'`, a lone `&`, a caret, `--%`, a typographic quote anywhere, a glob `*`, `?` or `[`, a brace, a tilde, an `@` splat. | bash 4 |
| B47 | The relief changes the search only: a decode, `$'\n'` or `%0a` is still found in literal data; the file operations of a substitution inside it are still extracted (``sed -i 's#`rm dydo/index.md`#y#' notes.md`` is refused as a protected delete); the destination is checked. | bash 4 |
| B48 | The GS-02 `sed -i` writes chained with `git diff`, `add`, `status`, `commit` or `log` stay refused. | bash 4 |
| B49 | Everything else is searched as before: double-quoted text, a redirect target or `<<<` word, a comment, `grep`, `head`, `git`, `awk`, a command string or runner (`bash -c`, `eval`, `iex`, `cmd /c`, `env -S`, `pwsh -Command`, `ssh`, `watch`, `su -c`, `script -c`, `xargs`, `find -exec`, `docker`/`kubectl exec`, `tmux`), and data piped or fed to a program. `echo don\'t $(rm dydo/index.md) won\'t` is refused for every caller. | bash 4 |
| B50 | Accepted residuals, recorded under Known residuals below, never as rows. | bash 4 |
| B51 | A data body a command only reads is no command, so a body line such as `rm notes.md` extracts nothing. | bash 5 |

### L4 - Shell readings

| # | Behaviour | Source |
|---|---|---|
| B52 | Every rule reads a line as its shell reads it, by pwsh 7.6.9's reading for PowerShell. Bash's reading keeps a carriage return, typographic quotes and a caret as word text. | bash PowerShell's reading |
| B53 | Bare carriage return, outside quotes: pwsh ends a statement and a `#` comment there, ends a here-string opener line, and continues the line after a backtick between words. `echo 'x'<CR>iex '…'` runs `iex`, and it is read. Inside quotes it is literal. A CR that a LF follows is half of a CRLF, never bare. | bash PowerShell's reading |
| B54 | The embedded-newline check counts a bare CR as a break in every dialect, including inside a double-quoted span unless every reading holds that span in a word (`echo a > notes.md # x"<CR>Remove-Item …<CR># y"` is refused). | bash PowerShell's reading |
| B55 | File-operation extraction reads a bare CR both ways in every dialect: `echo hello<CR>rm dydo/index.md` is refused for pwsh's `rm`; `rm <CR> dydo/index.md` and `bash -c 'rm <CR> dydo/index.md'` for bash's. A bash call can be refused for what pwsh would run. | bash PowerShell's reading |
| B56 | Typographic quotes `‘ ’ ‚ ‛` act as `'` and `“ ” „` as `"` for pwsh; any member closes any other of its family, a doubled one is literal, the other family is literal inside. `echo 'a’; gh pr create` runs `gh`. Also in a here-string opener and terminator. | bash PowerShell's reading |
| B57 | The literal-body relief takes a here-string's body only when pwsh does not end it sooner: a break then a quote of the opener's family then `@` keeps it code. A bare CR around a body ends a line too, so a comment cannot hide code before the opener (`# x<CR>iex (`) or a pipe after the terminator (`# c<CR>\| iex`). | bash PowerShell's reading |
| B58 | Where bash may run the call, an opener hidden from bash by a comment (`# x<CR>@'…`) leaves the body as code. A CRLF-ended write after a terminator (`@'…'@ \| Set-Content notes.md<CR><LF>echo done`) is allowed. | bash PowerShell's reading |
| B59 | A caret before a letter, digit, caret or line end reads alike in pwsh and cmd. Before anything else the reading holds both commands and is uncertain: no rule takes the line as certain. | bash PowerShell's reading |
| B60 | A backtick before CRLF continues a pwsh line only between words (DYD-665); inside a word the statement ends at the LF and the next line is its own command. A quoted argument opened between words ends at its closing quote, so a backtick after it continues. cmd's caret before CRLF continues the line. | bash PowerShell's reading |
| B61 | A declared shell can hand text to the other, so both readings are required whatever shell the call declares (a Codex `["pwsh", "-Command", …]` envelope read as bash). An unknown shell is read both ways. | bash 4; bash PowerShell's reading |
| B62 | Codex's shell tool names reach the shell guard as Claude's Bash does (#295). | bash; trap |
| B63 | `--host claude` reads a Bash call as bash (DYD-1734 Q11). | DYD-1734 ruling |
| B64 | A protected-file delete hidden behind bash's backslash-CRLF continuation is still refused (the one refusal the DYD-898 residual keeps). The residuals themselves are recorded under Known residuals below, never as rows. | bash Residuals |
| B65 | A command past 1 MiB is refused on every attempt; one of exactly 1 MiB is within the bound. Nesting past the reader's bound is refused as too complex, promptly. Ported as DYD-723 traps (gap G2 ruling). | DYD-723 traps |

### L5 - File operations and the path tiers, through the shell

| # | Behaviour | Source |
|---|---|---|
| B66 | A chained `cd /path && command` is refused, with coaching to run `cd` separately or use absolute paths. It is skipped for dydo's own commands. | bash 3 |
| B67 | The command is tokenized into reads (`cat`, `grep`), writes (`tee`, `>`, `>>`, `sed -i`), deletes (`rm`), copies and moves (`cp`, `mv`) and permission changes (`chmod`), and each extracted path is checked on its own. A chain cannot smuggle a guarded path past the guard. | bash 5 |
| B68 | An off-limits path is refused for every operation a shell command extracts, read included, in the `BLOCKED: Path is off-limits` form with the pattern. | paths; bash 5 |
| B69 | A protected path is refused for every extracted operation that is not a read of it (write, delete, move, copy, permission change), with `Detected:` naming the operation. `cat`, `head` and search pass. The whitelist does not apply. | paths; off-limits |
| B70 | `mv` and `cp` read their source and write their destination: moving a protected file away, copying over one and copying an off-limits file out are each refused. | bash 5; carried in |
| B71 | A fd-numbered redirection writes its target like plain `>` (DYD-640); fd duplication and sinks such as `/dev/null` write no file. | bash 5; trap |
| B72 | A command whose name is a variable (`$CMD file`) is unknown, so its path arguments are uncertain writes. | bash 5 |
| B73 | A PowerShell assignment from a content reader (`$p = Get-Content notes.md`, spaced or not; `gc`, `cat`, `type`, `Select-String`) is a read of that path. Any other assignment stays unknown. | bash 5 |
| B74 | A `bash -c` / `sh -c` inner command is analysed for its file operations (#85). | bash 4–5; trap |
| B75 | A dydo command line such as `dydo index` or `dydo fix` has no file path to extract and passes, while dydo commands still meet the path checks for any path they name. | paths; bash |
| B76 | The off-limits patterns match through the shell as they do for direct tools: glob syntax, case-insensitive on every platform, an absolute path inside the project matched as repo-relative, whitelist lifts only configured patterns, never `dydo/_system/**`. | paths; off-limits |
| B77 | An agent shell write to a host memory folder is refused: Claude's `projects/*/memory/` and `agent-memory*/` under `~/.claude`, any `~/.claude*` profile and `CLAUDE_CONFIG_DIR`, the `autoMemoryDirectory`, the project's `.claude/agent-memory*/`, and Codex's `$CODEX_HOME/memories/`. Reads pass. Both the top-level lane and the worker lane. | paths; DR 055 |
| B78 | Git commands the shell rules pass (stash, merge and other non-destructive git) are allowed. | carried in (DYD-1734 cut) |

### L6 - Nudges through the shell, and the refusal order

| # | Behaviour | Source |
|---|---|---|
| B79 | Command nudges are evaluated after the dangerous-pattern check and before any path is extracted. | bash 2; denylist |
| B80 | The guard fires on dydo's own commands too: dangerous patterns, nudges and path checks apply; only the `cd` coaching is skipped. A dydo command first in a chain does not lift the checks from the rest (#155). | bash |
| B81 | Every unquoted match counts, including arguments of `rg`, `echo` and unfamiliar wrappers. Unknown quoted operands (`script -c`, `su -c`, `tmux`, unfamiliar command-string consumers) count too. A line that cannot be read for certain matches as its text does. | nudges |
| B82 | Quoted-data relief is limited to four recorded forms: `rg -n '…'`, `git grep -n [-i] -E '…'`, `grep -iE "…"`, and the quoted `-match` operand of the recorded `Get-CimInstance Win32_Process \| Where-Object` predicates. Other operands earn none. | nudges |
| B83 | Comments and literal data bodies keep their relief; executable or unknown script bodies count. Known shell, eval and remote command strings are read recursively. Quoted executable paths and substitutions keep their warnings. In `rg -n 'text; npm install example' docs; npm install real` the capture belongs to the real launch. | nudges |
| B84 | Body relief follows the complete output chain, an enclosing shell's consumer included; a sequence ending an inner pipeline does not erase it; identical text in another body lends no exemption; a PowerShell-shaped here-string in Bash must put the launch inside Bash's quoted text. Unsupported flow counts. | bash (nudge body relief); nudges |
| B85 | Which launch words a command nudge sees (DYD-406): a real launch meets its nudge; launch words in text a command only reads meet none. | nudges; carried in |
| B86 | The shipped indirect-dydo nudges (`npx dydo`, `dotnet dydo`, `python dydo`, `bash -c`, `dotnet tool run`, …) are block-pinned whatever `dydo.json` says (#64), and read through the forms a command line takes (`npx -q`, `--yes`, chains). `dotnet run` and other look-alikes pass. | nudges; carried in |
| B87 | A nudge match that times out is refused, not waved through (DYD-610). | config; trap |
| B88 | Group-word origins keep a nudge's verdict and retry: a comment or data in a nested group spends no warn (DYD-723). | nudges; trap |
| B89 | DYD-386 order: a hard block wins over a matching warn and spends no warn marker, for each further hard-block kind — the worker refusal, the dangerous rule, the bypass rule, a protected and a host-memory shell op, the cd chain. | carried in |

## Gaps

Each gap carries the coordinator's ruling.

| # | Gap | Ruling |
|---|---|---|
| G1 | DYD-3319's spec sources omit `guard-system-nudges.md`, which holds the command-nudge matching text B81–B86 rest on. | Added to L6's spec sources above. |
| G2 | The 1 MiB length bound and the nesting bound (B65) have no spec text in this area's sources; they come from DYD-723's traps. | L4 ports them as DYD-723 traps. |
| G3 | The documented residuals are pass-throughs the spec names. A must-pass row would pin a known gap that DYD-2257 may close. | One line each under Known residuals; no row pins a known pass-through. |
| G4 | DR 055 §3: Codex writes memories from a process the guard never sees. Not testable at the hook. | No action. |
| G5 | `GUARD_CLASSES` in `.github/workflows/ci.yml` named the three deleted classes, and guard-windows fails when a listed class is missing. | L0 removed them in its own commit after the wipe. L7 adds the area's new classes. |
| G6 | `DynaDocs.Tests/Services/StartupHook.cs` served only `DangerousPatternCultureTests`. | L1 reuses it for B23 if it fits; otherwise L7 removes it. |

## Known residuals

The spec names these as pass-throughs the guard accepts, since it stops accidents, not a bypass.
No test pins any of them.

- A literal written by a relieved `sed`/`printf`/`echo` or quoted heredoc into a file a later call runs, such as `.git/hooks/pre-commit`: the guard does not follow a file into a later call (bash 4).
- Pre-existing state: a file an earlier call left (one named `-f`), a profile, alias or git configuration set before the call (bash 4).
- cmd's own handling of a bare carriage return is not modelled (bash Residuals).
- File-operation extraction does not know typographic quotes, so `echo 'a’; Remove-Item notes.md; ’b'` extracts no delete and `Remove-Item ‘dydo/index.md’` is not matched (DYD-661).
- The command string `iex` or `Invoke-Expression` runs is not searched for file operations, so `iex 'Remove-Item dydo/index.md'` passes (DYD-666).
- bash's backslash-CRLF continuation can hide the next line's command from the guard; a PR merge there is not refused (DYD-898). A protected-file delete in that shape is still refused (B64).
- Python behind a runner with no `run` subcommand or behind a second runner is not recognised (B27), and a script file's own file operations are not followed (B31).
- The install nudge and command-nudge analysis do not resolve aliases, follow script files or evaluate file-descriptor routing (nudges).

## Out of area

| What | Goes to |
|---|---|
| Raw worktree removal (`GuardWorktreeRemovalTests.cs`) | DYD-3320 |
| Merge-route and PR-ready rules, the review-block nudge's body file | DYD-3320 |
| The CLI `--command` lane | DYD-3321 |
| Nudge enforcement itself, the install nudge, new-file nudges, the DYD-386 order for a block nudge, the off-limits tier and a new-file block | DYD-1734 (kept) |
| Path tiers for direct tools | DYD-1734 (kept) |

## Traps ported and dropped

Stub. Each leaf lists the old rows it read, from `e32ce33b1`, and what became of each.

## Plants

Stub. Each leaf adds its plant table, as in the DYD-1734 record.

## Counts and times

Stub. L7 fills this in.

| | Cases (rows) | Test duration | Wall |
|---|---|---|---|
| Old area | ~1,794 (DYD-1520 count) | | |
| New area | | | |

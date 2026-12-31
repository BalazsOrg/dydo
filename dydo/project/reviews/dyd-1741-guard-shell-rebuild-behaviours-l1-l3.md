---
area: project
type: reference
---

# DYD-3319 - Guard-shell behaviour list, B01-B51 (L1-L3)

Part of the area record [dyd-1741-guard-shell-rebuild.md](./dyd-1741-guard-shell-rebuild.md). B52-B89
are in [dyd-1741-guard-shell-rebuild-behaviours-l4-l6.md](./dyd-1741-guard-shell-rebuild-behaviours-l4-l6.md).
Spec sources and their short names (**bash**, **denylist**, **paths**, **off-limits**, **config**,
**nudges**, **DR 055**) are listed in the area record.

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
| B50 | Accepted residuals, recorded under the area record's Known residuals, never as rows. | bash 4 |
| B51 | A data body a command only reads is no command, so a body line such as `rm notes.md` extracts nothing. | bash 5 |

---
area: project
type: reference
---

# DYD-3319 - Guard-shell behaviour list, B52-B89 (L4-L6)

Part of the area record [dyd-1741-guard-shell-rebuild.md](./dyd-1741-guard-shell-rebuild.md). B01-B51
are in [dyd-1741-guard-shell-rebuild-behaviours-l1-l3.md](./dyd-1741-guard-shell-rebuild-behaviours-l1-l3.md).
Spec sources and their short names are listed in the area record; residuals named below are under
its Known residuals.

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
| B64 | A protected-file delete hidden behind bash's backslash-CRLF continuation is still refused (the one refusal the DYD-898 residual keeps). The residuals themselves are recorded under the area record's Known residuals, never as rows. | bash Residuals |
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

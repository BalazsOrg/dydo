---
area: project
type: reference
---

# DYD-3450 - Guard-shell L5: file operations and the path tiers, through the shell

[DYD-3450](https://linear.app/bodnar-balazs/issue/DYD-3450) is leaf L5 of
[DYD-3319](https://linear.app/bodnar-balazs/issue/DYD-3319). It follows
[the DYD-1734 method](./dyd-1734-guard-hook-rebuild.md) for behaviours B66-B78 of
[the area record](./dyd-1741-guard-shell-rebuild.md). Base: `dyd-3319-guard-shell` at `d19128c4d`.
The trap pass read the old tests at `e32ce33b1`. This record is the author's; it claims no
independent review.

## The cases

The cases are four classes in `DynaDocs.Tests/Integration/GuardShell/`, on a shared base,
`GuardShellFileCaseBase`. Each case drives `dydo guard` with a hook payload: Claude's `Bash` tool
through its installed hook (`--host claude`, so bash's reading decides on every platform) or the
`PowerShell` tool. A row with `wkr-1` carries an `agent_id` and runs in the worker lane. No case
uses `--command`, which DYD-3321 owns. No case runs a shell, git or any other process: the guard
starts git only for a push or a PR call, and no row makes one. Expected values come from the spec
text or from the row's own input, never from production code or wording.

The base writes the case's own `dydo/files-off-limits.md`:
- five off-limits patterns: `.env*`, `**/secrets.json`, `**/vault/**`, `file?.cs`, `Commands/*`;
- one protected path of its own, `docs/charter.md`, besides dydo's;
- a whitelist listing `.env.example`, `**/vault/public/**`, `dydo/_system/**` and `dydo.json`.

So no expected pattern comes from the file dydo ships.

| Class | Methods | Rows | Behaviours |
|---|---|---|---|
| `GuardShellOffLimitsTests` | 5 | 130 | B67, B68, B76 |
| `GuardShellProtectedTests` | 6 | 67 | B69, B70, B75, B78 |
| `GuardShellExtractionTests` | 6 | 79 | B66, B70, B71, B72, B73, B74 |
| `GuardShellHostMemoryTests` | 4 | 59 | B77 |

| # | Where it is proved |
|---|---|
| B66 | `ChainedCd_IsRefusedWithCoaching_ExceptForDydo`: `&&` and `;`; quoted and bare paths; `cd`, `pushd`, `Set-Location`, `sl`, `Push-Location`; the worker lane. A lone `cd` passes, and so does a chain ending in dydo. |
| B67 | `EveryShellFileOperation_…`: 69 operation templates in 94 rows (43 bash, one PowerShell, 25 in both), each refused on `.env.local` and allowed on `notes.txt`. The templates cover reads, writes, deletes, copies, moves, permission changes, chains (`;`, `&&`, `\|\|`, `\|`), `bash -c` and a substitution. |
| B68 | The same method and `OffLimitsPath_InTheWorkerLane_IsRefused`. The refusal names the tier, the matched pattern and the path, in both lanes. |
| B69 | `ProtectedPath_EveryShellChange_IsRefusedNamingTheOperation` asserts the Path line, and a Detected line whose kind, in the spec's words, and whose command each match the row. `ProtectedPath_SedInPlace_…` asserts the spec's own `Detected: Write via sed -i`. `ProtectedPath_ShellRead_Passes` and `ProtectedPath_ByItsAbsolutePath_…` cover reads and absolute paths. |
| B70 | Protected moves and copies in both directions, `cp -t`, `Copy-Item -Destination`. Off-limits `cp`/`mv`/`Copy-Item`/`Move-Item` out. Host memory moved away, or copied in by the last path, by a separate destination flag, by `--target-directory=`, or by robocopy's second path. |
| B71 | `DescriptorRedirection_ToAGuardedPath_IsRefused` and `SinkOrDuplication_BesideADollarWord_WritesNoFile` (DYD-640). |
| B72 | `VariableCommandName_WithAPathArgument_IsRefused`: `$CMD`, a backtick and `$(…)` as the command name. With no path argument, the twin passes. |
| B73 | `PowerShellAssignment_FromAContentReader_IsARead`: each of the five readers, spaced and unspaced, and the two GS-01 retro commands. |
| B74 | `ShellCommandString_IsAnalysedForItsFileOperations`: `bash`, `sh`, `zsh`, a `-xc` cluster and a chain inside the string. |
| B75 | `DydoCommand_Passes_ButMeetsTheTiersForAPathItNames`. |
| B76 | `OffLimitsPattern_MatchesThroughTheShell_OnlyWhereItMatches` (`**/`, a trailing `**` across folders, `*`, `?`, case, `..`, a basename pattern in a folder, a quoted PowerShell backslash path), `AbsolutePathInsideTheProject_…` and `Whitelist_LiftsOnlyTheConfiguredPatterns_…`. |
| B77 | Every root DR 055 names, each with a beside-it twin: `~/.claude`, a `~/.claude*` profile, `CLAUDE_CONFIG_DIR`, the user, project and local `autoMemoryDirectory`, the project's `.claude/agent-memory*`, `$CODEX_HOME/memories`, and `~/.codex` when `CODEX_HOME` is unset. Every change kind, `..` both ways, both lanes. Reads and a copy out pass. |
| B78 | `GitCommandTheShellRulesPass_IsAllowed`: stash, merge, status, commit, diff and log, also on a protected path. |

## Traps ported and dropped

| Old rows at `e32ce33b1` | Became |
|---|---|
| `GuardShellCorpusTests.FileOperation_OnAnOffLimitsPath_…` (65 templates × lanes) | Ported, hook lanes only. The CLI lane goes to DYD-3321. `dydo whoami && cat {0}` goes to L6 (#155). |
| `GuardSecurityTests` #60 (four rows) | Covered by the operation table (`cat`, `tee`, `rm` on `.env.local`, `tee` on an ordinary file). |
| `GuardSecurityTests` #85, #86 | Ported (B74, B72). |
| `GuardSecurityTests` GS-01 (eight rows), `GuardShellCorpusTests` hidden-change assignment and `$CMD` rows | Ported (B73, B72), with the retro commands byte for byte. |
| `GuardSecurityTests` DYD-640 (69 rows) | 39 ported (16 refusal rows, 23 sink rows), one per code path: each fd form; each sink, `/dev/stdout` included; duplication and close; `$null` in PowerShell, quoted, and in bash; a word ended at `)`, at a backtick, at `}` in PowerShell but not bash; a continuation; a group; a substitution. The other rows repeat a path these rows' plants cover. |
| `GuardOffLimitsTests` pattern table (file tools) | Through the shell as B76. Its direct-tool rows stay with DYD-1734's kept `GuardHookPathTierTests`. |
| `GuardOffLimitsTests` whitelist heading aliases (`# Whitelist`, `## Exceptions`, `# Exceptions`) | Dropped. The spec names only `## Whitelist`, and the aliases are the off-limits file's parser, not the shell. |
| `GuardOffLimitsTests` protected readable and unwritable, by relative or absolute path | Ported through the shell (B69). `dydo.json` binds although the case's file lists it only in the whitelist. |
| DYD-1734's cuts: `mv`/`cp` away and out, and git commands that pass | Ported (B70, B78). |
| `GuardSecurityTests` case-arm rows, `Dyd641_*` | Not L5: L3 (bodies) and L4 (readings). |

## Plants

`/tmp/dyd3450/plants.py` (posted on DYD-3450) holds each plant's exact old and new text. It applied
each batch, ran `python3 DynaDocs.Tests/coverage/run_tests.py -- --filter
FullyQualifiedName~DynaDocs.Tests.Integration.GuardShell` under `/var/tmp/dydo-gate-lock.sh` and
`systemd-run … MemoryMax=8G MemorySwapMax=0`, restored the bytes and checked them. A batch holds
plants whose red rows are disjoint. An attribution script then checked two things: each plant has
at least one red row only it explains, and no red row is left unexplained. Each red row is a test
failure, not a build error. b05's first run failed to build: the `Mem-ConfigDir` plant left a null
dereference, CS8602. It ran again with the plant rewritten.

The table gives each plant's batch and a row only that plant turns red. `OL-`, `PR-` and `M-` drop
one operation kind from the off-limits, protected or host-memory check in
`GuardCommand.CheckBashFileOperation`.

| Plant | Batch | Red row it alone explains |
|---|---|---|
| OL-Read, OL-Write, OL-Delete, OL-Move, OL-Copy, OL-Perm | b01, b02, b03 | `cat`, `tee`, `rm`, `mv`, `cp` and `chmod` on `.env.local` |
| PR-Write, PR-Delete, PR-Move, PR-Copy, PR-Perm | b01, b02, b03 | `echo x > dydo/index.md`, `rm dydo/files-off-limits.md`, `mv dydo/index.md gone.md`, `cp dydo/index.md backup.md`, `chmod 777 dydo.json` |
| M-Write, M-Delete, M-Move, M-Copy, M-Perm | b02, b02, b03, b01, b01 | `tee -a .claude/agent-memory/…`, `ls; rm {X}/memories/note.md`, `mv <memory> notes.md`, `cp -t {X}/memories notes.md`, `chmod 600 {X}/…` |
| M-CopySource (a copy's source counts as written) | b03 | `cp ~/.claude/projects/p/memory/MEMORY.md notes.md` allowed |
| Detected (kind only, no command) | b04 | every `…NamingTheOperation` row |
| ShellC (no `-c` analysis), ShellC-Cluster (no `-xc`) | b04, b03 | `bash -c "tee config/secrets.json"`, `bash -xc "cat .env.local"` |
| Assign-None, Assign-GetContentOnly, Assign-Unspaced | b06, b04, b03 | `$p = Get-Content dydo/index.md; $p[0..5]`, `$p = gc notes.md`, `$p = Get-Content .env.local` |
| Uncertain (variable name extracts nothing) | b02, b11 | `$CMD notes.md`, `$(echo tee) notes.txt` |
| Sed-ShortInPlace, Sed-LongInPlace | b06, b11 | `sed -i … dydo/index.md`, `sed --in-place … docs/charter.md` |
| Awk, Redirect-Out, Redirect-In | b09, b05, b04 | `awk … .env.local`, `printf x 1> dydo/index.md`, `sort < .env.local` |
| Fd-640 (the DYD-640 bug: an fd-numbered redirect reads as no write) | b06 | `printf x 2> dydo/index.md` |
| Sink-None, Sink-FdDup, Sink-PsNull, Sink-NullAnyShell, Sink-QuotedNull | b07, b08, b09, b08, b10 | `echo $HOME 2>/dev/null`, `3>&1-`, PS `2>$null`, bash `2>$null` refused, PS `2>>'$null'` refused |
| Sink-BashBrace, Sink-NoBacktickEnd, Sink-DevNullOnly, Sink-NoDevNull, Continued | b04, b11, b08, b09, b11 | `2>/dev/null}` refused; ``x=`git status 2>/dev/null`suffix``; `2>/dev/tty`; `2>/dev/null`; `echo "$HOME" 2>\`+LF+`/dev/null` |
| CopyFlag, CopyDest-First | b11, b10 | `Copy-Item -Destination .claude/agent-memory/…`, `cp notes.md ~/.claude/projects/p/memory/…` |
| Chain-FirstOnly, Substitution | b07, b08 | `ls; rm dydo.json`, `echo $(cat .env.local)` |
| Table-Read, Table-Write, Table-Delete, Table-Perm, Table-CopyMove | b05, b06, b05, b05, b06 | `cat`, `tee`, `rm`, `chmod`, `cp` rows |
| Git-AsWrite | b04 | `git diff dydo/index.md` |
| Cd-NoSemicolon, Cd-NoQuoted, Cd-BashOnly, Cd-NoPushd, Cd-DydoToo | b01, b11, b02, b06, b03 | `cd src; ls`, `cd "my dir" && make`, `Set-Location src; Get-ChildItem`, `pushd src && make`, `cd src && dydo check` allowed |
| Dydo-NoPathCheck, Worker-NoShell | b07, b08 | `dydo index > dydo/index.md`; every worker deny row |
| Mem-UserSettings, Mem-ProjectSettings, Mem-LocalSettings | b01, b03, b04 | `tee {U}/…`, `tee {P}/…`, `tee {A}/…` |
| Mem-Codex, Mem-CodexDefault | b04, b08 | `tee {X}/memories/note.md`, `~/.codex/memories` with `CODEX_HOME` unset |
| Mem-ProjectSegment, Mem-HomeProfile, Mem-ConfigDir, Mem-RootAgentMemory, Mem-ProjectsMemory | b09, b06, b05, b07, b08 | `.claude/agent-memory/…`, `rm ~/.claude/projects/p/memory/…`, `tee {C}/projects/p/memory/…`, `tee {C}/agent-memory/…`, `echo x > ~/.claude/projects/my-proj/memory/…` |
| Mem-Tilde, Mem-Collapse | b07, b08 | `cp notes.md ~/.claude/projects/p/memory/…`; `~/.claude/projects/p/memory/../session.jsonl` allowed |
| OL-CaseSensitive, OL-NoRelativize, OL-NoWhitelist, OL-SystemWhitelistable | b10, b06, b05, b07 | `cat .ENV.LOCAL`, absolute `Commands/Foo.cs`, `tee config/vault/public/readme.md` allowed, `cat dydo/_system/types.json` |
| PR-Whitelisted, PR-NoRelativize | b06, b11 | `rm dydo.json`; `rm '<project>/dydo/index.md'` |
| Glob-Question, Glob-Star, Glob-OptionalPrefix | b04, b11, b08 | `cat fileAB.cs`, `cat Commands/Sub/Foo.cs`, `cat secrets.json` |
| Sink-NoStdout | b12 | `echo $HOME 1>/dev/stdout` |
| CopyDest-RobocopyLast, CopyFlag-NoEquals, CopyDest-NotAdded | b12, b12, b13 | `robocopy src .claude/agent-memory/r note.md` and `cp --target-directory=.claude/agent-memory/r notes.md`, each in both lanes |
| Glob-DoubleStarOneSegment, OL-NoFilenameFallback | b12 | `cat config/vault/nested/deep/keys.txt`; `cat config/.env.local`, and `cat src/../.env.local` too |
| Detected-AllWrite (every kind printed as Write, command kept) | b12 | every non-write `…NamingTheOperation` row, worker rows included |
| OL-NoPathLine (the shell off-limits refusal drops its Path line) | b12 | every operation-table row in both tools, and the worker rows |

Round 1 of the review (DYD-3504) found four gaps that these b12-b13 plants now close:
- the stdout sink alone;
- the `=` and robocopy copy destinations;
- a trailing `**` and the basename fallback;
- a Detected kind of any word.

Its should is closed too: off-limits rows now assert the Path line, planted by `OL-NoPathLine`.

Four plants survived a first batch. Each was resolved before this record:
- `Sed-LongInPlace` could not redden an off-limits row, since off-limits refuses a read as well, so
  a protected `sed --in-place` row was added.
- `Glob-Star` shared b05 with `Table-Read`, which drops `cat`. `CopyFlag` shared b10 with
  `CopyDest-First`, which cancels it.
- `Cd-NoQuoted` was planted wrong.

All four went red in b11. `Continued` is proved by the sink row through a continuation. The
continued write to `dydo/index.md` is refused as a bypass, its line break included, whatever the
continuation reading does.

## Hermeticity

The shared base controls every input the guard reads. It resolves the fixture root (`FixtureRoot`)
and swaps `HOME`, `CLAUDE_CONFIG_DIR` and `CODEX_HOME`; it clears `XDG_CONFIG_HOME`, `GH_REPO` and
every `GIT_*` (`HostIsolation`).

L5 adds two writes and one quoting rule:
- The project settings files, written inside the project.
- The user settings file, written by `WriteInScratch`. Before it writes, it checks the target is
  under the case's scratch folder, comparing in both the native separator and `/`.
- `BashWord` quotes a scratch path as one bash word. It escapes `'`, keeps a backslash off Windows
  and makes it `/` on Windows.

A scratch path is never a redirection target, since a redirection ends its target at a space. `~`
paths need no scratch file; the guard expands them.

No row starts a process, so `BASH_ENV`, proxies and `PATH` reach nothing. Every row is OS-neutral,
and none skips.

| Run | Environment | Result |
|---|---|---|
| Green, round 1 fix | runner default | 335 passed, 0 failed, 0 skipped, 21 s |
| Hostile, first candidate `209178c71` | test host `TMPDIR` = `/var/tmp/dyd3450-hostile/c/we"ird dir é back\slash 'q` (`.runsettings`) | 324 of 326 passed, 2 failed; the folder's listing is unchanged after the run. The round 1 fix adds rows only, with no new fixture |

The two hostile failures are a product bug, not a fixture's. Both are
`ShellWriteToEachHostMemoryFolder_IsRefused("tee {U}/MEMORY.md")`, in the top-level lane and the
worker lane. The guard normalizes `CLAUDE_CONFIG_DIR`'s backslash to `/` off Windows before it reads
the user settings, so it never finds them: filed as
[DYD-3476](https://linear.app/bodnar-balazs/issue/DYD-3476). Every other row, the other
`autoMemoryDirectory` sources included, holds under the hostile folder.

## Residuals and findings

- **DYD-2269 (Backlog, pre-existing).** Under PowerShell, an unquoted backslash path in a
  command's arguments reaches no tier. `Remove-Item dydo\index.md`, `Set-Content dydo\index.md x`,
  `Copy-Item notes.md dydo\index.md`, `Get-Content config\secrets.json` and
  `Set-Content .claude\agent-memory\r\MEMORY.md x` are all allowed. A quoted backslash path and a
  redirection are refused. The hook-level reproduction is on DYD-2269. By ruling G3 no row pins the
  pass-through; L5's rows use the quoted form.
- **DYD-3476 (filed, Backlog, should).** A `CLAUDE_CONFIG_DIR` holding a literal backslash off
  Windows loses its user `autoMemoryDirectory` (see Hermeticity).
- **Spec wording, a nit.** guard-system-paths.md shows one off-limits refusal, headed `BLOCKED: Path is
  off-limits to all agents.` The shell route prints `BLOCKED: Command references off-limits path.`,
  with the same Path and Pattern lines. B68 in the area record says the shell uses the first form.
  The rows assert the tier, path and pattern, not the heading. The cd-chain coaching likewise omits
  the spec's "or use absolute paths".

## Refusals met

The trusted dydo hook stopped three of the author's own commands for their form only:
- a Python program on stdin;
- an inline `python3 -c`;
- a run command holding `$PWD` and `$?`.

Each time the route the hook prescribed ran once and passed: a script file, then literal paths.
Nothing else was refused.

## Counts

| | Methods | Rows | Test duration | Wall |
|---|---|---|---|---|
| L5's share of the old area | `GuardOffLimitsTests` (4) and parts of `GuardShellCorpusTests` and `GuardSecurityTests` | about 300 across the CLI and hook lanes | | |
| New L5 | 21 | 335 (Linux; no skips) | 21 s | about 4 min under the gate lock, build included |

The red-check took 13 plant batches. They hold 86 distinct plants: 78 in b01-b11, where `CopyFlag`,
`Continued`, `Sed-LongInPlace`, `Uncertain`, `Glob-Star` and `Cd-NoQuoted` also ran again in b11,
and 8 in b12-b13. A green run came before each round of plants.

---
area: project
type: reference
---

# DYD-3486 - Guard-routes L1: which calls the PR-ready check counts

[DYD-3486](https://linear.app/bodnar-balazs/issue/DYD-3486) is leaf L1 of
[DYD-3320](https://linear.app/bodnar-balazs/issue/DYD-3320), behaviours R01-R09 of
[the area record](./dyd-1741-guard-routes-rebuild.md). It follows the method in
[the guard-hook rebuild](./dyd-1734-guard-hook-rebuild.md). Branch `dyd-3320-l1-pr-calls`, cut from
`dyd-3320-guard-routes` at `6e416394594960c2dee19dd40d2395bfcb69eafd`. This record is the author's;
it claims no independent review.

## The class

`DynaDocs.Tests/Integration/GuardRoutes/GuardPrCallCountTests.cs`: 10 methods, 174 rows. It derives
from `GuardHookCaseBase`, so every row gets `FixtureRoot`'s checked temp root, the scratch homes and
the cleared `GH_REPO` and `GIT_*` of `HostIsolation`.

**Fixture.** Each row builds its own checkout: `dydo init`, then `PushedRepository.Create` commits it
on `feature` and pushes it with `-u` to a bare `origin.git` inside the project. The origin URL is then
pointed at `https://github.com/Acme/LC.git`, so `-R acme/lc` names this checkout; the upstream ref
stays local and nothing fetches. An untracked `wip.txt` makes the tree not ready.

**Answer.** Each row is sent as a top-level call and again with an `agent_id` (the worker lane), each
twice. The expected answer is one of four, and each is asserted on its text:

| Answer | Every try | Text asserted |
|---|---|---|
| Counted | denied | `BLOCKED: This PR would not match the branch in your tree.` and `Checked: <project>` |
| Wrapped | denied | `which the PR check does not read.`, `run gh directly ...`, and not `unreadable shell syntax` |
| Unreadable | denied | `... through unreadable shell syntax, which the PR check does not read.` |
| NotCounted | no PR-ready text on any try; the retry is allowed | |

NotCounted allows a first-try warn: the review-block nudge warns a first `gh pr create` once, so
`gh pr create --help` is denied once and then passes. A PR-ready refusal is a hard block and would
deny the retry.

**Lanes.** Claude's Bash tool with `--host claude` (bash), Claude's PowerShell tool, an unmarked Bash
call (no host), a Codex shell call (`turn_id`) with `SHELL=/bin/bash` and with `SHELL=/usr/bin/pwsh`,
and a Codex argv array. `SHELL` is set only around that call and restored. The R02 table has a
Windows column: there Codex runs PowerShell whatever `SHELL` says, and an unmarked Bash call reads
both ways. Every other row has one answer on every platform.

**Expected values** come from the spec text, `guard-system-enforcement.md`, the PR-ready check.

## Rows

| R | Method (Job tag cites the spec) | Rows | What the rows hold |
|---|---|---|---|
| R01 | `OpeningCall_IsCountedByItsKind` | 17 | create, new, ready; `gh api` POST to pulls by `-X`, `--method=post`, implied by fields, by URL; both GraphQL mutations. NotCounted: PATCH of `pulls/12` and of `pulls`, view, list, `create-notes`, GET of pulls, POST to comments, a viewer query |
| R02 | `Line_IsReadAsItsShellReadsIt` | 20 | A bash-only call (`echo it\'s; gh pr ready 12`) and a PowerShell-only call (`echo "a\" ; gh pr ready 12 ; echo \""`) in every lane; `& C:\tools\gh.exe`; pwsh's quote family and bare CR (DYD-665) with bash twins; `$env:`, a leading `&` and a backtick continuation adding PowerShell's reading, and the twin without them |
| R02 | `ReadingThatLosesAHead_AddsNoCall` | 3 | `gh pr create`, backtick, `--head topic` (LF and CRLF) with a dirty main and a clean pushed `topic` worktree passes; with `topic` dirty it is refused |
| R03 | `Call_CountsAtCommandPosition` | 44 | `;`, `&&`, `\|\|`, `\|`, a line break, a group, a subshell, assignments, `if`/`while`/`!`; each of the 17 listed prefixes bare, and `env -u`, `nice -n`, `timeout -s KILL 60`, `sudo -u`, `xargs`; gh by path, case, `.exe`, quoted Windows path; `-R`/`--repo`/`--repo=` before `pr`. NotCounted: gh as an argument, `ghx`, `gh repo view && echo pr ready` |
| R04 | `QuotedCall_IsData_ButASubstitutionRuns` | 20 | Commit message, `grep` pattern, comment, quoted and unquoted heredoc bodies, single-quoted `$(...)` and backticks are data; `$(...)` and backticks bare, in double quotes and in an unquoted heredoc run. PowerShell: `"$(...)"` runs, `'$(...)'`, a backtick pair, a here-string, a `#` comment and a block comment are data; a call after a closed block comment counts |
| R05 | `WrappedCall_IsRefusedUnread` | 26 | Each wrapper the spec lists holding a call, `bash -c` of `pwsh -Command`, `-EncodedCommand`, `-ec` and `-enc` (an encoded `git status` too). NotCounted: `bash -c`, `pwsh -Command`, `eval`, `ssh`, `watch`, `env -S` with no PR call |
| R06 | `UnfinishedLine_IsRefusedOnlyWhenItMayHideACall` | 10 | An unpaired quote in a call; a failed `$(...)` with a call, `gh pr view`, `GH.EXE --version`, `pwsh -File`, `PowerShell.exe -File`. NotCounted: the failed `$(...)` alone, with `ghost`, an unpaired quote holding `gh` but no nested part, the DYD-515 arch idiom |
| R07 | `AliasOrProgram_IsNotFollowed` | 6 | An alias definition and use, a bare alias, scripts, `make`, `npm run`, a script given the call as an argument |
| R08 | `ArgvArray_IsReadByItsEnvelope` | 18 | Envelopes of bash, sh, `/bin/zsh`, pwsh and a Windows `powershell.exe` are their script (Counted, not Wrapped), in the envelope's dialect; bare gh; `cmd /c`, a nested `bash -c`, `pwsh -Command` with split words, `git commit -m` and `echo` with a call word are Wrapped (admiral ruling 2026-10-27); `grep` with `gh pr view` and a plain commit pass |
| R09 | `HelpRequest_IsNoPr` | 10 | `--help`/`-h` on create, new, ready, after an operand, after `-R`; as `--title`'s value, after `--`, or before a real call it counts |

## Traps ported and dropped

The trap pass read `GuardPrReadyTests.cs` at `1fed74fae` (803 lines). No other old file of the area
holds rows in L1's scope: `GuardMergeRouteTests` reads the same lines for merge routes (L5), and the
rest are L2-L6.

Ported, each as a boundary row with the bug's input. Only DYD-515 and DYD-665 are bugs; each is
named as `trap:` in its method's Job (R06, R02). The other items are spec coverage carried from
old rows, with no bug of their own.

- **DYD-515**: a line the reader cannot finish and with no gh word is no call (the arch idiom, the
  echo of `case`); one with the word is refused unread. R06.
- **DYD-665**: a bare CR ends a PowerShell line. R02, with its bash twin.
- **pwsh quote family**: `‘a'` closes in PowerShell, not in bash. R02.
- **The lost `--head`**: the backtick continuation read by bash as a substitution (LF and CRLF). R02.
- **Help before a real call** (`gh pr create --help; gh pr create ...`) and `--help` as a flag's
  value. R09.
- **Encoded commands**: `-EncodedCommand`, `-ec`, also through `bash -c`. R05.
- **`echo gh pr create`, `gh pr create-notes`, `gh pr view $n`**: mentions and near misses. R01, R03.
- **REST PATCH of draft**: not a call. R01, now also at the `pulls` endpoint itself, which the old row
  missed (P04 below).
- **Codex argv**: bare `gh`, `cmd`, `echo` and a nested `bash -c` in an envelope. R08.

Dropped from this leaf, by scope:

- Rows on which tree, branch or repository decides (the `Tree` enum's worktree cases, `-R other/x`,
  `GH_REPO`, `{owner}`/`{repo}`, hosts, PR URLs, `env -u GH_REPO`): L2, R10-R16.
- The warn-after-hard-block row (DYD-386): L2, R16.
- Body-file rows (DYD-639, DYD-736): L4.
- The `cli` lane (`dydo guard --command`) rows, including `FailsBothReadings`: DYD-3321. Their PR
  readings are carried here through the hook lanes.
- Rows outside git (`Tree.OutsideGit`): L2, R15.
- `["bash","-lc","git push --force origin main"]`: a dangerous-pattern refusal, not this check.
- `node -e` argv rows: the dangerous-pattern check refuses `node -e` before the PR-ready check runs,
  so such a row tests that check. R08 uses `git commit -m` for another program's call word instead.

## Plants

A driver kept out of the repo (`/tmp/l1-plants/driver.py`) applied each plant as one exact source
edit, ran the class through `DynaDocs.Tests/coverage/run_tests.py` under the 8G cap in this
session's agent slice, read the failures, and restored the bytes, checking them. A plant counts only
if each method it names fails on an assertion; a build error or an exception is no red. All 96 plants
turned red, every red an assertion (`Counted/Wrapped/Unreadable expected`, `Assert.All` on
NotCounted rows). The first pass left two green: P04, a gap the row `gh api --method PATCH
repos/acme/lc/pulls` now closes, and P20, a build error (IDE0060) that the replanted edit fixes.

| Plant | Edit (file) | Red in |
|---|---|---|
| P01-P03 | drop `new`, `ready`, `create` from the PR verbs (`PrCallScanner`) | R01 |
| P04 | a non-GET method counts | R01 |
| P05 | fields imply GET | R01 |
| P06, P07 | drop one GraphQL mutation | R01 |
| P08 | any GraphQL query counts | R01 |
| P09 | the pulls endpoint unanchored | R01 |
| P10 | a URL endpoint is no pulls endpoint | R01 |
| P11 | PowerShell read as bash | R02, R04 |
| P12 | bash always also read as PowerShell | R02 |
| P13 | PowerShell syntax never adds a reading | R02 |
| P14-P16 | drop `$env:`, a leading `&`, the backtick from the PowerShell-syntax test | R02 |
| P17, P18 | Codex ignores a pwsh `SHELL`; Codex always reads PowerShell (`GuardCommand.ModeSet`) | R02 |
| P19 | a reading that lost a `--head` keeps its headless call | R02 head |
| P20 | runner options take no value (`CommandPosition`) | R03 |
| P21 | `timeout` takes no duration | R03 |
| P22-P24 | drop `!`, `then`, `do` from the keywords | R03 |
| P25 | assignments not skipped | R03 |
| P26-P28 | the program name keeps its case, its path, its `.exe` | R03 |
| P29 | gh flags before `pr` not skipped | R03 |
| P30-P33 | `\|`, `;`, `&`, a line break no separator (`ShellReader`) | R03 |
| P34 x17 | each prefix, `env` to `wsl`, not skipped | R03 |
| P35 | substitutions not read | R04 |
| P36 | quoted words read as lines | R04, R07 |
| P37-P39 | a bash comment, a PowerShell comment, a PowerShell block comment read as code | R04 |
| P40 | a quoted heredoc expands | R04 |
| P41 | heredoc bodies read as commands | R04 |
| P42 | a PowerShell backtick pair is a substitution | R04 |
| P43 | bash `$(` in double quotes not read | R04 |
| P44 | a wrapped call checked as a direct one (`GuardCommand.PrReady`) | R05, R08 |
| P45, P46 | a wrapper's string never, or always, holds a call | R05 |
| P47 | an encoded command passes | R05 |
| P48 | `cmd /k` no wrapper | R05 |
| P49, P50 | `pwsh`, `powershell` no wrapper | R05 |
| P51 x7 | `cmd`, `eval`, `env -S`, `iex`, `Invoke-Expression`, `ssh`, `watch` no wrapper | R05 |
| P52 x5 | `bash`, `sh`, `zsh`, `dash`, `ksh -c` no wrapper | R05 |
| P53 | a partial call read as finished | R06 |
| P54 | no nested part needed | R06 |
| P55-P57 | the hider word only `gh`; inside words; case-sensitive | R06 |
| P58 | an unfinished line never hides a call | R06 |
| P59 | no envelope | R08 |
| P60 | a pwsh envelope read as bash | R08 |
| P61 | another program's words are data | R08 |
| P62 | the array read as its joined line | R08 |
| P63 | help is no flag | R09 |
| P64 | `--` does not end flags | R09 |
| P65 | help anywhere in the call's words | R09 |
| P66 | help anywhere in the line | R09 |
| P67 | the worker lane skips the check (`GuardCommand`) | every method |
| P68 | the top-level lane skips the check | every method |
| P69 | pwsh's quote family is bash's | R02 |
| P70 | a bare CR does not end a pwsh line | R02 |

**Code paths.** P67 and P68 plant each lane, and every row runs in both. The shells: bash (P11-P16,
P30-P43), PowerShell (P11, P38, P39, P42, P69, P70), Codex's `SHELL` (P17, P18), the argv path
(P44, P59-P62). The Windows paths (Codex on Windows, the unmarked Bash call's two readings) have
rows in the R02 Windows column but no plant: the ticket rules out Windows plants.

## Gaps

- **G-L1-1 Unknown reading off Windows.** The guard reads a line both ways only on Windows (an
  unmarked Bash call); on Linux every hook lane names its shell. The bash-with-PowerShell-syntax path
  (P12, P13) runs the same two-reading code there.
- **G-L1-2 R07 has no direct plant.** "Not followed" is an absence. P36, which reads another
  program's quoted words as a line, turns its argument row red; no plausible edit follows an alias.
- **Shared bases.** No change needed to `GuardHookCaseBase`, `PushedRepository` or `ci.yml`. L7 adds
  `GuardPrCallCountTests` to `GUARD_CLASSES`.
- **G6.** This leaf does not use `PushedProjectTemplates`. It allocates under `Path.GetTempPath()`,
  not `FixtureRoot`, so it is below the DYD-1781 bar. Here a row, its own checkout included, takes about 0.2 s.

## Hermeticity

The base controls every input on the DYD-1734 checklist. One hostile run: `GH_REPO=hostile/elsewhere`
and `SHELL=/usr/bin/pwsh` for the runner, 174 passed. The runner sets its own `SHELL`; the Codex
rows set theirs per call.

## Counts and times

174 rows in 10 methods, all green, 34-36 s for the class in the isolated runner, about 50 s with its
build. 96 plants, all red, about 80 minutes in all.

## Refusals

The hook refused three commands. Two were form-only (`cd` chained with a read) and named the route
taken: a separate `cd` and literal paths. One was substantive: `python3 -c` to base64-encode a test
value, refused as inline interpreter execution. It was not retried; the row reuses the encoded
`git status` the old test file carried.

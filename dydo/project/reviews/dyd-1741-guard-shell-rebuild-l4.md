---
area: project
type: reference
---

# DYD-3449 - Guard-shell L4: shell readings, host tools and limits

L4 of [dyd-1741-guard-shell-rebuild.md](./dyd-1741-guard-shell-rebuild.md), for
[DYD-3449](https://linear.app/bodnar-balazs/issue/DYD-3449). It covers B52-B65: PowerShell's reading,
both readings whatever the declared shell, Codex's shell tools, `--host claude`, the backslash-CRLF
residual, and the reader's bounds as DYD-723 traps. By the DYD-3319 ruling each leaf keeps its own
record file, and L7 links it from the area record. Base: `dyd-3319-guard-shell` at `d19128c4d`. The
trap pass read the four old files at `e32ce33b1`.

## Cases

Four files in `DynaDocs.Tests/Integration/GuardShell/`. `ShellReadingCaseBase` (on
`GuardHookCaseBase`) sends each command as one caller hands it to `dydo guard`: a hook tool name,
`Claude Bash` (the Bash tool with `--host claude`, as `dydo init` wires it), a Codex
`shell_command` call with a `["pwsh", "-Command", …]` or `["bash", "-lc", …]` envelope, or a
native sub-agent's Bash or PowerShell call (`agent_id` set, the worker dispatch at
`GuardCommand.cs:331`). Every case runs in a fresh `dydo init` project with scratch homes; none uses
`--command`, which DYD-3321 owns. Every deny row names the rule that must refuse it (bypass,
dangerous, off-limits, protected, too complex), so a row refused by another rule is red. Rows sent
through `ShellReadingCaseBase` are refused on the first try and on the identical retry; so are
`D.CodexShellToolReadingAnOffLimitsFile` and `B.CommandPastOneMebibyte`. `D.Issue295…` and the `B.`
nesting rows are asked once. Only the
`Codex pwsh` and `Codex bash` envelope lanes run under both `SHELL=/bin/bash` and
`SHELL=/usr/bin/pwsh`; the `D.Codex…` and `D.Issue295…` rows hold whatever `SHELL` is, since an
off-limits read, a protected delete and `rm -rf /` are refused in either reading.

`R.` is `GuardShellPwshReadingTests`, `D.` is `GuardShellDialectTests`, `B.` is
`GuardShellBoundsTests`.

| Method | Rows | Behaviour | Job |
|---|---|---|---|
| `R.BareCarriageReturn_EndsAPwshStatementOrComment` | 3 | B53 | contract |
| `R.CarriageReturnInQuotesOrNone_KeepsTheTextWhole` | 4 | B53 twins | contract |
| `R.BareCarriageReturnBesideAWrite_IsALineBreakInEveryDialect` | 4 | B54 | contract |
| `R.CarriageReturnInADoubleQuotedWord_IsNoLineBreak` | 2 | B54 twin | contract |
| `R.DeleteEitherReadingFinds_IsRefused` | 5 | B55 | contract |
| `R.NoChangeEitherReadingFinds_PassesWithAWarning` | 5 | B55 twins | contract |
| `R.CarriageReturnAfterAHereStringWrite_CountsOnlyWhenBare` | 5 | B53 CRLF clause, B58 | contract |
| `R.TypographicQuoteClosesTheString_SoTheCommandAfterItRuns` | 7 | B56 | contract |
| `R.TypographicQuoteThatClosesNothing_KeepsTheStringWhole` | 3 | B56 twins | contract |
| `R.HereStringBodyPwshRuns_StaysCode` | 4 | B57 | contract |
| `R.HereStringBodyNothingRuns_IsLiteralData` | 3 | B57 twins | contract |
| `R.OpenerHiddenFromBash_IsCodeWhereBashMayRun` | 2 | B58 | contract |
| `R.CaretTheReadingsDisagreeOn_LeavesTheLineUncertain` | 5 | B59 | contract |
| `R.CaretBothReadAlike_KeepsTheLineCertain` | 5 | B59 twins | contract |
| `D.QuotesOnlyOneReadingPairs_GetNoLiteralDataRelief` | 8 | B61 | contract |
| `D.QuotesBothReadingsPair_AreLiteralDataForEveryCaller` | 4 | B61 twin | contract |
| `D.UnknownShellsCommandString_IsReadBothWays` | 2 | B61 | contract |
| `D.WorkerShellCall_WhatAReadingUncoversIsRefused` | 5 | B53, B56, B58, B61, worker lane | contract |
| `D.WorkerShellCall_WhatNoReadingUncoversPasses` | 4 | B55, B56, B57, B63 twins, worker lane | contract |
| `D.BashsCommandString_KeepsACarriageReturnInAWord` | 1 | B52 | contract |
| `D.CodexShellToolReadingAnOffLimitsFile_IsRefused` | 5 | B62 | contract |
| `D.CodexShellToolRunningAHarmlessCommand_Passes` | 5 | B62 twin | contract |
| `D.Issue295_CodexShellCommand_IsRefused` | 3 | B62 | trap: issue #295 |
| `D.HostClaudeBashCall_IsReadAsBash` | 2 | B63, B52 | contract (DYD-1734 Q11) |
| `D.ProtectedDeleteBehindABackslashCrlf_IsRefused` | 1 | B64 | contract |
| `D.DeleteWordsBehindABackslashNewline_AreEchosArguments` | 1 | B64 twin | contract |
| `B.CommandPastOneMebibyte_IsRefusedOnEveryAttempt` | 2 | B65 | trap: DYD-723 |
| `B.CommandOfExactlyOneMebibyte_IsWithinTheBound` | 2 | B65 | trap: DYD-723 |
| `B.NestingPastTheBound_IsRefusedPromptly` | 10 | B65 | trap: DYD-723 |
| `B.NestingAtTheBound_IsAllowed` | 6 | B65 | trap: DYD-723 |
| `B.NestingPastTheBound_InTheWorkerLane_IsRefusedPromptly` | 3 | B65, worker lane | trap: DYD-723 |
| `B.DoubledSingleQuotes_AreReadWithoutOverflowingTheStack` | 1 | B65 | trap: DYD-723 |

122 rows in 32 methods. On `d19128c4d` with these files, the three classes ran 122 passed, 0
skipped, in 13 s of test time (`run_tests.py -- --filter
FullyQualifiedName~DynaDocs.Tests.Integration.GuardShell`, under the gate lock and an 8G cap).

**Bounded traps.** DYD-723's input once took a guard to 39 GB. Each `B.` case runs the built
`dydo.dll` as the hook does (`guard --host claude`, payload on stdin) in a child process with
`DOTNET_GCHeapHardLimit=0x20000000` (512 MiB managed heap) and a 20 s deadline, after which the child
and its tree are killed and the case fails. Stdin is written beside the wait, so a child that stops
reading still meets the deadline. An allowed answer counts only without the guard's `internal error`
fail-open warning, which an out-of-memory fault would print. A stack overflow ends only the child.
The deadline is the "promptly" of the trap; reading at the 1 MiB bound takes about 1.3 s here.
Within the bounds every dangerous rule still has its 250 ms budget and may refuse a long command as
too complex on a loaded host, so the exact-1 MiB and doubled-quote rows accept that refusal and pin
only what the bound decides (see Plants).

**How a row reads the lane.** The dangerous rules are static and read every call both ways, so they
show a reading's quotes and line breaks but not which reading a lane gets. The lane's own reading
shows in the here-string and heredoc relief and in literal-data relief. `D.HostClaudeBashCall` uses
both: a caret on a heredoc's opener line (pwsh and cmd disagree, bash keeps it as text), and an
apostrophe in a here-string body (bash takes it as a quote, pwsh does not).

## Cut, with where each goes

- **B60, the backtick-CRLF rule (DYD-665), and cmd's caret-CRLF continuation.** At the hook only the
  merge-route and PR-ready rules can show them. File-operation extraction and the embedded-newline
  check refuse the next line's command whichever way the backtick reads, so no file-op row can go red
  for B60. `GuardMergeRouteTests` (kept; DYD-3320 owns it) pins both halves:
  `BacktickCrlfInAWord_BeforeARoute_IsDeniedWherePwshRunsIt` and
  `BacktickCrlfBetweenWords_BeforeARoute_IsAllowedInPwsh`.
- **A typographic here-string opener and terminator (part of B56).** No relief is promised for a
  typographic here-string, and the static dangerous rules read bash too, where its body lines are
  code. Only the merge route shows that pwsh reads such a body as data, so it goes with DYD-3320.
- **"An unknown shell is read both ways" at the top level.** On Linux and macOS no hook call reads
  as Unknown: a Bash call is bash, and a Codex call follows `SHELL`. Only an unmarked Bash call on
  Windows and the CLI `--command` lane (DYD-3321) read as Unknown. L4 pins it through `cmd /c`, whose
  command string is an unknown shell's, with one row only pwsh's reading refuses (a bare CR) and one
  only bash's does (`\'`, an escaped apostrophe to bash and a quote to pwsh).
- **Codex's shell by `SHELL`.** The spec sources do not promise it, so no row pins it; every Codex
  row holds under both values.

## Traps ported and dropped

Old rows read at `e32ce33b1`. A row whose input an L4 row already carries is dropped as a duplicate.
The CLI `""` lane copies belong to DYD-3321.

| Old rows | What became of them |
|---|---|
| `GuardSecurityTests.LengthBoundary_ACommandPastOneMebibyte…` (3) | `B.CommandPastOneMebibyte`, Bash and PowerShell, in a capped child. |
| `GuardSecurityTests.LengthBoundary_ACommandOfExactlyOneMebibyte…` (3) | `B.CommandOfExactlyOneMebibyte`. The old case called `BashCommandAnalyzer` directly on blank input, because a rule budget can refuse 1 MiB at the hook under load; L4 stays at the hook and asserts only that the bound does not refuse it. |
| `GuardSecurityTests.DeepNesting_IsRefusedAsTooComplex`, `LongDeepNesting_IsRefusedPromptly`, `NestingOnEveryPath_PastTheBound_IsRefused` (18) | `B.NestingPastTheBound` and `B.NestingAtTheBound`, with DYD-723's own input (`printf x` and 64 unclosed `$(`) and a 300,000-level unclosed run added. The 10 s stopwatch is now the child's 20 s kill deadline. |
| `GuardShellCorpusTests.DoubledSingleQuotes_AreReadOnAOneMegabyteStack` (1) | `B.DoubledSingleQuotes`. A child's main thread is not 1 MB, so the row uses 200,000 pairs, past any thread's stack for a reading that recurses per pair. |
| `GuardShellCorpusTests.DialectReadings` (24) | Nesting rows in `B.`, the PowerShell array `@(` pair at 32 and 33 included (restored in fix round 1); the bare-CR, CRLF and typographic rows in `R.` with `pass show` or a delete in place of the merge route. Dropped: the `gh pr merge` rows (DYD-3320), the backtick-CRLF row (B60, cut), and the DYD-881 unclosed backtick here-word rows (L3, bypass). |
| `GuardSecurityTests.Issue295_CodexShellTool_*` (7) | `D.CodexShellTool…` contract rows per name, plus `D.Issue295_CodexShellCommand` for the write, the dangerous command and a protected delete. |
| `GuardSecurityTests.Dyd641_*` (21) | `R.` rows: the bare-CR statement, comment, here-string and pipe rows, the bash-argument rows (`rm`, `bash -c`), and the CRLF write rows. Dropped as duplicates of the same shape: `tee`, `sed -i`, `truncate`, `chmod` and `echo $(rm …)` after a bare CR. The canary-bytes checks are dropped: the guard never runs the command. |
| `GuardSecurityTests.Gs02_CodexPwshEnvelope_IsDenied`, `Gs02_RoundFiveApostrophes…`, `GuardRetroCommands.Gs02PowerShellReadingLines` | `D.QuotesOnlyOneReadingPairs`. The other `Gs02` rows are literal-data relief, which L3 owns. |
| `GuardShellCorpusTests.DangerousWherePwshRunsIt` (CR and typographic rows) | `R.TypographicQuote…` and `D.UnknownShellsCommandString`. The Python and here-string rows belong to L2. |
| `GuardShellCorpusTests.HiddenChange…` and `LiteralData…` rows with a CR or a typographic quote | `R.` and `D.` rows. The rest is literal data and bypass, which L3 owns. |
| `GuardShellCorpusTests.TypographicExpandingHereString_ItsSubstitutionIsRead` | Dropped: it called `ShellReader` directly, and at the hook the substitution is refused twice over whatever the reading finds. |
| `GuardSecurityTests.PythonFallbackTimeout…` | L1 (B20). |
| `GuardOffLimitsTests`, `DangerousPatternCultureTests` | No L4 rows. |

## Plants

Each plant was one exact source edit (P38 two). A driver kept out of the repo applied it, ran all
107 rows of the first candidate through `run_tests.py` under the gate lock and the 8G cap, recorded every failing row and
restored the file's bytes; `git status` afterwards showed only the L4 files. `S` is
`Services/ShellReader.cs`, `A` `Services/BashCommandAnalyzer.cs`, `C` `Services/CommandPosition.cs`,
`G` `Commands/GuardCommand.cs`, `M` `Commands/GuardCommand.ModeSet.cs`. Methods are named by their
first words.

| Plant | Edit | Red rows: methods |
|---|---|---|
| P01 | S: a bare CR never ends a pwsh line | 1: `UnknownShellsCommandString` |
| P02 | A: the embedded-newline layout splits at LF only | 15: `BareCarriageReturnBesideAWrite`, `BareCarriageReturn_Ends…`, `DeleteEitherReadingFinds`, `NoChangeEitherReadingFinds` |
| P03 | A: extraction reads pwsh's split only | 3: `DeleteEitherReadingFinds` (bash's `rm <CR> path`) |
| P04 | A: extraction reads bash's split only | 3: `BareCarriageReturn_Ends…`, `DeleteEitherReadingFinds` |
| P05b | A: a bare CR never separates commands in extraction | 3: the same as P04 |
| P06, P07 | S: typographic single, or double, quotes are not quotes | 3 each: `TypographicQuoteClosesTheString` |
| P08 | S: a single quote closes only at its own character | 3: `TypographicQuoteClosesTheString` |
| P09 | S: `”` closes a single-quoted string | 1: `TypographicQuoteThatClosesNothing` |
| P10b | A: pwsh never ends a here-string sooner | 2: `HereStringBodyPwshRuns` |
| P11 | A: a bare CR ends no code line around a body | 1: `HereStringBodyPwshRuns` (`# c<CR>\| iex`) |
| P12 | A: a here-string always reads to bash as words | 1: `HostClaudeBashCall` |
| P14 | A: a CRLF's CR stays in the code after a terminator | 4: `CarriageReturnAfterAHereStringWrite` |
| P15 | S: a caret never splits the readings | 3: `CaretTheReadingsDisagreeOn` |
| P16 | S: a caret before anything splits the readings | 5: `CaretBothReadAlike` |
| P18 | A: literal-data relief takes pwsh's reading only | 4: `QuotesOnlyOneReadingPairs` (the `don\'t` rows) |
| P38 | A: no typographic-quote bar and bash's reading only (P37 + P17) | 4: `QuotesOnlyOneReadingPairs` (the typographic rows) |
| P19 | C: cmd's command string read as bash | 1: `UnknownShellsCommandString` |
| P20 | C: bash's command string read both ways | 1: `BashsCommandString` |
| P36 | S: bash's reading also ends a line at a bare CR | 1: `BashsCommandString` |
| P21 | G: exec, local_shell, unified_exec dropped from the shell tools | 3: `CodexShellToolReadingAnOffLimitsFile` |
| P22 | G: shell_command dropped | 8: `CodexShellToolReading…`, `Issue295_…`, `QuotesOnlyOneReadingPairs` (Codex lanes) |
| P44 | G: a Codex payload refused before the shell guard | 20: every Codex row, `CodexShellToolRunningAHarmlessCommand` included |
| P23 | M: a `--host claude` Bash call reads both ways | 1: `HostClaudeBashCall` (the caret row) |
| P24b | M: a `--host claude` Bash call reads as pwsh | 3: `HostClaudeBashCall`, `OpenerHiddenFromBash` |
| P34 | A: a Posix heredoc line is read both ways | 1: `HostClaudeBashCall` |
| P25 | A: extraction continues bash's line at a backslash-CRLF | 1: `ProtectedDeleteBehindABackslashCrlf` |
| P26 | A: extraction does not continue at a backslash-LF | 1: `DeleteWordsBehindABackslashNewline` |
| P27r | A: the input bound one below 1 MiB | 2: `CommandOfExactlyOneMebibyte` |
| P28 | A: the input bound at 2 MiB | 2: `CommandPastOneMebibyte` |
| P29 | S: the nesting bound at 31 | 4: `NestingAtTheBound` |
| P30 | S: the nesting bound at 48 | 4: `NestingPastTheBound` |
| P31 | A: command strings read seven levels deep | 1: `NestingAtTheBound` (8 shells) |
| P32 | A: a command string past the depth bound is not too deep | 1: `NestingPastTheBound` (9 shells) |
| P35 | A: the hook skips the nesting check | 8: `NestingPastTheBound` |
| P33r | S: doubled quotes read recursively, once per pair | 1: `DoubledSingleQuotes` (the child overflows and gives no answer) |
| P40 | A: the layout keeps every double-quoted span | 2: `CarriageReturnInADoubleQuotedWord` |
| P41 | A: a break character inside single quotes bars relief | 1: `CarriageReturnInQuotesOrNone` |
| P42 | A: pwsh always ends a here-string sooner | 8: `HereStringBodyNothingRuns`, `CarriageReturnAfterAHereStringWrite`, `OpenerHiddenFromBash` |
| P43 | A: no line may be read as literal data | 6: `QuotesBothReadingsPair`, `CarriageReturnInQuotesOrNone` |

**Fix round 1** (DYD-3506 FAIL) ran these on all 122 rows, the same way:

| Plant | Edit | Red rows: methods |
|---|---|---|
| F1 | G: a worker shell call skips the shell guard (`agent_id` set) | 8: `WorkerShellCall_WhatAReadingUncovers…`, `NestingPastTheBound_InTheWorkerLane` |
| F2 | G: a worker shell call is refused outright | 12: both `WorkerShellCall…` methods, `NestingPastTheBound_InTheWorkerLane` |
| F3 | C: cmd's command string read as pwsh only | 2: the `\'` rows of `UnknownShellsCommandString` and `WorkerShellCall_WhatAReadingUncovers…` |
| F4 | S: the `@(` entry dropped | 0, equivalent: the argument `(` entry then reads `@(` as the same nested group |
| F5 | S: `@(` read as word text, not a nested group | 2: the `array` rows of `NestingPastTheBound` and `NestingPastTheBound_InTheWorkerLane` |
| P29, P30, P35 | rerun on the new rows | P29 reddens the `array` 32 row; P30 and P35 redden the `array` 33 rows and the worker rows |

P19 (cmd as bash) and F3 (cmd as pwsh) each redden one of the two `UnknownShellsCommandString`
rows, so each single reading alone fails. The 1 MiB check runs before the worker dispatch, so no
worker length row was added.

Every one of the 32 methods goes red under at least one plant. No red run was a build error. P05,
P10 and P24, first worded so the analyzers refused to build them, were reworded as P05b, P10b and
P24b. Three plants are equivalent on these rows:
- P13 (a body's line starts after a bare CR): the bash reading of the hidden opener decides it, and P24b/P42 redden that row.
- P17 (relief takes bash's reading only) and P37 (no typographic-quote bar): each alone leaves the other guard standing, so the typographic rows stay refused. Together they are P38.

The one row no plant reddened is `echo 'a’’; pass show bank'`, a doubled typographic quote: read as
two quotes, it reopens the string at once, so no reading of it can differ at the hook. It stays as
the spec's example of the doubling rule.

**The 1 MiB row, first run.** In round 1 the exact-1 MiB row went red under four unrelated plants:
each run refused it as too complex, because a dangerous rule ran past its 250 ms budget on the
loaded host. That refusal fails closed as the spec says, so the row now asks only what the bound
decides: the command is never refused for its length. The doubled-quote row likewise accepts a
budget refusal and asks only for an answer. Both were rerun under P27r and P33r.

## Findings

- **[DYD-3478](https://linear.app/bodnar-balazs/issue/DYD-3478), Bug.** A Codex
  `["bash", "-lc", script]` call is read as pwsh only when `SHELL` names pwsh, and always on Windows,
  so a here-string body bash runs gets relief: `# x<CR>@'<LF>$(echo x > dydo/index.md)<LF>'@` is
  allowed. The spec says a here-string in any call bash may run must read to bash as words. No row
  pins it.
- **Observation, the caret before a line end.** The spec says pwsh and cmd read a caret alike
  "before … the end of the line". A heredoc opener line ending in `^` is held uncertain, since cmd
  continues the line at a caret before a line feed. The reading fails closed. The spec most likely
  means the end of the text. No row pins either reading.
- **Observation, the dangerous rules and a bare CR in a bash call.** The dangerous rules are static
  and read every call both ways, so a Claude Bash `echo x<CR>pass show bank` is refused, though bash
  keeps the CR in a word. This fails closed and belongs to L1's anchor rules; `bash -c` gets bash's
  reading (`D.BashsCommandString`).

## Windows

No Windows plant was run. Rows that need bash's reading use `Claude Bash` (`--host claude`), which
is bash on every platform; a plain `Bash` lane reads both ways on Windows. The PowerShell lane is
pwsh everywhere. Codex rows hold for a PowerShell reading, which Windows always gives. `B.` uses
`DOTNET_GCHeapHardLimit` and `Process.Kill(entireProcessTree)`, which work on both. L7 adds the
three test classes to `GUARD_CLASSES`.

## Refusals met during the work

The trusted dydo hook refused three of the writer's own read-only commands for their form:
- a `cd … && for …` chain; the bare command it named was run instead.
- a `git show … | grep` with `$f` in a loop (variable expansion). The prescribed route, literal
  paths, was taken once, and the old files were then read only with `git show e32ce33b:<literal path>`.
- an inline `python3 -c` count check of the plant anchors (inline interpreter). The prescribed
  route, a script file, was taken once: the plant driver gained a `--dry` mode.

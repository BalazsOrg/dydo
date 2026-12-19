---
area: project
type: reference
---

# DYD-3451 - Guard-shell L6: nudges through the shell, and the refusal order

L6 of [dyd-1741-guard-shell-rebuild.md](./dyd-1741-guard-shell-rebuild.md), for
[DYD-3451](https://linear.app/bodnar-balazs/issue/DYD-3451). It covers B79-B89: where command
nudges sit among the shell checks, which launch words a nudge sees, the indirect-dydo nudges as a
command line meets them, and the DYD-386 order for the further hard-block kinds. By the DYD-3319
ruling it is its own file, and L7 links it from the area record. Base: `dyd-3319-guard-shell` at
`d19128c4d`. The trap pass read the old tests at `e32ce33b1`, with `git show` only.

## Cases

Three classes in `DynaDocs.Tests/Integration/GuardShell/`, on a small shared base,
`ShellNudgeCaseBase`, which extends `GuardHookCaseBase`. So every case runs in a fresh `dydo init`
project with scratch homes. Every case sends a `Bash` or `PowerShell` hook payload, or a `Write`
for one ported trap row, to `dydo guard`. None uses `--command` (DYD-3321) or a Codex shell tool,
whose dialect follows the runner's `SHELL` (L4).

The nudges are the case's own, with test-owned patterns and messages (`zap-it`, `risky-alpha`,
`tail -f` with "Follow loop needs a look."). An expected refusal therefore names text no production
file holds. The shipped nudges stay in force beside them. Only the indirect-dydo rows meet a shipped
nudge, and they assert the decision on both tries, never its wording.

`Meet` sends a call twice and names the outcome. **warned**: the first try is refused naming the
case's message, and the identical retry passes. **passed**: both pass without it. **refused**: both
are refused without it. Anything else fails the row and prints both answers.

`O.` is `GuardShellNudgeOrderTests`, `R.` is `GuardShellNudgeReadingTests` and `B.` is
`GuardShellNudgeBodyTests`.

| Method | Rows | Behaviour | Job |
|---|---|---|---|
| `O.BlockNudge_RefusesBeforeTheLaterStage` | 5 | B79 | contract |
| `O.HardBlock_NeitherArmsNorSpendsTheWarn` | 16 | B89 | trap: DYD-386 |
| `O.WarnAlone_LeavesItsMarkerUntilTheRetry` | 1 | B89's observable | contract |
| `O.WorkerCall_MeetsTheNudges` | 5 | B79 (worker lane) | contract |
| `O.DydoCommandLine_MeetsTheNudges` | 3 | B80 | contract |
| `O.DydoChain_KeepsTheShellChecks` | 6 | B80 | trap: issue #155 |
| `O.CdChain_IsSkippedForDydoCommandsOnly` | 5 | B80 | contract |
| `R.MatchThatCounts_Warns` | 8 | B81 | contract |
| `R.RecordedDataOperand_Passes` | 7 | B82 | contract |
| `R.UnrecordedOperand_Warns` | 7 | B82 twins | contract |
| `R.CommentBodyOrInnerDataOperand_Passes` | 7 | B83 | contract |
| `R.CodeTheShellRuns_Warns` | 10 | B83 | contract |
| `R.CommandStringBuiltFromPieces_Warns` | 2 | B83, B84 | contract |
| `R.Capture_BelongsToTheRealLaunch` | 1 | B83 | contract |
| `R.IndirectDydo_IsRefusedOnEveryTry` | 18 | B86 | contract |
| `R.WrapperRunningSomethingElse_Passes` | 7 | B86 twins | contract |
| `R.NudgeMatchTimeout_IsRefusedOnEveryTry` | 4 | B87 | trap: DYD-610 |
| `B.RunnerOrRemoteLaunch_Warns` | 11 | B85 | trap: DYD-406 GS-03 |
| `B.UninventoriedArgument_Warns` | 6 | B81, B85 | trap: DYD-406 GS-03 |
| `B.BodyACodeConsumerReceives_Warns` | 8 | B83, B84 | trap: DYD-406 GS-03 |
| `B.LaunchOutsideTheHereStringBody_Warns` | 2 | B84 | trap: DYD-406 GS-02 |
| `B.SequenceEndingAnInnerPipeline_KeepsTheEnclosingConsumer` | 6 | B84 | contract |
| `B.BodyOnlyPrinted_Passes` | 5 | B83, B84 | trap: DYD-406 GS-03 |
| `B.NestedCapture_WarnsOnlyWhereItsChainRunsIt` | 37 | B84 | trap: DYD-406 GS-03 |
| `B.CommentInANestedGroup_MeetsNoNudge` | 3 | B88 | trap: DYD-723 |
| `B.DataInANestedGroup_KeepsTheOrderAndTheRetry` | 4 | B88 | trap: DYD-723 |
| `B.CaseArmInAnExpandingBody_IsRefusedBeforeTheWarn` | 1 | B89 | trap: DYD-406 case arms |

195 rows in 27 methods. After the round-1 fixes (review DYD-3503) the three classes ran 195
passed, 0 skipped, in 20 s of test time (`run_tests.py -- --filter
FullyQualifiedName~DynaDocs.Tests.Integration.GuardShell.GuardShellNudge`, under
`/var/tmp/dydo-gate-lock.sh` and the 8G cap).

Notes on the rows:
- **B79 checks each later stage alone first.** Each row runs its command before the block nudge
  exists and asserts that the later stage refuses it. Then the nudge's own message must lead the
  refusal. The dangerous rule before the nudges is L1's row
  (`DangerousRule_RunsBeforeNudgesAndPathAnalysis`) and is not repeated.
- **B89 watches the marker folder.** The spec puts the warn's pass-through marker in
  `dydo/_system/.local/`. A warm-up call runs first, so the daily-validation stamp is already
  there. Every hard-blocked try must leave the folder unchanged, and must not name the warn.
  `WarnAlone_LeavesItsMarkerUntilTheRetry` proves the folder is the right one to watch: a warn met
  alone adds one entry, and its passing retry removes it.
- **Three kinds can be switched off without changing the command**, which the warn's pass is
  keyed by. The worker refusal goes by dropping `agent_id`. The protected op goes by the protected
  list in `files-off-limits.md`. The host-memory op goes by the project's `autoMemoryDirectory`.
  For those three, the rows also show the warn's state after the block: an armed warn passes and an
  unarmed one warns, as DYD-1734's kept rows do for their three kinds. The dangerous rule, the bypass
  rule and the cd chain cannot be switched off, so the marker folder is their proof.
- **The worker lane.** Every kind but the worker refusal also runs with `agent_id` on every call,
  and `WorkerCall_MeetsTheNudges` sends permitted worker calls, a `dydo check` chain included,
  that meet a block and a warn. The W plants break only the worker lane.
- **Eval and remote strings.** Their real-launch rows warn read or not, since an unknown quoted
  operand counts; their inner `rg -n` data rows carry the red (R01-R03).
- **The host-memory row names its folder by absolute path.** A relative `mem/note.md`, written from
  the project whose settings name `<project>/mem` as the `autoMemoryDirectory`, is not refused. See
  Product observations.
- **B85 and the GS-03 rows use `tail -f`.** They are the bug inputs, so they keep it. The case's own
  warn on `tail -f`/`tail --follow` is the one asserted. The shipped poll-loop nudge fires beside
  it on the same launches; a row where only one of the two fired would fail `Meet`.
- **B86 reaches the shipped patterns.** The C plants below edit them in `ConfigFactory`, which
  `dydo init` writes into the case's `dydo.json` and `MergeSystemNudges` pins. Severity pinning
  itself (#64) is DYD-1734's kept `IndirectDydo_IsBlockedOnEveryTry`.

**Left out on purpose.** No row pins a known residual (G3): the install nudge and command-nudge
analysis do not resolve aliases, follow script files or evaluate file-descriptor routing. The
`env -S`, `/usr/bin/env` and `sudo env` prefixes that slip past the review-block nudge belong with
it to DYD-3320.

**Windows.** No row depends on the platform. The commands name only relative paths, except the
host-memory row, whose absolute path is single-quoted in Bash and read the same under either
separator by the memory check. L7 adds the three classes to `GUARD_CLASSES`. No Windows plant was
run.

## Traps ported and dropped

Old rows read at `e32ce33b1`: every row in the four files that meets a nudge, a dydo command line,
or a hard block beside a warn. The CLI `""` lane copies belong to DYD-3321.

| Old rows | What became of them |
|---|---|
| `GuardSecurityTests.Finding4_DydoMatchingPattern_NowFires` (1) | `O.DydoCommandLine_MeetsTheNudges`, with the case's own warn and block in place of the shipped poll-loop. |
| `Finding4_DangerousPattern_CheckedBeforeNudges` (1) | L1. |
| `Issue155_*` (5) | `O.DydoChain_KeepsTheShellChecks`, with `cat .env` for the off-limits read, plus a protected delete and a dydo command last. The bare `dydo whoami` twin is a `CdChain` pass row. |
| `Issue64_IndirectDydo_IsBlockedWhateverDydoJsonSaysOfTheNudge` (2) | Dropped: DYD-1734's kept `IndirectDydo_IsBlockedOnEveryTry` carries the removed and downgraded rows. |
| `NudgeMatchTimeout_IsRefusedOnEveryAttempt` (4) | `R.NudgeMatchTimeout_IsRefusedOnEveryTry`, all four, the `new-file` row included: no kept row carries a nudge timeout. Each row also shows the short twin passing. |
| `NestedGroupComment_DoesNotConsumePollingNudgeRetry` (3) | `B.CommentInANestedGroup_MeetsNoNudge`. |
| `NestedGroupData_KeepsWarningOrderAndRetry` (3) | `B.DataInANestedGroup_KeepsTheOrderAndTheRetry`; the hard-blocked rows now also assert the warn is never named. |
| `Gs03_RunnerAndRemoteLaunch_KeepsThePollLoopNudge` (11) | `B.RunnerOrRemoteLaunch_Warns`, all 11; each also checks the retry passes. |
| `Gs03_UninventoriedArguments_KeepTheWarning` (10) | Six are `B.UninventoriedArgument_Warns`. `script -c`, `su -c`, `tmux` and `unknown-wrapper` are `R.MatchThatCounts_Warns` contract rows on `zap-it`. |
| `Gs03_ContextBody_HookDenialAndRetry` (9), `Gs02_HereStringBoundary_GluedPollLoopWarnsOnceThenPasses` (1) | Eight in `B.BodyACodeConsumerReceives_Warns`. The launch past Bash's closing quote and the GS-02 glued terminator are `B.LaunchOutsideTheHereStringBody_Warns`. |
| `b8b423ae7` `GuardIntegrationTests` indirect-dydo block (DYD-1734's carry-in) | `R.IndirectDydo_*`: `bash dydo check`, `sh dydo check` and `dotnet tool run other-tool --flag` verbatim, the rest by the same wrapper forms. The other pass twins (`dotnet build`, `dotnet run` without a dydo verb, `python3 -m pytest`, `py -3 script.py`) are not repeated. |
| `Gs03_ContextBody_HookLiteralControl` (5) | `B.BodyOnlyPrinted_Passes`. |
| `Gs03_HostEdge_HookFirstAndRetry` (37) | `B.NestedCapture_WarnsOnlyWhereItsChainRunsIt`, all 37, ids kept. `--host claude` and the canary-bytes check are dropped: the guard never runs the command, and L4 owns Q11. |
| `CaseArm_MatchingExecutableArm_IsDeniedByHook` (1) | `B.CaseArmInAnExpandingBody_IsRefusedBeforeTheWarn`, without the production refusal text. |
| `CaseArm_ProtectedMutation_IsDeniedOnFirstAndRetry` (4) | L5: protected file operations. |
| DYD-1734's `LaunchWordsInTextACommandReads_MeetNoNudge` (kept) | Stays. L6 adds the shell forms around it, not its rows. |
| Corpus `WarnedLookAlike` PR-body rows | DYD-3320 (review-block nudge), as L1 recorded. |
| `GuardOffLimitsTests`, `DangerousPatternCultureTests` | No L6 rows. |

## Plants

Each plant was one or two exact source edits. A driver, kept out of the repo under `/tmp`, checked
that each anchor occurs once, applied the edits, ran the three classes through `run_tests.py` under
the gate lock and the 8G cap, recorded every failing row, and restored the bytes. No red run was a
build error. A plant that would leave a member unused keeps it referenced (`x.Length < 0 && …`).
`G` is `Commands/GuardCommand.cs`, `A` is `Services/BashCommandAnalyzer.cs` and `C` is
`Services/ConfigFactory.cs`. The first pass ran on the 163 rows. Four plants stayed green, so five
rows were added (see below) and those four reran on the 168.

| Plant | Edit | Red rows |
|---|---|---|
| G01 | warns run before every hard block | 83 |
| G02 | worker refusal after the warns | 2, both worker rows |
| G03 | dangerous rule after the warns | 1 |
| G04 | cd chain after the warns | 1 |
| G05 | file analysis (bypass, protected, host memory) after the warns | 8 |
| G06 | block nudges after the cd chain and the file analysis | 5, every B79 row |
| G07 | file analysis skipped for a dydo line | 4 |
| G08 | dangerous rule skipped for a dydo line | 2 |
| G09 | block nudges skipped for a dydo line | 2 |
| G10 | warn nudges skipped for a dydo line | 3 |
| G11 | cd chain not skipped for dydo | 2 |
| G12 | cd chain never refused | 4 |
| G13 | a timed-out nudge match passes | 4, every timeout row |
| G14 | every raw match counts | 36 |
| G15 | no raw match counts | 101 |
| A01 | comments not relieved | 4 |
| A02 | no recorded search operand relieved | 7 |
| A03 | `rg -n` relieves any quote | 1, `rg -n "zap-it" docs` (added) |
| A03b | A03 plus an interpolating double quote as literal | 1 |
| A04 | `grep -iE` relieves a single quote | 1 |
| A05 | `git grep` without `-n` relieved | 0, equivalent: the operand index guard (2, 4 or 5) never reaches a 3-word prefix |
| A06 | Get-CimInstance operands not relieved | 2 |
| A07 | `Get-Process` predicates relieved too | 1 |
| A08 | group words not counted again | 1, `@(@(rg -n 'tail -f' notes))` (added) |
| A09 | a shell consumer reads as data | 14 |
| A10 | an unknown consumer reads as data | 9 |
| A11 | an enclosing capture's consumer ignored | 13 |
| A12 | command strings not read recursively | 4 |
| A13 | an unquoted script word gains inner relief | 2, `CommandStringBuiltFromPieces` (added) |
| A14 | a body's expansions keep the body's relief | 1 |
| A15 | literal bodies not relieved | 23 |
| A16 | captures not read | 1 |
| A17 | any program's body is data | 1, `sort <<'EOF'` (added) |
| A18 | an undeclared dialect read as bash only | 0, equivalent here: a Claude Bash or PowerShell call always declares its dialect. The unknown-shell reading is L4's |
| A20 | a shell's stdin body not read as code | 3 |
| A22 | a concatenated quote counts as literal | 1 |
| A23 | `rg --glob` values not skipped | 1 |
| C01 | `npx` takes no options before dydo | 2 |
| C02 | `dotnet tool run` not read | 1 |
| C03 | a shell's dydo word not bounded | 1, `bash dydo-helper.sh` |
| C04 | `py` not a Python wrapper | 1 |
| C05 | `npx` only at line start | 2 |
| C06 | `pwsh` and `powershell` not shell wrappers | 2 |
| W01 | worker: warns before the hard blocks | 9, every worker `HardBlock` |
| W02 | worker: warns skipped | 6 |
| W03 | worker: block nudges skipped | 2 |
| W04 | worker: dangerous rule skipped | 1 |
| W05 | worker: cd chain skipped | 1 |
| W06 | worker: file analysis skipped | 5 |
| R01 | P: `eval` string not read | 1, its data row |
| R02 | P: `ssh` string not read | 1, its data row |
| R03 | P: `watch` string not read | 1, its data row |
| S01 | a sequence after an inner pipeline makes its output data | 3, the code rows |
| H01 | Bash need not quote the launch | 3, H01-posix, both H21 |
| H01b | H01, and no quote toggles body text | 4, adds the Bash `LaunchOutside` |
| H02 | a glued terminator ends the body, glued word relieved | 3, PowerShell `LaunchOutside`, H07, H12 |
| C07 | `bash`, `sh` not wrappers | 4 |
| C08 | a shell needs an option before dydo | 2, the bare forms |
| C09 | every `dotnet tool run` refused | 1 |

59 plants: 57 red, A05 and A18 equivalent. `P` is `Services/CommandPosition.cs`. The round-1
plants ran on the 195 rows. Every method has a red plant:

| Method | Plants that redden its rows |
|---|---|
| `O.BlockNudge_RefusesBeforeTheLaterStage` | G06, G12, G15 |
| `O.HardBlock_NeitherArmsNorSpendsTheWarn` | G01-G05, G10, G12, G15, W01, W02, W04-W06 |
| `O.WarnAlone_LeavesItsMarkerUntilTheRetry` | G01, G15 |
| `O.WorkerCall_MeetsTheNudges` | W02, W03 |
| `O.DydoCommandLine_MeetsTheNudges` | G01, G09, G10, G15 |
| `O.DydoChain_KeepsTheShellChecks` | G07, G08 |
| `O.CdChain_IsSkippedForDydoCommandsOnly` | G11, G12 |
| `R.MatchThatCounts_Warns` | G01, G15 |
| `R.RecordedDataOperand_Passes` | A02, A06, A23, G14 |
| `R.UnrecordedOperand_Warns` | A03, A03b, A04, A07, A22, G01, G15 |
| `R.CommentBodyOrInnerDataOperand_Passes` | A01, A02, A12, A15, G14, R01-R03 |
| `R.CodeTheShellRuns_Warns` | A09, A10, A17, G01, G15 |
| `R.CommandStringBuiltFromPieces_Warns` | A13 |
| `R.Capture_BelongsToTheRealLaunch` | A02, G14, G15 |
| `R.IndirectDydo_IsRefusedOnEveryTry` | C01, C02, C04-C08, G15 |
| `R.WrapperRunningSomethingElse_Passes` | C03, C09 |
| `R.NudgeMatchTimeout_IsRefusedOnEveryTry` | G13 |
| `B.RunnerOrRemoteLaunch_Warns`, `B.UninventoriedArgument_Warns` | G01, G15 |
| `B.BodyACodeConsumerReceives_Warns` | A09, A10, G01, G15 |
| `B.LaunchOutsideTheHereStringBody_Warns` | H01b (Bash row), H02 (PowerShell row) |
| `B.SequenceEndingAnInnerPipeline_KeepsTheEnclosingConsumer` | S01 |
| `B.BodyOnlyPrinted_Passes` | A12, A15, A20, G14 |
| `B.NestedCapture_WarnsOnlyWhereItsChainRunsIt` | A09-A12, A14-A16, A20, G01, G14, G15 |
| `B.CommentInANestedGroup_MeetsNoNudge` | A01, G14 |
| `B.DataInANestedGroup_KeepsTheOrderAndTheRetry` | A08, G01, G05, G15 |
| `B.CaseArmInAnExpandingBody_IsRefusedBeforeTheWarn` | G01, G05 |

Every `HardBlock` row is red under its own kind's plant: G02 for the worker refusal rows, G03 for
the dangerous rule, G04 for the cd chain, G05 for the protected, host-memory and bypass rows, and
W04-W06 for the same kinds with `agent_id`. C03 and C09 are selective false positives; each reddens
only its own twin. Five twins (`dydo check`, `npx prettier`, `dotnet tool list`, `bash
scripts/build.sh`, `python tools/dydo_report.py`) each guard their own selective false positive
(`npx` refusing any package, a shell any script) and have no plant. After the last plant `git
status` showed only the L6 files; the green rerun passed 195 of 195.

## Hostile runs

Same method as DYD-1734's checklist and L1. Each hostile folder was built fresh under
`/var/tmp/dyd3451-hostile`. Its values reached the test host through a `.runsettings` file passed
after `--`, and the folder was listed before and after.

| Run | The test host's environment | Result | Hostile folder after |
|---|---|---|---|
| H-env | `HOME`, `CLAUDE_CONFIG_DIR` (settings naming the hostile folder as `autoMemoryDirectory`), `CODEX_HOME`, the `XDG_*` homes; a `~/.gitconfig` with a failing hook path, `gpgsign`, another default branch; foreign `GIT_DIR`/`GIT_WORK_TREE`; `GH_REPO`; marker-leaving `BASH_ENV`/`ENV`; `SHELL` a fake `pwsh`; proxies at `127.0.0.1:9`; `PATH` led by marker-leaving fake `git`, `bash`, `sh`, `pwsh`, `dotnet`, `node`, `python3` (exit 97), then an entry holding `:` | 168 passed | One file added, `xdg-config/Reqnroll/userid` |
| H-tmp-git | `TMPDIR` is a git checkout with one commit | 168 passed | Unchanged |

Both ran on the 168 rows of `8187fa4ac`; round 1 added no fixture.

No marker was written: no row starts a process, and no row's command reaches the merge-route or
PR-ready git lookups. The `userid` file is Reqnroll's telemetry id, written when the test assembly
loads, as DYD-1734 recorded. A `TMPDIR` holding a foreign `dydo.json` fails every row at setup by
design (`FixtureRoot`); L1 ran it, and L6 adds no fixture of its own that could change that.

## Product observations

- **[DYD-3474](https://linear.app/bodnar-balazs/issue/DYD-3474), Bug, Backlog.** A shell write into
  the `autoMemoryDirectory` named by a relative path (`echo x > mem/note.md` from the project) is
  not refused. The absolute path is. `HostMemoryFolders.Contains` matches the path as written. It
  belongs with L5's B77 or DYD-2257, so the L6 row names the folder absolutely.
- **The code's order has more stages than the spec's five parts.** `HandleBashCommand` runs the lift
  checks, the worker refusal, the dangerous rules, the merge route, the block nudges, the PR-ready
  check, the cd chain, the file analysis and then the warns. The spec's order (dangerous, nudges,
  cd, bypass, file operations) holds within it. The merge-route and PR-ready stages are DYD-3320's.

## Refusals met during the work

The dydo hook refused these commands for their form only; each time the prescribed route was taken
once for the identical task:
- a heredoc writing the plant driver plus a `python3 -c` check (inline interpreter): the file
  editor, and the driver's own `--check` mode;
- a heredoc after `cd` (chained `cd`): the same command without the `cd`; in round 1 a `cat`
  after `cd`: the files were read by literal path with the file reader (DYD-3513);
- the hostile runs looping over `$run` (variable beside a write): two runs with literal paths.

Round 1 also met the shipped indirect-dydo block on a read-only `grep` quoting that form: not
retried; a narrower search read the same file. An earlier run hit an API rate limit before
writing output; the rerun is the one recorded.

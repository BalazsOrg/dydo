---
area: project
type: reference
---

# DYD-1734 - The guard-hook tests, rebuilt from the spec

[DYD-1734](https://linear.app/bodnar-balazs/issue/DYD-1734) on base
`b8b423ae7b705f51701cee6de28be53fced6bd71`. This record is the author's; it claims no
independent review. The worked example for rebuilding a test area under the DYD-1722 rulings. Copy the method for the
next guard areas; the counts and times are at the end.

## The rule it applies

A test stays only if a realistic boundary test would not go red for the same bug, and the bug
happens in practice. Resolution is no reason to keep a test (Balazs, DYD-1722). So nothing old is
migrated: the area is rebuilt from the spec at its boundary, and an old test survives only as a
*ported trap*, a new boundary case carrying the bug's exact input.

## The method, as it ran

1. **Spec → behaviour list.** Read the area's spec, not its tests: `dydo/understand/guard-system-hook.md`,
   `-paths.md`, `-nudges.md`, `-enforcement.md`, `dydo/reference/dydo-commands-core.md` (`dydo guard`),
   `dydo/reference/configuration.md` (Nudges), `dydo/files-off-limits.md`, DR 041/045/055. The
   captain's 16-row list was the acceptance. Reading the spec against it found one promised
   behaviour the list missed (a new-file nudge runs after the path tiers); it became one case.
2. **Boundary cases.** Every case drives `dydo guard` from outside, the answer read from the exit
   code, stdout and stderr, plus file state where the behaviour is state (DYD-39). The entry points,
   as they are: the in-process cases send hook JSON on stdin through `GuardWithStdinAsync`, the
   daily-validation ones with `--host claude`; three cases spawn the built CLI
   (`dotnet dydo.dll guard`): one allow with `--host claude`, one deny, and the DYD-675 `@'…'@`
   trap. Two cases use the CLI argument mode, which the spec keeps for diagnostics: the `cli` row of
   `OutsidePreToolUse` (`--action edit --path .env`, in-process) and the spawned DYD-675 case
   (`--command`). Cases that share a
   shape are `[Theory]` rows; a row's expected value comes from the spec text, never from the code.
   A shared base (`Integration/GuardHook/GuardHookCaseBase.cs`) builds payloads and edits
   `dydo.json`; the cases append to the `dydo.json` init wrote, so the shipped nudges stay live.
3. **Tags.** Each method carries one `[Trait("Job", ...)]` true of every row: `contract:` cites
   the doc or DR, `trap:` names the bug. A method mixing a contract and a trap row says both.
4. **Trap pass.** Read every old file for bugs a boundary case must carry. Ported as boundary
   cases: LC-1021, DYD-39, DYD-386, DYD-396 (two), DYD-406 GS-03, DYD-431 A-02/A-02b, DYD-499/503,
   DYD-501, DYD-675, DYD-881 (the must-allow twin). Dropped: the Windows UNC rows (never observed,
   ruled out), the unit tests of `HookInputExtensions`, and the "command warn's pass let a new-file
   warn through" row: since markers are keyed by the command, the two can no longer collide, so the
   bug cannot happen. The reason given for the unit tests, that the boundary patch rows go red for
   the same bugs, was wrong: r1's CRLF plant and patch-order plant left the area green. Their bugs
   now have boundary rows (CRLF variants of the deny patch rows; a two-Add patch whose first target
   fills `$1`).
5. **Green.** All new cases green on the code as it is.
6. **Red check, scripted.** One driver (kept out of the repo) holds a list of plants: an exact
   source edit, the tests it should redden. For each it applies the edit, runs those tests through
   the facade under the memory cap, records the output, and restores the bytes. Traps plant the
   original bug where it is known (the DYD-881 line reverted, the DYD-503 marker without the
   command, warns before hard blocks for DYD-386). 46 plants, every one red for the reason its
   tag names; record below. Two lessons: `TreatWarningsAsErrors` with IDE0051/IDE0060 turns a
   plant that orphans a member into a build error, so keep the member referenced
   (`x.Length < 0 && Member(x)`); and check each red log for a test failure, not a compile error.
7. **Delete.** Whole files, since every case in them was on the audit list; the build's
   IDE0051 found no orphaned helper. Live references followed: the Windows CI job's exact class
   list, one harness comment.
8. **Green again, then the full suite once.**
9. **Plant every deleted row before review.** Review r1 (DYD-1751) failed the first candidate with
   12 blockers, and every one was found the same way: take a deleted row, break the code it
   guarded, and watch the new area stay green. The trap pass had read the old tests for named
   bugs. It missed the must-deny variants of rows it kept (a CRLF patch, a named `~/.claude*`
   profile, a `notebook_path`, a `..` in `file_path`, a relative patch target into host memory)
   and the must-allow twins (`dotnet run`, a folder beside the `autoMemoryDirectory`). So the trap
   pass is not enough on its own. Before review, run the reviewer's pass yourself: for each deleted
   row, one plant of the bug it guarded; every plant the area survives becomes a row, red-checked
   with that plant. The r1 fix did this for its blockers (P47-P64).

## Out of area, and where each cut goes

Q8 kept this rebuild to the hook itself and left deep bash reading to the guard-shell rebuild. These
deleted rows test another area. They are not carried here, and each area's rebuild (DYD-1741)
decides them under the same rule.

| Deleted rows at `b8b423ae7` | What they test | Goes to |
|---|---|---|
| `GuardCommandTests.RealLaunch_MeetsItsNudge` (10 rows), and the `LaunchWordsInTextACommandReads_MeetNoNudge` rows beyond the five kept | which launch words a command nudge sees (DYD-406) | guard-shell |
| `GuardIntegrationTests.Guard_IndirectDydo_IsBlocked` forms such as `npx -q`, `npx --yes`, `dotnet tool run`, `bash -c`, `sh -c`, `python3`, `py`; `Guard_IndirectDydo_FalsePositiveSafety` rows other than `dotnet run`; `Guard_ChainedIndirectDydo_StillCaught` | how the shipped indirect-dydo patterns read a command line | guard-shell |
| `GuardIntegrationTests.Guard_ProtectedPath_BashMutatingOperationBlocked`: `mv dydo/index.md gone.md`, `cp permissive.md dydo/files-off-limits.md`, `cp dydo/index.md backup.md` | which file operations the bash analyzer extracts (move away, copy out) | guard-shell |
| `GuardIntegrationTests.Guard_GitStashAndMerge_NotBlocked`, `Guard_OtherGitCommands_NotBlocked` | git commands the shell rules pass | guard-shell |
| `GuardA02bProofTests`: the closed-backtick here-strings after `cat`, around `rm dydo/index.md` and around `echo x > dydo.json`, and the `git push origin main` form | the shell reader on here-string backtick substitutions (DYD-431 A-02b) | guard-shell |
| `GuardWarnOrderTests.HardBlock_WithAMatchingWarn_*` rows for the worker refusal, the dangerous-command rule, the bypass rule, a protected and a host-memory shell op, and the cd chain | the DYD-386 order for each further hard-block kind; this area keeps it for a block nudge, the off-limits tier and a new-file block | guard-shell |
| `GuardWarnOrderTests.ModeSet_WithAHardBlock_NeitherArmsNorSpendsAnyWarn` | the mode-set reminder under a hard block, with `permission_mode` | mode-set |
| `GuardAtCommandTests` CLI rows, and `GuardAtCommandProcessTests` rows beyond the spawned `--command` here-string | the CLI argument parser on text starting with `@` (DYD-675) | DYD-1741 (CLI) |
| `GuardIntegrationTests` argument-mode rows (`GuardAsync("edit", …)`, `Guard_CommandOption_*`) | the diagnostic `--action`/`--path`/`--command` mode | DYD-1741 (CLI) |
| `ClaudeGuardWiringTests.FreshInitWithClaude_ValidatesWithoutClaudeWarning`, `FreshInitWithoutClaude_ValidatesWithoutClaudeSettings`, `RejoiningClaude_ClearsTheReportedMissingGuard`, and the `claude-guard-wiring.feature` scenario | `dydo validate` on Claude settings after init and rejoin | validate; the fresh-init twin is still covered by `ValidateCommandTests` |
| `ClaudeGuardWiringTests.MalformedSettings_WarnWithoutThrowing_AndJoinRefusesThem` | `dydo init claude --join` refusing malformed settings | DYD-1741 (init) |

The Windows UNC rows of `GuardCommandTests` did not move: Q9 ruled them out.

## Counts and times

Same runner, `gap_check.py test --stack dotnet -- --filter <area>`, this host, 2026-12-03.

| | Cases (rows) | Test duration | Wall (facade) |
|---|---|---|---|
| Old area | 288 (281 passed, 7 skipped) in 14 classes + 1 scenario | 13 s | 23 s |
| New area | 46 methods, 138 rows | 6 s | 20 s |
| New area after the r1 fix | 48 methods, 168 rows | 5 s | 20 s |

The r1 fix added 30 rows for DYD-1751's twelve blockers and two of its shoulds, all but two of them
on methods that existed; the two new methods are the cd-chain refusal and the `dotnet run` twin.
The full suite on the fix's tree: 4474 passed, 37 skipped, 0 failed, 3 m 46 s test duration, 238 s
wall, exit 0.

## Red-check record

Each plant ran `python3.14 DynaDocs.Tests/coverage/gap_check.py test --stack dotnet -- --filter
<the tests selected>` under the memory cap, on `cdcf82349` (P46 on `a49a6a988`). The label names
the break; the exact old and new text of every plant is in the driver posted on DYD-1734. Below:
the tests selected, where it was planted, the red run's summary line and its first failure. Every plant was restored by its bytes; the green re-run after the last one passed 138/138.
An allowed call where a deny is due shows as a `JsonReaderException`: the deny assertion parses an
empty stdout.

| Plant | Tests selected | Planted in | Red run | First failure |
|---|---|---|---|---|
| P01-lc1021-exit2 | GuardHookAnswerTests.Refusal_IsExitZeroWithOneAsciiDenyObject, GuardHookProcessTests.RefusedCall_ExitsZeroWithOneDenyDecision | `Commands/GuardCommand.Refusal.cs` | Failed!  - Failed:     2, Passed:     0, Skipped:     0, Total:     2, Duration: 322 ms | Assert.Equal() Failure: Values differ |
| P02-non-ascii-reason | GuardHookAnswerTests.Refusal_IsExitZeroWithOneAsciiDenyObject | `Commands/GuardCommand.Refusal.cs` | Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1, Duration: 133 ms | Assert.All() Failure: 1 out of 268 items in the collection did not pass. |
| P03-deny-everywhere | GuardHookAnswerTests.OutsidePreToolUse | `Commands/GuardCommand.Refusal.cs` | Failed!  - Failed:     2, Passed:     0, Skipped:     0, Total:     2, Duration: 113 ms | exit 0, stdout: {"hookSpecificOutput":{"hookEventName":"PreToolUse","permissionDecision":"deny","permissionDecisionReason":"BLOCKED: Path is off-limits to all a |
| P04-plan-mode-open | GuardHookAnswerTests.PlanModeTools_AreRefused | `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:     0, Skipped:     0, Total:     2, Duration: 105 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P05-agent-notice-gone | GuardHookAnswerTests.AgentTool_PassesWithANotice | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1, Duration: 76 ms | Assert.StartsWith() Failure: String start does not match |
| P06-configured-offlimits-off | GuardHookPathTierTests.OffLimitsPath_IsRefusedForEveryOperation, GuardHookPathTierTests.OffLimitsMatching_IgnoresCase | `Services/OffLimitsService.cs` | Failed!  - Failed:     8, Passed:     1, Skipped:     0, Total:     9, Duration: 680 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P07-hardcoded-system-gone | GuardHookPathTierTests.DydoSystemState_IsOffLimitsWithAnEmptyOffLimitsFile | `Services/OffLimitsService.cs` | Failed!  - Failed:     3, Passed:     0, Skipped:     0, Total:     3, Duration: 135 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P08-case-sensitive-globs | GuardHookPathTierTests.OffLimitsMatching_IgnoresCase | `Utils/GlobMatcher.cs` | Failed!  - Failed:     3, Passed:     0, Skipped:     0, Total:     3, Duration: 212 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P09-whitelist-lifts-hardcoded | GuardHookPathTierTests.Whitelist_LiftsOnlyConfiguredPatterns | `Services/OffLimitsService.cs` | Failed!  - Failed:     1, Passed:     2, Skipped:     0, Total:     3, Duration: 101 ms | Assert.Equal() Failure: Strings differ |
| P10-whitelist-ignored | GuardHookPathTierTests.Whitelist_LiftsOnlyConfiguredPatterns | `Services/OffLimitsService.cs` | Failed!  - Failed:     1, Passed:     2, Skipped:     0, Total:     3, Duration: 95 ms | Assert.Equal() Failure: Strings differ |
| P11-protected-binds-reads | GuardHookPathTierTests.ProtectedFile_IsReadable | `Commands/GuardCommand.cs`; `Commands/GuardCommand.cs` | Failed!  - Failed:     4, Passed:     0, Skipped:     0, Total:     4, Duration: 814 ms | Expected an allowed call but got exit 0. |
| P12-protected-tier-off | GuardHookPathTierTests.ProtectedFile_FileToolWrite_IsRefused, GuardHookPathTierTests.ProtectedFile_ShellMutation_IsRefused | `Services/OffLimitsService.cs` | Failed!  - Failed:    10, Passed:     0, Skipped:     0, Total:    10, Duration: 855 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P13-lane-check-on-every-caller | GuardHookPathTierTests.DydoCommandRewritingAProtectedFile_Passes | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     1, Skipped:     0, Total:     2, Duration: 370 ms | Expected an allowed call but got exit 0. |
| P14-inline-interpreter-rule-gone | GuardHookPathTierTests.InlineInterpreterCode_IsRefused | `Services/BashCommandAnalyzer.cs` | Failed!  - Failed:     3, Passed:     0, Skipped:     0, Total:     3, Duration: 691 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P15-stdin-python-rule-gone | GuardHookPathTierTests.PythonProgramOnStdin_IsRefused | `Services/BashCommandAnalyzer.cs` | Failed!  - Failed:     3, Passed:     1, Skipped:     0, Total:     4, Duration: 562 ms | Assert.Equal() Failure: Strings differ |
| P16-host-memory-unseen | GuardHookPathTierTests.HostMemoryWrite_IsRefused | `Commands/GuardCommand.cs` | Failed!  - Failed:     4, Passed:     0, Skipped:     0, Total:     4, Duration: 570 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P17-host-memory-reads-closed | GuardHookPathTierTests.HostMemoryRead_Passes | `Commands/GuardCommand.cs`; `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:     1, Skipped:     0, Total:     3, Duration: 466 ms | Expected an allowed call but got exit 0. |
| P18-patch-add-only | GuardHookWriteTargetTests.PatchTarget_IsJudgedByItsKind | `Commands/GuardCommand.cs` | Failed!  - Failed:     3, Passed:     2, Skipped:     0, Total:     5, Duration: 231 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P19-patch-delete-always-refused | GuardHookWriteTargetTests.PatchOfOrdinaryFiles_Passes | `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:     0, Skipped:     0, Total:     2, Duration: 148 ms | Expected an allowed call but got exit 0. |
| P20-patch-cwd-ignored | GuardHookWriteTargetTests.RelativePatchTarget_ResolvesAgainstTheHookCwd | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1, Duration: 120 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P21-DYD396-body-read-as-header | GuardHookWriteTargetTests.PatchBodyLineQuotingAHeader_IsNoTarget | `Models/HookInputExtensions.cs` | Failed!  - Failed:     1, Passed:     2, Skipped:     0, Total:     3, Duration: 171 ms | Expected an allowed call but got exit 0. |
| P22-DYD396-no-cwd-unresolved | GuardHookWriteTargetTests.RelativePatchTargetWithoutCwd_ResolvesAgainstTheProcessDirectory | `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:     0, Skipped:     0, Total:     2, Duration: 189 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P23-patch-add-move-never-create | GuardHookWriteTargetTests.NewFileNudge_FiresOnlyOnAFileAWriteToolCreates | `Models/HookInputExtensions.cs` | Failed!  - Failed:     2, Passed:     7, Skipped:     0, Total:     9, Duration: 533 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P24-new-file-warn-as-block | GuardHookWriteTargetTests.NewFileWarn_BlocksTheFirstWrite_AndPassesTheRetry | `Commands/GuardCommand.NewFileNudges.cs` | Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1, Duration: 162 ms | Expected an allowed call but got exit 0. |
| P25-notice-blocks | GuardHookWriteTargetTests.NewMarkdownOutsideDydo_PassesWithANotice, GuardHookNudgeTests.NudgeSeverity_DecidesEveryTry | `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:     6, Skipped:     0, Total:     8, Duration: 725 ms | Expected an allowed call but got exit 0. |
| P26-warn-never-spent | GuardHookNudgeTests.NudgeSeverity_DecidesEveryTry, GuardHookNudgeTests.WarnRetry_PassesOnlyTheSameCommand | `Commands/GuardCommand.cs` | Failed!  - Failed:     3, Passed:     4, Skipped:     0, Total:     7, Duration: 1 s | Assert.Equal() Failure: Strings differ |
| P27-DYD503-marker-ignores-command | GuardHookNudgeTests.WarnRetry_PassesOnlyTheSameCommand, GuardHookNudgeTests.InstallWarn_ADifferentInstallAfterAWarn_IsWarnedToo | `Commands/GuardCommand.cs` | Failed!  - Failed:     3, Passed:     2, Skipped:     0, Total:     5, Duration: 1 s | Assert.Equal() Failure: Collections differ |
| P28-marker-whitespace-exact | GuardHookNudgeTests.WarnRetry_PassesOnlyTheSameCommand | `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:     2, Skipped:     0, Total:     4, Duration: 1 s | Assert.Equal() Failure: Values differ |
| P29-only-first-warn-armed | GuardHookNudgeTests.TwoWarnsOnOneCall_PassTogether_AndSpendTogether | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1, Duration: 515 ms | Assert.Contains() Failure: Sub-string not found |
| P30-DYD386-warn-before-hard-blocks | GuardHookNudgeTests.HardBlock_NeitherArmsNorSpendsTheWarnOnTheSameCall | `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:     0, Skipped:     0, Total:     2, Duration: 475 ms | try 1: BLOCKED: Warning A |
| P31-DYD406-every-match-counts | GuardHookNudgeTests.LaunchWordsInTextACommandReads_MeetNoNudge | `Commands/GuardCommand.cs` | Failed!  - Failed:     4, Passed:     1, Skipped:     0, Total:     5, Duration: 674 ms | Assert.Equal() Failure: Strings differ |
| P32-body-file-unread | GuardHookNudgeTests.ReviewBlock_WarnsAPullRequestWithoutAnIndependentReview | `Commands/GuardCommand.PrReady.cs` | Failed!  - Failed:     1, Passed:     3, Skipped:     0, Total:     4, Duration: 740 ms | Assert.Equal() Failure: Strings differ |
| P33-install-nudge-notice | GuardHookNudgeTests.InstallNudge_WarnsAnInstall_NotARestore | `Services/ConfigFactory.cs` | Failed!  - Failed:     3, Passed:     3, Skipped:     0, Total:     6, Duration: 612 ms | Assert.Equal() Failure: Strings differ |
| P34-system-nudges-not-pinned | GuardHookNudgeTests.IndirectDydo_IsBlockedOnEveryTry | `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:     1, Skipped:     0, Total:     3, Duration: 425 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P35-mode-set-unseen | GuardHookNudgeTests.ModeSet_IsWarnedOncePerCommand | `Commands/GuardCommand.ModeSet.cs`; `Commands/GuardCommand.ModeSet.cs` | Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1, Duration: 382 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P36-worker-allowlist-shrunk | GuardHookCallerTests.WorkerLane_AllowedDydoCommand_Passes | `Commands/GuardCommand.WorkerLane.cs` | Failed!  - Failed:     2, Passed:     2, Skipped:     0, Total:     4, Duration: 409 ms | Expected an allowed call but got exit 0. |
| P37-worker-never-detected | GuardHookCallerTests.WorkerLane_TopLevelOnlyDydoCommand_IsRefused | `Commands/GuardCommand.cs` | Failed!  - Failed:     3, Passed:     0, Skipped:     0, Total:     3, Duration: 501 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P38-only-first-dydo-token | GuardHookCallerTests.WorkerLane_EveryDydoTokenInTheLine_IsChecked | `Commands/GuardCommand.cs` | Failed!  - Failed:     4, Passed:     2, Skipped:     0, Total:     6, Duration: 614 ms | Assert.Equal() Failure: Strings differ |
| P39-daily-validation-off | GuardHookCallerTests.DailyValidation_ReportsAMissingClaudeGuard_AndAllowsTheCall | `Commands/GuardCommand.cs` | Failed!  - Failed:     3, Passed:     0, Skipped:     0, Total:     3, Duration: 143 ms | Assert.StartsWith() Failure: String start does not match |
| P40-validation-unthrottled | GuardHookCallerTests.DailyValidation_RunsOncePerDay | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1, Duration: 144 ms | Assert.Equal() Failure: Strings differ |
| P41-DYD39-state-where-it-runs | GuardHookCallerTests.DailyValidation_LeavesNoDydoStateOutsideTheDydoRoot | `Commands/GuardCommand.cs`; `Commands/GuardCommand.cs` | Failed!  - Failed:     3, Passed:     0, Skipped:     0, Total:     3, Duration: 436 ms | a dydo folder appeared where the guard ran |
| P42-DYD881-original-bug | GuardHookCallerTests.HereStringBacktick_IsRefused_NotFailedOpen | `Services/ShellReader.cs` | Failed!  - Failed:     2, Passed:     0, Skipped:     0, Total:     2, Duration: 91 ms | Assert.DoesNotContain() Failure: Sub-string found |
| P43-over-eager-backtick-fix | GuardHookCallerTests.HereStringClosedBacktick_IsAllowed | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1, Duration: 74 ms | Expected an allowed call but got exit 0. |
| P44-allow-writes-stdout | GuardHookProcessTests.AllowedCall_ExitsZeroWithEmptyStdout | `Commands/GuardCommand.Refusal.cs` | Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1, Duration: 176 ms | exit 0 |
| P45-DYD675-response-files | GuardHookProcessTests.HereStringArgument_IsTextAndGetsAVerdict | `Commands/CliParsing.cs` | Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1, Duration: 124 ms | Assert.DoesNotContain() Failure: Sub-string found |
| P46-new-file-nudge-before-tiers | GuardHookWriteTargetTests.NewFileNudge_RunsAfterTheTiers | `Commands/GuardCommand.cs`; `Commands/GuardCommand.cs` | Failed!  - Failed:     3, Passed:     0, Skipped:     0, Total:     3, Duration: 92 ms | BLOCKED: Any new file. |
| P47-B1-crlf-lines-skipped | GuardHookWriteTargetTests.PatchTarget_IsJudgedByItsKind, GuardHookPathTierTests.HostMemoryWrite_IsRefusedOnlyInAMemoryFolder | `Models/HookInputExtensions.cs` | Failed!  - Failed:     5, Passed:    13, Skipped:     0, Total:    18, Duration: 751 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P48-B1-header-trims-spaces-only | GuardHookWriteTargetTests.PatchTarget_IsJudgedByItsKind, GuardHookPathTierTests.HostMemoryWrite_IsRefusedOnlyInAMemoryFolder | `Models/HookInputExtensions.cs` | Failed!  - Failed:     3, Passed:    15, Skipped:     0, Total:    18, Duration: 677 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P49-B2-only-the-default-claude-profile | GuardHookPathTierTests.HostMemoryWrite_IsRefusedOnlyInAMemoryFolder | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     8, Skipped:     0, Total:     9, Duration: 749 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P50-B2-auto-memory-directory-ignored | GuardHookPathTierTests.HostMemoryWrite_IsRefusedOnlyInAMemoryFolder | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     8, Skipped:     0, Total:     9, Duration: 525 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P51-B2-folder-prefix-without-separator | GuardHookPathTierTests.HostMemoryWrite_IsRefusedOnlyInAMemoryFolder | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     8, Skipped:     0, Total:     9, Duration: 426 ms | Expected an allowed call but got exit 0. |
| P52-B3-host-memory-judges-unresolved-targets | GuardHookPathTierTests.HostMemoryWrite_IsRefusedOnlyInAMemoryFolder | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     8, Skipped:     0, Total:     9, Duration: 550 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P53-B4-new-file-warns-before-blocks | GuardHookNudgeTests.HardBlock_NeitherArmsNorSpendsTheWarnOnTheSameCall | `Commands/GuardCommand.NewFileNudges.cs` | Failed!  - Failed:     2, Passed:     4, Skipped:     0, Total:     6, Duration: 1 s | try 2: BLOCKED: Warning A |
| P54-B4-path-tier-after-warns | GuardHookNudgeTests.HardBlock_NeitherArmsNorSpendsTheWarnOnTheSameCall | `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:     4, Skipped:     0, Total:     6, Duration: 1 s | try 1: BLOCKED: Warning A |
| P55-B5-new-file-entry-counts-as-the-shipped-block | GuardHookNudgeTests.IndirectDydo_IsBlockedOnEveryTry | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     3, Skipped:     0, Total:     4, Duration: 640 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P56-B6-patch-targets-sorted-by-path | GuardHookWriteTargetTests.NewFileNudge_FiresOnlyOnAFileAWriteToolCreates | `Models/HookInputExtensions.cs` | Failed!  - Failed:     1, Passed:    11, Skipped:     0, Total:    12, Duration: 625 ms | Assert.Equal() Failure: Strings differ |
| P57-B7-file-path-traversal-unresolved | GuardHookPathTierTests.DydoSystemState_IsOffLimitsWithAnEmptyOffLimitsFile | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     3, Skipped:     0, Total:     4, Duration: 126 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P58-B8-notebook-path-ignored | GuardHookPathTierTests.ProtectedFile_FileToolWrite_IsRefused | `Models/HookInputExtensions.cs` | Failed!  - Failed:     1, Passed:     3, Skipped:     0, Total:     4, Duration: 290 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P59-B9-cd-chain-never-refused | GuardHookPathTierTests.CdChainedWithACommand_IsRefused | `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:     2, Skipped:     0, Total:     4, Duration: 669 ms | Assert.Equal() Failure: Strings differ |
| P60-B10-dotnet-run-pattern-matches-at-end | GuardHookNudgeTests.DotnetRun_IsBlockedOnlyWhenItRunsDydo | `Services/ConfigFactory.cs` | Failed!  - Failed:     2, Passed:     3, Skipped:     0, Total:     5, Duration: 702 ms | Assert.Equal() Failure: Strings differ |
| P61-B11-mode-set-clears-other-warns | GuardHookNudgeTests.ModeSet_IsWarnedOncePerCommand | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     1, Skipped:     0, Total:     2, Duration: 648 ms | BLOCKED: dydo mode set changes the mode of every agent on this machine. Run this only if you are the chief of staff readying overnight mode or ending it; otherw |
| P62-B12-non-object-settings-pass | GuardHookCallerTests.DailyValidation_ReportsAMissingClaudeGuard_AndAllowsTheCall | `Services/ClaudeGuardWiring.cs` | Failed!  - Failed:     1, Passed:     3, Skipped:     0, Total:     4, Duration: 293 ms | Assert.StartsWith() Failure: String start does not match |
| P63-S1-no-cwd-resolves-against-project-root | GuardHookWriteTargetTests.NewFileNudge_FiresOnlyOnAFileAWriteToolCreates | `Commands/GuardCommand.NewFileNudges.cs` | Failed!  - Failed:     2, Passed:    10, Skipped:     0, Total:    12, Duration: 519 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P64-S2-github-not-exempt | GuardHookWriteTargetTests.NewMarkdownOutsideDydo_PassesWithANotice | `Services/ConfigFactory.cs` | Failed!  - Failed:     1, Passed:     5, Skipped:     0, Total:     6, Duration: 192 ms | Assert.Equal() Failure: Values differ |

P47-P64 are the r1 fix's plants, one per blocker or should of DYD-1751 (B1 has two, B2 and B4
three and two), run by a second driver on the fix's working tree over `dcc9e4b39` in one capped,
gate-locked run. Each turned red exactly the rows added for its bug, none other: P47 the four CRLF
patch rows and the CRLF host-memory row; P48, the reviewer's `Trim(' ')` plant applied to both
trims, only the three protected CRLF rows, since `.env*` and a memory folder still match a path
with a trailing `\r` (P47 covers those); P49 the `~/.claude-personal2` row, P50 `{A}`, P51
`{A}-other`, P52 the relative target from `{X}`; P53 both new-file lanes, P54 both off-limits
lanes; P55 the shadowed row; P56 the two-Add row; P57 the `..` Read; P58 NotebookEdit; P59 the
two cd chains; P60 `dotnet run` and `dotnet run --project SomeApp`; P61 the configured-warn row;
P62 the `[]` row; P63 both `Write in src/` rows; P64 `.github/x.md`. No plant failed to build.
Every plant was restored by its bytes, and `git status` afterwards showed only the owned paths.

---
area: project
type: reference
---

# DYD-3491 - Guard-routes L6: the worker lane, the mode-set reminder and raw worktree removal

[DYD-3491](https://linear.app/bodnar-balazs/issue/DYD-3491) is leaf L6 of
[DYD-3320](https://linear.app/bodnar-balazs/issue/DYD-3320), behaviours R41-R50 of
[the area record](./dyd-1741-guard-routes-rebuild.md). It follows the method in
[dyd-1734-guard-hook-rebuild.md](./dyd-1734-guard-hook-rebuild.md). Branch
`dyd-3320-l6-lane-mode-worktree`, cut from `dyd-3320-guard-routes` at `6e416394`. Traps were read
from `1fed74fae`, and from `8f4f526aa^` for `GuardWarnOrderTests`. This record is the author's; it
claims no independent review.

## Files

All under `DynaDocs.Tests/Integration/GuardRoutes/`:

- `GuardRoutesL6CaseBase.cs` builds on `GuardHookCaseBase`, which stays unchanged. It sends a shell
  call as each host sends it:
  - Claude Code's `Bash` and `PowerShell` tools, with `--host claude`;
  - Codex's `Bash`, `shell_command`, `exec` envelope `["bash","-lc",…]` and bare `local_shell`
    argv, each with a `turn_id`.

  A sub-agent's call adds `agent_id`. It re-implements `IAsyncLifetime` to pin `SHELL` (below).
- `GuardRoutesWorkerLaneTests.cs` (R41-R44): 7 methods, 51 cases.
- `GuardRoutesModeSetTests.cs` (R45-R48): 8 methods, 53 cases.
- `GuardRoutesWorktreeRemovalTests.cs` (R49-R50): 3 methods, 115 cases.

Every case drives `dydo guard` as a hook call, and none uses the CLI `--command` lane. Each method
carries one `Job` tag. No row's answer depends on git: no command is a `gh` call or a `git push`,
and no lift record exists. So no row needs a checkout of its own. Nothing creates a container
network.

## Rows

| # | Method | Cases | What it pins (expected values from the spec text) |
|---|---|---|---|
| R41 | `CallerKind_OnlyAnAgentIdPutsTheCallInTheWorkerLane` | 5 | `dydo map` is refused with `agent_id` (a Claude Agent-tool child, a Codex `spawn_agent` child). It passes for a T3 `delegate_task` child (no `agent_id`, Claude and Codex) and for `agent_type` without `agent_id`. |
| R42 | `AllowedCommand_PassesInTheWorkerLane` | 15 | Every allowed word not in `GuardHookCallerTests`: `fix`, `gap-check`, `graph`, `validate`, `mode show`, `archive list`, `clean --all`, `survey`, `statechart` (bare, `install-skill`, `resume`), `help`, `version`, `-h`, `--version`. |
| R42, R43 | `TopLevelCommand_IsRefusedInTheWorkerLane_AndPassesAtTheTopLevel` | 4 | `adopt`, `map`, `completions`, `_complete` are refused in the lane and pass at the top level. The refusal names the word and prints both lists, equal to the spec's. |
| R43 | `EveryRegisteredCommand_SitsOnExactlyOneList` | 1 | The registry test. `DydoRootCommand`'s commands equal the spec's two lists, and each sits on exactly one of the lists the refusal prints. |
| R44 | `UnmatchedLine_PassesInTheWorkerLane` | 4 | A continued `git diff \` line ending in `dydo src`, `rg -n "dydo init"`, a commit message, and PowerShell's continued `Get-ChildItem`. |
| R44 | `WorkerLane_HoldsUnderEveryShellTool` | 18 | All six lanes: `dydo map` refused; `dydo validate` and `dydo merge 12 --match-head-commit … --match-base-commit …` pass, so `dydo merge` passes the merge-route check. |
| R44 | `PowerShellLine_IsReadAsPowerShellJoinsIt` | 4 | Backtick-LF and backtick-CRLF continuations; `./dydo.exe init` after `check;` refused; `./dydo.exe merge … --dry-run` after `check;` passes. |
| R45 | `ModeSet_StopsTheFirstTry_AndPassesTheRetry_OnEveryHost` | 6 | Each lane: the first try is refused with the spec's reminder words; the retry passes. |
| R45 | `ModeSetKey_IsTheFullCommand_WithWhitespaceRunsNormalized` | 1 | One sequence: `on`, `off`, `on; echo done` each warned; `dydo  mode\tset overnight   on`, `off`, `on; echo done` pass; `on` again is warned. |
| R45 | `ModeSet_ANoticeNudgeOnTheSameCommand_CannotDowngradeTheReminder` | 1 | A `notice` nudge on `dydo\s+mode\s+set` leaves the built-in reminder in force. |
| R46 | `ExecutingForm_MeetsTheReminderOnce` | 24 | `machine-mode.feature`'s 17 quoted, pathed and indirect forms, plus `echo $(…)`, an unbalanced quote (a line that cannot be read matches as its text does), and five PowerShell spellings. |
| R46 | `Mention_PassesUntouched` | 11 | The feature's five mentions, plus `dydo mode show`, a `grep` pattern, a quoted heredoc body, another project's `dotnet run`, and PowerShell's backtick-escaped commit message and block comment. |
| R46 | `CodexCall_IsReadInTheShellCodexRuns` | 1 | Codex `Bash` with a PowerShell-escaped quote: refused off Windows (bash reading), allowed on Windows. |
| R47 | `ModeSet_WithAHardBlock_NeitherArmsNorSpendsAnyWarn` | 6 | The carried-in row. A mode set joined to a hard block: off-limits (`cat .env`), a `block` nudge, or the worker refusal. Markers armed before or not. `permission_mode` `default`, `dontAsk`, `bypassPermissions` or `acceptEdits`. Three tries are refused with the block's text and no warning. Then the block is lifted: an armed reminder and configured warn pass, and unarmed ones stop. |
| R48 | `SubAgentModeSet_MeetsTheSameReminderAndRetry` | 3 | A sub-agent on Claude `Bash`, Codex `shell_command` and Codex `exec`. |
| R49 | `RawWorktreeRemoval_IsRefusedOnEveryTry_ForEveryCaller` | 67 | `-ff`, `-f -f`, quoted `git -C` with `-f`/`--force`, `git -c … -C "…"`. Recursive deletes (`rm -rf`, `-r`, `--recursive`, a trailing `-rf`, `Remove-Item -Recurse`, `ri -r`, `rd /s`) of a `worktrees` folder, one entry, T3's `<project>` and `<project>/<thread>`, bare, quoted, with spaces, and after `&&`. Each is refused twice at the top level and twice from a sub-agent, and the refusal holds the spec's `dydo archive worktree <path> (--dry-run first)` and "outside the tree". |
| R49 | `PlainWorktreeRemove_IsRefusedOnEveryTry_ForEveryCaller` | 3 | Plain removal outside a `worktrees` folder, and after a quoted `git -C` (bash and PowerShell). Each is refused twice for each caller, naming `dydo archive worktree <path>`. See finding F1. |
| R50 | `DeleteInsideATree_AndDydoCleanOrArchive_Pass_ForEveryCaller` | 45 | `dydo clean` (`--dry-run`, `--all`, a path), `dydo archive worktree … --dry-run`, `git worktree prune`, and deletes inside a tree (`bin`, `node_modules`, a quoted name with spaces, a file, a three-deep T3 path, `Remove-Item` inside). Each passes for both callers. |

Lanes per R49/R50 row: bash spellings on Claude `Bash`, Codex `shell_command`, `exec` and `argv`
(argv only where the line has no shell syntax); PowerShell spellings on Claude `PowerShell` and
Codex `shell_command`.

## The archive overlap (G4)

`ArchiveGuardTests` on `dyd-3322-archive-rebuild` refuses `git worktree remove` plain, `-f` and
`--force` once each, with `dydo archive` in the hint, on seven lanes. It also passes `dydo archive`
in the worker lane. L6 does not repeat those. It adds:

- the repeated force flag;
- the quoted `git -C` and `git -c … -C`;
- every recursive delete and the T3 depth;
- the retry, and the spec's wording of the refusal;
- the must-pass deletes inside a tree;
- `dydo clean` in both lanes.

## Traps ported and dropped

Only DYD-386 is a bug here, named as `trap:` in R47's Job. DYD-362 and DYD-424 are Features, so
their rows are spec coverage.

| Old row | Here |
|---|---|
| `GuardWorkerLaneTests.Worker_NotBaseDydoCommand_Allowed` (continued `git diff`, `rg`, commit message, PowerShell `Get-ChildItem` continuation) | Ported: `UnmatchedLine_*`. `find`/`echo` stay in DYD-1734. |
| `Worker_GateDydoCommand_Allowed`, `WorkerLaneClassificationTests` (the expectation table, every word) | Ported as `AllowedCommand_*`, `TopLevelCommand_*` and the boundary registry fact. The fact reads the lists from the refusal instead of the internal arrays. |
| `Worker_NonGateDydoCommand_IsRefused` | Ported: PowerShell continuations (LF, CRLF) and `./dydo.exe init`. Dropped: the token-scan variants (substitutions, quotes, case, Unicode spaces), DYD-1734's every-token rows. |
| `GuardWorkerLaneTests` universal layers and host memory (off-limits, protected, dangerous, memory in the lane) | Not this leaf: DYD-1734 (paths, host memory) and guard-shell. |
| `GuardWorkerLaneMergeTests` (DYD-424) | Ported: `dydo merge` with full SHAs on every lane, and PowerShell's `./dydo.exe merge … --dry-run`. |
| `GuardModeSetTests.ModeSet_MeetsTheReminderOnce` (68 forms) | Ported: the feature's table and 7 spellings. Dropped: the remaining wrappers (`env -S`, `timeout`, `xargs`, `Start-Process` variants, heredoc-fed shells, `-EncodedCommand`). Those are the dydo invocation scanner's reading, which guard-shell's corpus owns. |
| `GuardModeSetTests.Mention_PassesUntouched` (30) | Ported: 11. Dropped: escaped-quote commit variants, the scanner's again. |
| `ConfigNudgeOnTheSameCommand_CannotDowngradeIt` | Ported. |
| `EveryLane_MeetsTheReminderOnceThenPasses` | Ported: no `permission_mode` (every R45 lane sends none). Dropped: the other hook event (DYD-1734's answer form) and the CLI lane (DYD-3321). |
| `AnotherBlock_WinsOverTheReminder` | Folded into R47. |
| `CodexShellCall_IsReadWithTheShellCodexRuns` | Ported, with `SHELL` pinned. |
| `ModeSetWarn_KeysTheFullCommandAndNormalizesWhitespace` | Ported. Leading and trailing whitespace dropped: the spec names only runs. |
| `GuardWarnOrderTests.ModeSet_WithAHardBlock_NeitherArmsNorSpendsAnyWarn` (carried in) | Ported at the boundary. The old row armed markers through `GuardCommand.CheckWarnNudges` and read `MarkerDir`; this one arms and reads them through the guard. Three kinds of block, with `permission_mode`. |
| `ModeSet_WithAWarn_BlocksAndPassesTogether` | DYD-1734's `ModeSet_IsWarnedOncePerCommand` keeps it. |
| machine-mode.feature (modes rebuild cut): sub-agent retry, executing forms, mentions, opposite transitions | Ported: R48, R46, R45. |
| `GuardWorktreeRemovalTests` (DYD-362) | Ported, less `ArchiveGuardTests`' forms; see above. |
| `PathUtilsTests` "worktree root" (docs rebuild) | Dropped; see gap Q1. |

## Hermeticity

L6 adds one input to [the checklist](./dyd-1734-guard-hook-rebuild.md#the-hermeticity-checklist).
Off Windows, a Codex shell call runs in the user's shell, so it reads `SHELL`. The base leaves
`SHELL` uncontrolled, since no DYD-1734 row sends a Codex shell call. `GuardRoutesL6CaseBase` sets
`SHELL=/bin/bash` after the base's setup and restores it before the base's teardown.
`CodexCall_IsReadInTheShellCodexRuns` decides on it; plant M6 shows that. Every other input is the
base's. L7 or the base's owner may move `SHELL` into `HostIsolation`.

## Findings and gaps

- **F1 ([DYD-3493](https://linear.app/bodnar-balazs/issue/DYD-3493), Bug).** Bash §1 says every
  `git worktree remove` form's refusal says "from outside the tree … (`--dry-run` first)". Plain
  removal instead prints the destructive-git hint (`RunsDestructiveGit`). That hint names
  `dydo archive worktree <path>`, which the enforcement spec accepts as "an archive command hint".
  The specs disagree on the plain form's text. The plain row asserts only what both promise; the
  fix tightens it.
- **Q1 (for the coordinator).** The carried-in `PathUtilsTests` "worktree root" rows pinned
  `PathUtils.GetMainProjectRoot`. `OffLimitsService` uses it to match an absolute path against the
  main checkout's root when the guard runs inside `dydo/_system/.local/worktrees/<x>`. No spec in
  this area's sources, nor `guard-system-paths.md`, states that reading. The only spec line on that
  layout (`dydo-commands-core.md`, the lift) says such a worktree "is a checkout of its own", which
  points the other way. A row needs its expected value from the spec, so none was written. If the
  reading is kept, the path tiers' spec needs a sentence first, and its owner (DYD-1734's paths
  area) writes the row.
- **Shared bases, `ci.yml`.** Unchanged. L7 adds the three classes to `GUARD_CLASSES` if the
  Windows job should run them. No row has a platform skip, and the one row whose answer depends on
  the platform branches on it. The classes have not run on Windows: L7 or CI proves that.

## Hook refusals during the work

1. A `grep` whose pattern named the off-limits path was refused (off-limits). It was not retried;
   the question it asked was answered by a narrower `grep` that named no such path.
2. A probe chaining `cd` was refused (cd coaching, form only). It was not retried, because the
   failing test's own output gave the same refusal text.
3. A heredoc ending in `python3 -c` was refused (inline interpreter, form only), with a script file
   prescribed. The plant list and driver were then written once with the inspected file editor.
4. A command holding `$PWD` was refused (variable expansion, form only), with literal paths
   prescribed. It was rerun once with the literal path.

After 3 and 4, the driver's log, its restore check and `git status` showed only the intended
effects: the product files match `HEAD`.

## Plants

The method's step 6, scripted. The driver is kept out of the repository. For each plant it applies
one exact source edit, runs the three classes through `run_tests.py` under the 8G cap, records the
red methods and restores the file's bytes. It then checks that every planted file matches `HEAD`.
32 plants, and all are red for the reason given, as test failures with no build error.

The first M6 orphaned `IsPowerShell`, so IDE0051 failed the build. It was re-planted with the
member still referenced, and that run is the one shown. Worker-lane paths are planted separately
(W1-W3, M2, T10, T13).

| # | Plant | Red (failed cases) |
|---|---|---|
| W1 | no worker lane (`agent_id` never routes) | CallerKind, TopLevelCommand, EveryRegisteredCommand, HoldsUnderEveryShellTool, PowerShellLine, ModeSet_WithAHardBlock (18) |
| W2 | caller kind read from `agent_type` | CallerKind (1) |
| W3 | lane skipped for Codex calls | CallerKind, HoldsUnderEveryShellTool (5) |
| W4 | `archive` off the allowed list (on neither) | AllowedCommand, EveryRegisteredCommand, TopLevelCommand, DeleteInsideATree (10) |
| W5 | `map` on both lists | EveryRegisteredCommand, TopLevelCommand, CallerKind, HoldsUnderEveryShellTool (13) |
| W6 | `map` on neither list | EveryRegisteredCommand, TopLevelCommand (5) |
| W7 | refusal omits the top-level list | EveryRegisteredCommand, TopLevelCommand (5) |
| W8 | 3.3.0 pattern matches `dydo` after any blank | UnmatchedLine (2) |
| W9 | backtick-newline not joined | PowerShellLine (2) |
| W10 | merge-route check refuses `dydo merge` | HoldsUnderEveryShellTool, PowerShellLine (7) |
| M1 | no mode-set reminder | every R45-R48 method (42) |
| M2 | the lane skips the reminder | SubAgentModeSet (3) |
| M3 | key not whitespace-normalised | ModeSetKey (1) |
| M4 | key is the pattern alone | ModeSetKey (1) |
| M5 | warns before hard blocks (DYD-386) | ModeSet_WithAHardBlock and the R45/R46 rows (40) |
| M6 | Codex ignores the user's shell | CodexCall (1) |
| M7 | PowerShell tool read both ways | Mention (2) |
| M8 | a configured notice displaces the reminder | ANoticeNudge (1) |
| M9 | an unfinished line no longer fails closed | ExecutingForm (1) |
| T1 | `-f+` narrowed to `-f` | RawWorktreeRemoval (4) |
| T2 | quoted `git -C` value not read | RawWorktreeRemoval (7) |
| T3 | plain `worktree remove` allowed | PlainWorktreeRemove (3) |
| T4 | `--recursive` not recursive | RawWorktreeRemoval (4) |
| T5 | T3 depth one, not two | RawWorktreeRemoval (9) |
| T6 | T3 depth two or more (over-reach) | DeleteInsideATree (6) |
| T7 | double-quoted entry stops at a space | RawWorktreeRemoval (5) |
| T8 | single-quoted entry stops at a space | RawWorktreeRemoval (3) |
| T9 | a bare entry may hold `/` (over-reach) | DeleteInsideATree (10) |
| T10 | dangerous patterns skipped in the lane | RawWorktreeRemoval, PlainWorktreeRemove (70) |
| T11 | `-Recurse` not recursive | RawWorktreeRemoval (8) |
| T12 | `rd /s` not recursive | RawWorktreeRemoval (2) |
| T13 | `clean` off the allowed list | DeleteInsideATree, AllowedCommand, EveryRegisteredCommand, TopLevelCommand (18) |

Not planted: the retry half of "refused on every try". Every R49 case asserts the second try, but
no realistic single edit turns the dangerous patterns into a once-only warning. That is a
whole-route change, and M5's order plant covers the nearest bug.

## Counts and times

- Old area files read for traps: 5 at `1fed74fae`, 36 methods, plus the carried-in
  `GuardWarnOrderTests` row, `machine-mode.feature` and `PathUtilsTests`.
- New: 3 classes, 18 methods, 219 cases. All three classes ran in 12 s
  (`Passed: 219, Failed: 0, Skipped: 0`).
- Full suite on the final tree: `Passed: 4131, Skipped: 39 (none here), Failed: 0, Total: 4170`,
  6 m 15 s, exit 0.

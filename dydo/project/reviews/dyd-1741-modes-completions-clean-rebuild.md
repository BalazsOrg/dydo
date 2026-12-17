---
area: project
type: reference
---

# DYD-3324 - The modes, completions and clean tests, rebuilt from the spec

[DYD-3324](https://linear.app/bodnar-balazs/issue/DYD-3324), the modes, completions and clean
area of [DYD-1741](https://linear.app/bodnar-balazs/issue/DYD-1741), on base `7868e5111`. It
follows the method in [the guard-hook rebuild](./dyd-1734-guard-hook-rebuild.md). This record is
the author's; it claims no independent review.

## What ran

1. **Wipe.** `9ddd31656` deletes the eleven listed files: `ModeCommandTests`, `ModeStateTests`,
   `machine-mode.feature` with `MachineModeSteps`, `mode-store-failure.feature` with
   `ModeStoreFailureSteps`, `CompletionsCommandTests`, `CompletionProviderTests`,
   `ShellCompletionInstallerTests`, `CleanCommandTests` and `WorktreeProcessProbeTests`. No other
   feature used their step bindings. The trap pass read them at `7868e5111`.
2. **Boundary cases.** Ten files under `DynaDocs.Tests/Machine/` run `dydo mode`, `dydo
   completions`, `dydo _complete`, `dydo init` and `dydo clean` through the registered command line
   on a scratch machine. The bash completion script runs in bash, with `dydo` on `PATH` as the built
   CLI. Expected values come from the spec text. Messages the spec does not word are asserted by the
   path, field or reason they name.
3. **Tags.** Each method carries one `Job`: `contract:` cites the spec source, `trap:` names the
   bug. A method holding both says both.
4. **Red check.** A driver kept out of the repository applies each plant, runs the tests it names
   through `run_tests.py` under the gate lock and the 8G cap, and restores the bytes. The tables are
   in [the red-check record](./dyd-1741-modes-completions-clean-rebuild-plants.md).

## Hermetic fixtures

`MachineIsolation` runs before anything else in every case and restores every value on dispose
and on a failed setup. It allocates under `FixtureRoot`, which refuses a temp folder below a
`dydo.json`. It points `HOME` at scratch and clears every `XDG_*` base folder. That puts the
machine mode store (`~/.local/share/dydo/mode.json`), the shell profiles init writes and T3's
worktree root (`~/.t3/worktrees`) in scratch. It clears every `GIT_*`, points `GIT_CONFIG_GLOBAL`
at an empty scratch file, sets `GIT_CONFIG_NOSYSTEM`, and sets `SHELL` to no shell unless a case
picks one. Every clean repository pins `core.hooksPath` to an empty scratch folder. Mode cases
work in a scratch project, so a store that lands in the working directory stays in scratch
(DYD-3360, below).

Windows keeps local application data, the user profile and Documents in known folders no variable
moves. So on Windows the mode cases hand the command an explicit scratch store, and the PowerShell
profile rows hand the installer a scratch profile. No Windows CI job selects this area.

Proof, on `7f89e839a` and again on `e3457a792` after the base merge: a driver kept out of the repository built a hostile folder under
`/var/tmp/dyd3324-hostile/h1` and handed it to the test host through a `.runsettings` file:

- a `HOME` holding `.bashrc`, `.zshrc`, `.local/share/dydo/mode.json` set to `on`, and a
  `.gitconfig` with a keep-mine merge driver, `commit.gpgsign` and a `core.hooksPath` whose hooks
  write a marker and fail;
- an `XDG_DATA_HOME` with its own `on` store, and an `XDG_CONFIG_HOME` with the same git config;
- `GIT_CONFIG_GLOBAL` naming that config, `GIT_DIR` and `GIT_WORK_TREE` naming a foreign
  repository, `GIT_INDEX_FILE` at a sentinel path, and `SHELL=/bin/bash`.

The area passed 115 of 115, and 117 of 117 on `e3457a792`. A sha256 listing of the hostile folder before and after differed only
by `xdg/Reqnroll/userid`, Reqnroll's telemetry id written at assembly load, as the guard-hook and
docs records found. No hook marker appeared. The real `~/.local/share/dydo/mode.json`, `~/.bashrc`,
`~/.zshrc`, `~/.bash_profile` and `~/.profile` hashed the same before and after. With the `GIT_*`
and `XDG_*` clearing planted off (`HOME` still swapped, so the real home stayed out of reach), the
same run failed 86 of 115 and a mode set wrote the hostile `xdg-data/dydo/mode.json`.

## Behaviours and where they are tested

| Spec source | Behaviour | Method |
|---|---|---|
| dydo-commands-linear.md mode | show lists every flag; `overnight` defaults to `off` | `ModeTests.Show_OnAFreshMachine_ListsEveryFlagAtItsDefault` |
| dydo-commands-linear.md mode | one file per user and machine under local application data, read by every project; set prints every flag as show does | `Set_IsReadBackByEveryProjectOnTheMachine` |
| dydo-commands-linear.md mode | set refuses an unknown flag or value, exit 2, changing nothing | `Set_AnUnknownFlagOrValue_IsExitTwoAndChangesNothing` |
| dydo-commands-linear.md mode, DYD-351 | an agent's mode set meets the reminder, the retry passes, neither changes the mode; the setter's run does, read back by show | `AGuardedModeSet_WarnsThenPasses_AndOnlyTheSetterChangesTheMode` |
| dydo-commands-utilities.md completions | each documented shell's script completes `dydo` through `dydo _complete` | `CompletionsTests.Completions_EachShell_RegistersDydoAndCallsTheCompletionCommand` |
| dydo-commands-utilities.md Exit Codes | an unsupported shell is exit 2 with no script | `Completions_AnUnsupportedShell_IsExitTwoWithNoScript` |
| DR 015 | the bash script completes the static tree, commands then their documented values | `BashScript_CompletesTheWordUnderTheCursor` |
| DR 015, dydo-commands.md | completion offers the documented top-level commands | `CompletionCommand_OffersTheDocumentedTopLevelCommands` |
| dydo-commands-core.md init | init and `--join` append the completion line to the detected profile, after its bytes, once | `CompletionProfileTests.InitAndJoin_AppendTheCompletionLineToTheDetectedProfile_Once` |
| dydo-commands-core.md init | no detected shell, no profile written | `Init_WithNoShellItDetects_WritesNoProfile` |
| worktrees.md clean | naming none, or naming one with `--all`, is exit 2 | `CleanTargetTests.NoTargetOrBothTargetForms_IsAUsageError` |
| worktrees.md clean | named by path, relative path or branch; one line per worktree with the branch outcome | `ANamedWorktree_IsRemoved_WithOneLine` |
| worktrees.md clean | an unknown name is skipped, exit 2 | `AnUnknownWorktree_IsSkipped_ExitTwo` |
| worktrees.md Never touched | main checkout, current directory, locked, busy (Linux), under T3, unparsable `dydo.json` at HEAD or in the tree: skipped with the reason, branch kept, exit 2 | `AWorktreeItNeverTouches_IsSkippedWithItsReason_AndKeepsItsBranch`, `ADryRun_SkipsAWorktreeWhoseDydoJsonCannotBeParsed` |
| worktrees.md clean | `--all` removes what it may, skips exit 0 | `All_RemovesWhatItMay_SkipsTheRest_ExitZero` |
| worktrees.md Branches | deleted when origin's default reaches the tip or no changes are left (squash, rebase); `branch -d` or the verified `update-ref` | `CleanBranchTests.ABranchOriginHolds_IsDeleted`, `ASquashMergedBranch_InASha256Repository_IsDeleted` |
| worktrees.md Branches | kept with the reason: not merged, no origin, fetch failed, no default; judged against the default origin advertises now | `ABranchOriginLacks_IsKeptAtItsTip_WithTheReason` |
| worktrees.md Branches | when origin cannot answer: local `origin/HEAD`, then `origin/main`, then `origin/master` | `WhenOriginCannotAnswer_TheLocalStandInsDecideInOrder` |
| worktrees.md Uncommitted work, Restore | staged, unstaged, untracked and evidence archived with manifest and WARNING; the documented restore brings the tree back | `CleanArchiveTests.UncommittedWork_IsArchived_AndTheRestoreRecipeBringsItBack` |
| worktrees.md Uncommitted work | evidence for every dydo root; build output and other ignored files not archived, counted | `EvidenceUnderEveryDydoRoot_IsArchived_ButNotBuildOutput` |
| worktrees.md Retention, configuration.md clean | 90 days; oldest past the cap; same-run entries kept; dry run and `--archive` prune nothing; `--archive` lists; a cap that is no positive whole number stops the run | `CleanRetentionTests` (first five methods) |
| worktrees.md --dry-run, Busy worktrees | no busy check in a dry run, and the line says so | `ADryRun_RunsNoBusyCheck_AndSaysSo` |
| worktrees.md Submodules | a clean pushed submodule goes with the tree | `CleanSubmoduleTests.ATreeWithACleanPushedSubmodule_IsRemoved` |

The mode-set reminder in the same spec section is the guard's. `GuardModeSetTests`,
`GuardHookNudgeTests` carry its forms and lanes, outside this area. The setup rebuild (DYD-3323)
deleted `VerificationModeTests` and cut it here. Its behaviour is the guarded-set row below,
`AGuardedModeSet_WarnsThenPasses_AndOnlyTheSetterChangesTheMode`: through the registered
`dydo guard`, a Codex shell call's mode set meets the reminder and its retry passes. Neither changes
the store's bytes; only the setter's run does, and show reads it back, in both directions.

## Traps ported

| Trap | Old home | New method |
|---|---|---|
| DYD-644 a mode set the store refuses failed noisily | `mode-store-failure.feature`, `ModeCommandTests` | `ModeTests.Set_TheStoreRefuses_IsOneErrorNamingTheStoreAndItsCause` (a file where the folder belongs, a folder where the store belongs, a store linking to itself: each fails for root too) |
| A profile's bytes and encoding must survive | `ShellCompletionInstallerTests` | `PowerShellProfile_GetsTheLineAfterItsBytes_InItsEncoding`, and the UTF-8 rows of the init method |
| The old PowerShell line lacked `Out-String`; repaired in place | `ShellCompletionInstallerTests` | `PowerShellProfile_TheOldLine_IsRepairedInPlace` |
| A block the user changed was rewritten | `ShellCompletionInstallerTests` | `PowerShellProfile_ABlockTheUserChanged_IsLeftAlone` |
| DYD-362 main checkout, current directory, locked, busy; DYD-407 T3 | `CleanCommandTests` | `AWorktreeItNeverTouches_…`, `All_…` |
| DYD-363 unpushed work, work after a squash, a reverted squash | `CleanCommandTests` | `ABranchOriginLacks_IsKeptAtItsTip_WithTheReason` |
| DYD-363 a branch moved after the verdict | `CleanCommandTests` (through `DeleteMergedBranch`) | `ABranchThatMovesAfterItsVerdict_IsKeptAtItsNewTip`: a `reference-transaction` hook moves the branch while clean fetches |
| DYD-363 a keep-mine merge driver | `CleanCommandTests` (repository and environment rows, and a unit row on the scratch environment) | `AKeepMineMergeDriver_DoesNotHideAnUnmergedChange`: repository config, `GIT_CONFIG_COUNT`, `GIT_CONFIG_PARAMETERS`, `GIT_CONFIG_SYSTEM`, and every global location |
| An object store path holding `;` broke the squash check | `CleanCommandTests` | the `odd; pa:th` row of `ABranchOriginHolds_IsDeleted` (`:` splits on Linux) |
| DYD-376 a dry run wrote objects | `CleanCommandTests` | `ADryRun_WritesNoObject_MovesNoRef_AndFetchesNothing` |
| DYD-362 links followed when archiving or deleting | `CleanCommandTests` | `LinksInTheTree_AreRecordedNotFollowed_AndTheirTargetsSurvive` |
| DYD-362 a failed archive removed work; an archive folder behind a link | `CleanCommandTests` | `AnArchiveThatCannotBeWritten_RemovesNothing`, `AnArchiveFolderThatIsALink_IsNeitherWrittenPrunedNorListed` |
| DYD-362 a dry run removed, pruned or refreshed an index | `CleanCommandTests` | `ADryRun_SaysWhatItWouldDo_AndChangesNothing`, `CleanSubmoduleTests.ADryRun_LeavesTheIndexOfTheTreeAndItsSubmoduleUnchanged` |
| DYD-362 submodule work lost | `CleanCommandTests` | `ASubmoduleHoldingWork_KeepsTheTree_NamingTheSubmodule` (staged added) |
| DYD-362 a busy probe stranded a tree | `CleanCommandTests`, `WorktreeProcessProbeTests` | `ABusyProbeThatCannotMoveTheTreeBack_…`: the one seam kept, since a held folder exists only on Windows |

## Dropped

- `ModeStateTests` rows for a corrupt store and a set over one: the spec does not say what show
  prints for an unreadable store. DYD-889 owns that question.
- `ModeCommandTests.Set_WithoutAValue_IsAParseError`: no spec promise beyond the parser's.
- `CompletionsCommandTests.Complete_UnknownInput_OffersNothingAndExitsZero` and
  `CompletionProviderTests`: no spec source promises them; the documented commands have a row.
- `CleanCommandTests.PathLongerThan260Characters_IsRemoved`: a Windows path; on Linux `git worktree
  remove` takes it whatever dydo does, so no plant here can show the row's worth.
- `CleanCommandTests.Archive_ListsEntriesNewestFirst`: the spec promises a listing, not its order.
- `WorktreeProcessProbeTests` rename and `/proc` unit rows: the busy rows reach the same code.

## Out of area

| Deleted | What it tests | Goes to |
|---|---|---|
| `machine-mode.feature` reminder scenarios (quoted, pathed and indirect forms, mentions, opposite transitions, every host) | the guard's mode-set nudge | guard; `GuardModeSetTests` carries the forms, `ModeTests` the warn-then-pass with unchanged state |
| `machine-mode.feature` "A sub-agent's mode set meets the same reminder and retry" | the worker lane under the nudge | guard-routes; no surviving test sends it with `agent_id` |

## Found, not fixed

- [DYD-3360](https://linear.app/bodnar-balazs/issue/DYD-3360): with no `~/.local/share`, `dydo mode
  set` writes `./dydo/mode.json` in the working directory. .NET returns an empty local-data path
  when the folder is missing. The cases create the folder, as a normal machine has it; the row for
  the missing folder waits for the fix. The first run, before the cases pinned a scratch working
  directory, wrote that file under the runner's temporary worktree, which the runner deleted.
- [DYD-1523](https://linear.app/bodnar-balazs/issue/DYD-1523): completion offers `complete`, which
  is no command. The documented-commands row does not assert the reverse; that row waits for the fix.

## Open

- **The zsh and PowerShell scripts never run.** Neither shell is on this host, and installing one
  needs approval. Their rows read the registration and the `dydo _complete` call, so a plant on the
  word position stays green (C09, C10). Running them needs a runner with zsh and pwsh.
- **Windows paths.** The busy rename probe, the long-path removal and the Windows profile and
  store locations run only on Windows. No Windows job selects this area, and CI runs only for pull
  requests and `feature/**` pushes. The stranded-probe row reaches the probe through its seam.

## Counts and times

Same runner, `run_tests.py -- --filter <area>`, under the gate lock and the 8G cap, this host,
2026-12-17.

| | Methods | Rows | Test duration | Wall |
|---|---|---|---|---|
| Old area at `7868e5111` | 9 classes, 2 features | 152 passed | 8 s | 24 s |
| New area on `7f89e839a` | 42 | 115 passed | 8 s | 21 s |
| New area on `e3457a792`, with the ported guarded-set row | 43 | 117 passed | 11 s | 27 s, beside a full-suite run |

The old area's 152 rows were mostly unit rows of the provider, the installer and the probe. The
new area drives the command line, and its clean rows build real repositories, so the test time
holds level with a third fewer rows. The full suite on `7f89e839a`: 4720 passed, 39 skipped,
0 failed, 4 m 39 s, exit 0. On `e3457a792`, after the base merge, which brought the setup rebuild:
4685 passed, 39 skipped, 0 failed, 5 m 11 s, exit 0.

---
area: project
type: reference
---

# DYD-3322 - Archive rebuild, part 3

Part 3 of [the archive rebuild record](./dyd-1741-archive-rebuild.md),
[DYD-3394](https://linear.app/bodnar-balazs/issue/DYD-3394): restore, list and the 30-day retention,
including part 1's surviving traversal plant. It continues on `dyd-3322-archive-rebuild` from
part 2's head `fdba8322d`. Merge `a66015158` first brought in the feature tip `ae39b3ccc`. The merge
changed no archive code, no archive spec, and no fixture this area uses.

## Behaviours this part rows

From the main record's list: B16 (shared by linked worktrees), B29–B32, B34–B37, and B39 (the
listing). B33 (`restore --remote`) needs a remote, so it stays with part 4.

## Where the clock enters

`dydo archive` reads the time only through its dependencies' `Now`, and the root command sets that
to the system clock. Three ways in were weighed:

- **The OS clock.** Faking it needs a new tool (libfaketime) or root. The brief sends new tools to
  Balázs.
- **The manifest's timestamps, edited on disk.** That would test a forged entry instead of dydo's own
  reading of the clock. The manifest is also validated when it is loaded.
- **The command's dependency seam**, `ArchiveCommand.Create(directory, dependencies, output)`, with
  `Now` set. This is the one used.

Only the runs whose time decides a row use the seam (`ArchiveAtAsync`): an entry created in the past,
and the two runs that probe the exact expiry. Every list, restore, help, dry-run and real purging
run is the root command at the real time, as a user meets it. Part 2 already used the same seam for
its checkpoint rows.

## Rows

`DynaDocs.Tests/Integration/Archive/`, two new classes:

- **`ArchiveRestoreTests`** (B16, B29–B32, B34):
  - An existing branch, an existing folder at the path, or a conflicting recovery ref refuses the
    restore. The thing that exists is left as it was, and the archive stays.
  - Every captured tip comes back under `refs/dydo-restored/<id>/<tip-id>`, after the source's
    garbage is collected: the branch tip, and a tip only its reflog held, from an amend. The list
    names each recovery ref. A second restore accepts its own identical refs.
  - `--branch renamed` creates only `renamed`.
  - A detached worktree comes back detached at its saved HEAD, or attached when `--branch` names a
    branch.
  - `--path` rebuilds the worktree in a new place, with the original path left absent.
  - An archive made from one linked worktree is listed and restored from another.
- **`ArchiveRetentionTests`** (B35–B37, B39):
  - **UTC and 30 days.** Created at 23:30 −05:00, the list shows the creation and the expiry 30
    calendar days later, both at offset zero.
  - **Purging.** List, help, dry-run, a refused run and a restore, all at the real time long past
    expiry, purge nothing. A seam run exactly at expiry keeps the entry; one tick later it purges.
  - **Malformed and incomplete entries.** An incomplete entry left by a refused proof, and an entry
    whose manifest is not JSON, both survive a purging run, which names the malformed one.
  - **Linked containers.** With a linked archive root, or a linked entry, `list` and `restore` exit
    2. A purging run stops at a linked root, but keeps and names a linked entry and goes on.
    Nothing behind either link changes.
  - **Damaged payloads.** A bundle with a flipped byte, or an empty one, fails the restore before
    any ref.
  - **Trap, the old `MalformedManifestFields` rows:** a manifest file path of `../escaped.txt`
    fails the restore. No file is written outside, and no ref or worktree is created.

The clock is set in a row's own seam call, never process-wide.

## Traps

From `107394cea`:

- `SafeDeleteBoundaryTests`:
  - `RestorePathCollision` becomes the existing-path row.
  - `LinkedIncompleteEntry` becomes the linked-entry row.
  - `MalformedManifestFields` becomes the climbing-path row. Its other inputs (null files or tips,
    an invalid local OID, a zero primary OID) are not ported: each is a load-time validation that no
    user input reaches.
  - `ExplicitRemoteRestore` is part 4's.
- `SafeDeleteInputsTests.ChangedRestoreInputs_…` is ported in a follow-up commit; see below.
- `UnsupportedInputManifest` and `LegacyBranchArchive_RemainsReadable` test manifest versions. The
  spec promises a versioned manifest but no compatibility, so they are not carried.

## Findings

1. A linked entry does not stop a purging run. That run keeps the entry and names it, as B37's
   "malformed/incomplete entries are retained with diagnostics" reads. Only a linked root stops the
   run.

## The follow-up commit

`7effa0474` does two things:

- It ports `SafeDeleteInputsTests.ChangedRestoreInputs_…` (DYD-1133) as
  `ChangedRepositoryExclude_RefusesTheRestore_BeforeAnyRef`. A repository exclude changed after the
  archive refuses the restore before any ref, and the changed bytes stay.
- It fixes the conflicting-recovery-ref row. That row had pointed `tip-0000` at `main`, but a new
  branch's reflog also holds `main` as a tip. Whenever `tip-0000` was that tip, the ref was identical
  and accepted, and the row failed once in a whole-area run. It now uses a fresh commit that no tip
  can be.

## Red check

The driver is part 2's mechanism.

- The S and T plants and P08b ran fresh on `09004c838` (`r4`). The follow-up commit then changed
  two rows of `ArchiveRestoreTests`, so S03 ran again on `7effa0474` (`r4b`), and the row below is
  that run.
- U01a and U01b are the new trap's plants, run on `7effa0474` (`r4b`).
- Each survivor was traced with a transcript of the refusal it met, in a pass not cited here. A
  temporary hook in the test base wrote the transcript; it was removed before any cited run.

| Plant | Planted in | Tests | Result | First failure |
|---|---|---|---|---|
| S01-branch-overwritten | SafeDeleteService.cs | ExistingTarget… | RED 1/3 | Assert.Equal() Failure: Strings differ |
| S02-path-overwritten | SafeDeleteService.cs | ExistingTarget… | RED 2/3 | Assert.Equal() Failure: Strings differ |
| S04-identical-recovery-ref-refused | SafeDeleteService.cs | EveryCapturedTip… | RED 1/1 | Expected success but got exit code 2. |
| S05-only-the-primary-tip-restored | SafeDeleteService.cs | EveryCapturedTip… | RED 1/1 | Assert.Contains() Failure: Item not found in collection |
| S06-branch-option-ignored | SafeDeleteService.cs | BranchOption_RenamesOnlyThePrimaryBranch | RED 1/1 | Assert.Equal() Failure: Strings differ |
| S07-detached-worktree-attached | SafeDeleteService.cs | DetachedWorktree_StaysDetached_UnlessBranchAttachesIt | RED 1/2 | Assert.Equal() Failure: Strings differ |
| S08-path-option-ignored | SafeDeleteService.cs | PathOption_RebuildsTheWorktreeElsewhere | RED 1/1 | System.IO.DirectoryNotFoundException : Could not find a part of the pa |
| S09-restore-deletes-the-archive | SafeDeleteService.cs | EveryCapturedTip…, ArchiveListRestore_ExitZero_AndTheIdentityLeadsBack | RED 3/3 | Expected success but got exit code 2. |
| S10-archive-per-worktree | SafeDeleteRepository.cs | ArchiveMadeInALinkedWorktree_IsListedAndRestoredFromAnother | RED 1/1 | Assert.Single() Failure: The collection was empty |
| T01-expiry-29-days | SafeDeleteService.cs | Entry_ExpiresThirtyCalendarDaysAfterItsUtcCreation, OnlyARealArchiveRun_PurgesAnEntry_AndOnlyStrictlyPastItsExpiry | RED 2/2 | Expected success but got exit code 2. |
| T02-local-time-kept | SafeDeleteService.cs | Entry_ExpiresThirtyCalendarDaysAfterItsUtcCreation | RED 1/1 | Expected success but got exit code 2. |
| T03-purge-at-expiry | SafeDeleteStore.cs | OnlyARealArchiveRun_PurgesAnEntry_AndOnlyStrictlyPastItsExpiry | RED 1/1 | Assert.Contains() Failure: Item not found in collection |
| T04-list-purges | SafeDeleteService.cs | OnlyARealArchiveRun_PurgesAnEntry_AndOnlyStrictlyPastItsExpiry | RED 1/1 | Expected success but got exit code 2. |
| T05-dry-run-purges | SafeDeleteService.cs | OnlyARealArchiveRun_PurgesAnEntry_AndOnlyStrictlyPastItsExpiry | RED 1/1 | Expected success but got exit code 2. |
| T06-restore-purges | SafeDeleteService.cs | OnlyARealArchiveRun_PurgesAnEntry_AndOnlyStrictlyPastItsExpiry | RED 1/1 | Expected success but got exit code 2. |
| T07-refused-run-purges | SafeDeleteService.cs | OnlyARealArchiveRun_PurgesAnEntry_AndOnlyStrictlyPastItsExpiry | RED 1/1 | Expected success but got exit code 2. |
| T08-malformed-entry-purged | SafeDeleteStore.cs | MalformedAndIncompleteEntries_SurviveAPurgingRun | RED 1/1 | the malformed entry was purged |
| T09-incomplete-entry-purged | SafeDeleteStore.cs | MalformedAndIncompleteEntries_SurviveAPurgingRun | RED 1/1 | the incomplete entry was purged |
| T10-leaf-links-followed | SafeDeletePaths.cs | LinkedContainer… | GREEN 0/2 |  |
| T11-restore-skips-the-payload-check | SafeDeleteService.cs | DamagedBundle_FailsTheRestore_BeforeAnyRef | GREEN 0/2 |  |
| T12-manifest-paths-may-climb | SafeDeletePaths.cs | ManifestPathClimbingOutOfTheWorktree_FailsTheRestore | GREEN 0/1 |  |
| P08b-restore-id-traversal-every-layer | SafeDeleteTip.cs, SafeDeletePaths.cs, SafeDeleteStore.cs | ToolErrors_ExitTwoAndChangeNothing | GREEN 0/7 |  |
| S03-conflicting-recovery-ref-accepted | SafeDeleteService.cs | ExistingTarget… | RED 1/3 | Assert.Equal() Failure: Values differ |
| U01a-restore-inputs-unchecked-before-refs | SafeDeleteService.cs | ChangedRepositoryExclude_RefusesTheRestore_BeforeAnyRef | GREEN 0/1 |  |
| U01b-restore-inputs-unchecked-everywhere | SafeDeleteService.cs | ChangedRepositoryExclude_RefusesTheRestore_BeforeAnyRef | RED 1/1 | Assert.Equal() Failure: Strings differ |

20 red, 5 green. Each green row's promise held through a check the plant left in place:

- **T10** starts `NoLinks` one folder up, so it no longer checks the leaf. A deeper `NoLinks`, on a
  path whose parent is the link, still refuses: "Linked path is unsafe".
- **T11** skips restore's payload verification. A second integrity check still refuses:
  "Corrupt archive payload: commits.bundle".
- **T12** lets a manifest path climb in `SafeDeletePaths.Child`. The file list's own parent check
  still refuses: "Archive file has an unsafe parent".
- **P08b** is part 1's traversal plant with its fourth layer, the recovery ref built from the id,
  planted too. A fifth layer still refuses: "Invalid bundle ref mapping", because the bundle's refs
  carry the real id. The promise has held through five layers. No input reaches past them, so no
  row is added.
- **U01a** is masked by the same check made again after the load; **U01b** plants both and is red.

## Hostile runs

Part 1's driver and its five environments ran the whole area, 400 rows, on `7effa0474` with this
record uncommitted:

| Run | Area | Hostile folder after |
|---|---|---|
| Ha | 400 passed | Reqnroll's `xdg/Reqnroll/userid` only; no marker |
| Hb | 400 passed | unchanged |
| Hc | 124 fail at setup ("the fixture folder … holds ':'"), 276 guard rows pass | unchanged; temp folder empty |
| Hd | 124 fail at setup ("… sits under a /.t3/worktrees/ folder"), 276 guard rows pass | unchanged; temp folder empty |
| He | 400 passed | Reqnroll's `userid` only; no marker |

Each of the 248 Hc and Hd failures is the setup refusal.

## Refusals

None in this part.

## Counts and times

| | Methods | Rows | Test duration |
|---|---|---|---|
| Part 2, `a148a15aa` | 29 in 6 classes | 382 | 24 s |
| Part 3, `7effa0474` | 42 in 8 classes | 400 (18 new: 10 restore, 8 retention) | 34 s |

The full suite ran once, on `7effa0474` plus this record's uncommitted text (no code differs). It
used plain `run_tests.py` under the gate lock and the 8G cap: `Passed! - Failed: 0, Passed: 4841,
Skipped: 39, Total: 4880, Duration: 6 m 28 s`, exit 0. This tree includes the feature tip merged
at `a66015158`, so its count is not comparable with part 2's.

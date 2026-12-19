---
area: project
type: reference
---

# DYD-3322 archive rebuild: round 1 fix

[DYD-3549](https://linear.app/bodnar-balazs/issue/DYD-3549) closes blockers 1 to 7 of the
[DYD-3530](https://linear.app/bodnar-balazs/issue/DYD-3530) round 1 verdict on
<https://github.com/BalazsOrg/dydo/pull/499> at `d85c9a831`.
[DYD-3550](https://linear.app/bodnar-balazs/issue/DYD-3550) adds the hosted .NET static gate's
finding. Blocker 8, the shared workflow's changed-file gate, waits on
[DYD-3535](https://linear.app/bodnar-balazs/issue/DYD-3535). This fix edits no workflow and no
Windows selector. Only test code and records change; no production file differs from the base.

## What changed, by blocker

| Blocker | Verified against source | Change | Rows |
|---|---|---|---|
| 1 Fixture push could leave the sandbox | Product git (`GitRunner`) strips `GIT_*` and starts `git` from PATH; the system config was read by the case's git and dydo's | The case's one PATH folder holds a `git` that runs the machine's git with `GIT_CONFIG_NOSYSTEM` and `GIT_ATTR_NOSYSTEM`. Setup fails closed unless every config source git reads, for the case's git and dydo's, is a file inside the case. `GitHubRemote` refuses before its first push unless the fetch and push URLs still mean the case's own address. A failed setup restores the case's environment, and a host made inside a case links the machine's git, not the case's wrapper | `SystemUrlRewrite_ReachesNoGitTheCaseStarts`, `EveryGitConfigSource_IsInsideTheCase`, `RewrittenGitHubRemote_IsRefusedBeforeAnyPush` |
| 2 Recovery omitted sources of unique work | `SafeDeleteHistory.Capture` reads `refs/worktree`, `refs/bisect`, `refs/rewritten` and `logs/HEAD`; no row made a tip unique to them | Each row makes its versions unique to one source, proves the source repository lost them after the archive and a garbage collection, then restores them. The stash row now drops the stash, so only resolve-undo holds the stashed version | `ArchiveRecoveryTests` (3), `DivergedRemoteAndReflogOnlyWork_AllComeBack`, the changed `ResolvedStashConflict_…` |
| 3 A late file did not prove the final checks | `Restore` re-checks inputs after `before-restore`; `Recheck` checks history, inputs, files and status, and the index separately | Shared exclude or attributes changed at `before-copy`, `before-proof`, `before-delete`, `before-worktree-delete` and `before-restore`, with the status unchanged; a reconstruction that differs; the archive's bytes damaged after verification; the index alone and the per-worktree history alone; a worktree that becomes busy; a branch checked out before its deletion; a competing archive or restore while another holds the store | `ArchiveLateInputTests` (18) |
| 4 Reserve and dry run were not measured | `CheckSpace` takes the larger floor; it runs before the fetch and right after it | The `Space` seam isolates each floor: a dry run reads the run's own estimates, then a real run sits exactly at the floor and one byte under it, and the refusal prints the numbers. Invalid settings refuse before archiving. A shortfall at the pre-fetch or post-fetch check alone refuses. The remote dry run says it is a lower bound | `ArchiveSpaceTests` (10), `ArchiveSpaceRemoteTests` (3) |
| 5 Remote rechecks lost race inputs | `ValidateRef` treats an initially absent ref and the run's own deletion under different conditions; metadata is read again at each check's end | After the run's own remote deletion, a worktree file or the local ref changes alone, the last local step of a worktree run included. For an initially absent ref, GitHub alone shows the ref, or a fork appears only on a check's second metadata read | `ArchiveRemoteRaceTests` (10) |
| 6 A folder name did not prove recovery | The refusal report and `list` print the delete outcome, completeness and each tip's mapping | After a stop that follows the remote deletion: the report names what remains, `list` shows the entry's progress and the lost tip's bundle and recovery refs, and the retained entry restores the remote's lost commit. An unpublished entry is listed as incomplete | `ArchivePartialDeletionTests` (3) |
| 7 Damaged entries and red checks | `SafeDeleteStore.Load` and `SafeDeleteFiles.ValidateGitInputs` validate the manifest | Real archives made 40 days ago, one manifest field damaged: the old trap's fields and the old input-manifest damage. The restore refuses before any ref, and the next purging run keeps the entry and names it | `ArchiveMalformedEntryTests` (11) |
| Static gate (DYD-3550) | The GateMetrics producer, the gate's own measurement, on the test project at the candidate | `GitHubCaseBase.Pull` had 8 parameters against a limit of 7. Each side's repository is now one `Repo` value; 6 parameters | every row that builds a PR |

## Plants

Each plant was applied to the working tree, the named classes ran through `run_tests.py` under
`/var/tmp/dydo-gate-lock.sh` and the 8G cap, and the bytes were restored. Every product file was
compared with HEAD, and every planted file with its recorded SHA-256, after each batch. Plants in
one batch touch disjoint rows. B1 ran alone, because it stops every case.

| Plant | File | Rows that went red | Result |
|---|---|---|---|
| A1 per-worktree refs not captured | SafeDeleteHistory.cs | recovery of per-worktree refs; a new per-worktree ref before deletion | RED |
| A2 restore skips the late input check | SafeDeleteService.cs | a common input changed during the restore (2) | RED |
| A3 no space check after the fetch | SafeDeleteService.cs | a shortfall after the fetch | RED |
| A4 the percentage floor dropped | SafeDeleteService.cs | the default 10% floor; a configured percentage floor | RED |
| A5 no partial-deletion report | SafeDeleteService.cs | stop after the remote deletion (2); a local change after the remote deletion (4) | RED |
| A6 an initially absent ref may appear on GitHub | SafeDeleteGitHub.cs | GitHub alone shows the ref (2); the existing listing row "GitHub shows the ref" | RED |
| B1 the case's git reads the system config | ArchiveHost.cs (fixture) | all 37 fixture rows fail at setup: "reads config from outside the case: file:/etc/gitconfig" | RED |
| B2 no URL check before the first push | ArchiveCaseBase.cs (fixture) | a rewritten GitHub remote | RED |
| B3 list omits completeness and outcome | SafeDeleteStore.cs | stop after the remote deletion (2) | RED |
| B4 the worktree HEAD reflog not captured | SafeDeleteHistory.cs | recovery of per-worktree refs and the HEAD reflog | RED |
| B5 no metadata reread at a check's end | SafeDeleteGitHub.cs | a fork on the second metadata read (4); the existing fork-during-listings rows (2) | RED |
| B6 zero primary OID accepted (one layer) | SafeDeleteStore.cs | none: the tip mapping and the branch mapping still refuse | GREEN |
| B6 with both later layers | SafeDeleteStore.cs | a zero primary OID | RED |
| T10 every `NoLinks` layer | SafeDeletePaths.cs | a linked root; a linked entry | RED |
| T11 restore verification and the payload hash both skipped | SafeDeleteService.cs, SafeDeleteStore.cs | none: git's own bundle import still refuses before any ref | GREEN |
| T12 climbing paths and the parent check both allowed | SafeDeletePaths.cs, SafeDeleteFiles.cs | none: a further layer still refuses; not identified | GREEN |

The first A batch did not build: removing `CaptureWorktreeRefs`'s call left it unused, which the
analyzers refuse (IDE0051). A1 was planted again as a condition that is never true.

Not planted: unmerged stages, resolve-undo and the stash (the index capture), the diverged remote
journey, the reconstruction that differs, the archive's bytes damaged after verification, the busy
and checked-out targets, the competing operation, the invalid settings, the dry runs and the input
manifest rows. Each of those rows passes against the base product and states its promise in its
assertions; their red check is unrun.

## Findings while fixing

- A change to a worktree's HEAD also changes the HEAD bytes the history check compares, so the
  registered-worktree check after it cannot be reached alone. No row claims it.
- The B1 plant showed that a case failing in `InitializeAsync` left its PATH to the next case, and
  that a host made inside a case linked the case's wrapper as the machine's git. Both are fixed
  above; with B1 planted, every case now fails closed at setup and none recurses.
- No product bug. The two spec-silent observations and DYD-3407 stand as the verdict ruled.

## Counts and evidence

| | Rows | Duration |
|---|---|---|
| Area before, `d85c9a831` | 527 | 1 m 57 s (part 4b) |
| Area after this fix | 589 | about 3 m |

The full suite, the area's final run, and GateMetrics on the final tree are on DYD-3549.

## Unrun

- The canonical `gap_check.py gate static` and its toolchain install, held on Balázs. The
  GateMetrics producer ran directly; the analyzer half of the gate did not.
- Blocker 8 and hosted CI, waiting on DYD-3535.
- Windows: no Windows plants or rows (16 Dec ruling).
- The hostile runs Ha to He were not repeated for the new rows.

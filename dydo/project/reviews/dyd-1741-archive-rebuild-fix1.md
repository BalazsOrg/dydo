---
area: project
type: reference
---

# DYD-3322 archive rebuild repairs

[DYD-3549](https://linear.app/bodnar-balazs/issue/DYD-3549) covers findings 1 to 7 of the
[DYD-3530](https://linear.app/bodnar-balazs/issue/DYD-3530) round 1 verdict on
<https://github.com/BalazsOrg/dydo/pull/499> at `d85c9a831`.
[DYD-3550](https://linear.app/bodnar-balazs/issue/DYD-3550) tracks the Linux static gate.
The local measurement found a parameter violation. The hosted failure retained no diagnostic
establishing a sole cause. Blocker 8 still requires the shared workflow change under
[DYD-3551](https://linear.app/bodnar-balazs/issue/DYD-3551) and coordinated selection refresh.
The repairs change archive tests and records only.

## Round 2

The [second review](https://linear.app/bodnar-balazs/issue/DYD-3591#comment-8926a5bb-d8fe-4bb5-9e90-d89ff150ecc0)
found four gaps at `36c5b9ce8`. [DYD-3599](https://linear.app/bodnar-balazs/issue/DYD-3599)
holds the revision, commands and receipts for fresh review.

1. The final worktree check sees a root mode change alone or a repeated branch log line.
   The same log change after worktree removal tests the final branch check with its OID unchanged.
   Damage to a shared input, an empty bundle or an index pack missing resolve-undo objects must
   prevent publication. Damage after verification must leave the published entry. An inconsistent
   undo listing must leave refs and worktrees untouched on restore. A second checkout in the same
   repository tries an independent branch archive or a restore under another name while the first
   holds the store. The same operation must succeed after release.
2. Refusals must print both reserve settings even when one loses the maximum. Setting
   `reserveBytes` to `null` must fail before allocation. The remote shortfall depends on
   whether the object has arrived. The command-line
   dry run already covers the lower bound and absence of a fetch, so the duplicate row was retired.
3. B37 in the [behaviour list](./dyd-1741-archive-rebuild.md) covers corrupt and empty bundles and
   traversal. The rows check repository state, refusal and retention past expiry with a diagnostic.
   The four old malformed-field inputs belong to `ArchiveMalformedEntryTests`.
4. The two setup-only fixture proofs remain in `36c5b9ce8` under DR 067. The wrapper, config-origin
   checks, destination checks and rewritten-push refusal remain in force.

The first focused run passed 23 cases. All 14 temporary test controls failed as expected.

| Fixture change | Assertion that caught it | Cases |
|---|---|---|
| Create `topic` at `main` after exit 2 for the corrupt bundle, empty bundle, traversal and undo mismatch | Repository state gained `refs/heads/topic` | 4 |
| Remove the losing setting from captured output | Missing byte or percentage field, including zero | 4 |
| Damage the input, bundle or index pack after publication instead of before proof | Published entry count exceeded zero | 3 |
| Append the log line before capture | Local tip absent after deletion | 2 |
| Leave the root mode unchanged | Snapshot lost the worktree and branch | 1 |

The test sources were restored and their Git blob IDs checked. These controls demonstrate what
the assertions catch. No production fault was planted. The DR 067 product red checks remain
unproved for the new paths.

## Round 1 changes at `648fc772e` and `36c5b9ce8`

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
| B1 the case's git reads the system config | ArchiveHost.cs (fixture) | all 37 fixture rows failed before the test bodies ran | SETUP |
| B2 no URL check before the first push | ArchiveCaseBase.cs (fixture) | a rewritten GitHub remote | RED |
| B3 list omits completeness and outcome | SafeDeleteStore.cs | stop after the remote deletion (2) | RED |
| B4 the worktree HEAD reflog not captured | SafeDeleteHistory.cs | recovery of per-worktree refs and the HEAD reflog | RED |
| B5 no metadata reread at a check's end | SafeDeleteGitHub.cs | a fork on the second metadata read (4); the existing fork-during-listings rows (2) | RED |
| B6 zero primary OID accepted (one layer) | SafeDeleteStore.cs | none: the tip mapping and the branch mapping still refuse | GREEN |
| B6 with both later layers | SafeDeleteStore.cs | a zero primary OID | RED |
| T10 every `NoLinks` layer | SafeDeletePaths.cs | a linked root; a linked entry | RED |
| T11 restore verification and the payload hash both skipped | SafeDeleteService.cs, SafeDeleteStore.cs | none: `CheckRequired` refuses the empty bundle, and `Import`'s `git bundle verify` and `unbundle` refuse the corrupt one | GREEN |
| T12 climbing paths and the parent check both allowed | SafeDeletePaths.cs, SafeDeleteFiles.cs | none: `CheckRequired`'s file-payload mapping refuses: "Unverified file payload" | GREEN |

The first A batch did not build: removing `CaptureWorktreeRefs`'s call left it unused, which the
analyzers refuse (IDE0051). A1 was planted again as a condition that is never true. A build
failure is not counted as red.

### Additional round 1 plants

The table lists the intended targets of D through G. Collateral failures are excluded.
D-D1 showed failures only for the three post-verification cases. D-D5 exercised contention in one checkout.

| Plant | File | Target rows that went red | Result |
|---|---|---|---|
| D-R2 resolve-undo objects left out of the index pack | SafeDeleteHistory.cs | resolve-undo versions; the resolved stash conflict | RED |
| D-R4 the same-name remote tip not captured | SafeDeleteHistory.cs | diverged remote and reflog-only work; stop after the remote deletion (2) | RED |
| D-D1 no payload reload before deletion | SafeDeleteService.cs | archive bytes damaged before deletion: git inputs, files, bundle | RED |
| D-D2 no reconstruction check | SafeDeleteService.cs | a reconstruction that differs | RED |
| D-D3 no index hash check | SafeDeleteService.cs | the index version alone | RED |
| D-D5 the store lock shared | SafeDeleteStore.cs | a competing archive; a competing restore | RED |
| D-D6 a busy worktree not refused | SafeDeleteRepository.cs | a worktree that becomes busy | RED |
| D-L1 no input check in `Recheck` | SafeDeleteService.cs | a common input changed at `before-proof`, `before-delete`, `before-worktree-delete` (2) | RED |
| D-T12c `..` allowed, containment kept | SafeDeletePaths.cs | traversal still refused, message changed | MESSAGE ONLY |
| D-P1 incomplete entries not listed | SafeDeleteService.cs | an unpublished entry | RED |
| D-D4 the local step's eligibility and checkout check | SafeDeleteService.cs | none: `Recheck`'s own eligibility refuses "checked out elsewhere" | GREEN |
| E-R1 index stages left out of the index pack | SafeDeleteHistory.cs | unmerged stages unique to the index | RED |
| E-T11c no payload hash on load | SafeDeleteStore.cs | both restores still refused, message changed | MESSAGE ONLY |
| E-S1 the byte floor dropped | SafeDeleteService.cs | the default 5 GiB floor; a configured byte floor | RED |
| E-S2 settings not validated | SafeDeleteService.cs | a 100.5% and a −0.1% reserve | RED |
| E-S3 the dry run's sum and lower bound misreported | SafeDeleteService.cs | dry run, branch and worktree; the remote dry run | RED |
| E-S4 no space check before the fetch | SafeDeleteService.cs | a shortfall before the fetch | RED |
| E-X1 no recheck before the worktree's removal | SafeDeleteService.cs | a worktree file or topic moved after the remote deletion (2) | RED |
| E-X2 no recheck, reflog check or old value at the local delete | SafeDeleteService.cs | topic moved before the local delete, branch and worktree runs (2) | RED |
| E-M1 null `files` and `tips` accepted | SafeDeleteStore.cs | null files; null tips (exit 1, not 2) | RED |
| E-M2 the original tip and primary mapping unchecked | SafeDeleteStore.cs | an invalid local OID | RED |
| E-M3a the input version and set unchecked | SafeDeleteFiles.cs | a missing input; an input outside; no inputs; a version before inputs | RED |
| E-M3b input hashes unchecked | SafeDeleteFiles.cs | a missing payload hash; an input hash that differs | RED |
| F-D4x D-D4 with `Recheck`'s eligibility | SafeDeleteService.cs | a branch checked out before its deletion | RED |
| F-L1b the copy, copied, recheck and manifest input checks | SafeDeleteFiles.cs, SafeDeleteService.cs | a common input changed at `before-copy` | RED |
| F-M3c the load version and input version checks | SafeDeleteStore.cs, SafeDeleteFiles.cs | a future version | RED |
| G the strict settings parser lenient | ConfigService.cs | a `1.5` and a string reserve | RED |

B6 single (the primary OID check alone) is GREEN; B6 with the tip mapping and the branch mapping is
RED. They are separate plants and separate results.

T11 and T12 traced. A damaged bundle meets, in order: the payload hash on load (`SafeDeleteStore`),
`CheckRequired` for an empty payload, restore's independent proof, and `Import`'s
`git bundle verify` and `unbundle`, before any ref. Git cannot import a corrupt pack, so no safe plant
removes the last layer. A climbing path meets `Child`'s `..` check, `Child`'s containment, the file
list's parent check and `CheckRequired`'s payload mapping. E-T11c and D-T12c failed on wording
before the state assertions ran. Neither established a safety failure.

The B1 setup failure preceded both `SystemUrlRewrite_…` and `EveryGitConfigSource_…`.
Product Git strips the injected system config variable. Neither body has a demonstrated red.
H was refused and remains stopped. The writer restored the partial edit and checked its hash.

The checked-out row cannot reach `SafeDeleteService.cs:235` alone: the eligibility call on the line
before it, and `Recheck`'s, refuse first. The local delete also carries git's own compare-and-swap
(`update-ref -d <branch> <LocalOid>`). E-X2 and F-D4x plant those layers together.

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
| Part 4b, `98522dacc` | 527 | 1 m 57 s |
| Area run 2, final tree identity unverified | 589 | 2 m 34 s |

The [evidence correction](https://linear.app/bodnar-balazs/issue/DYD-3549#comment-f874f5e1-f869-4731-b330-1d63c718642f)
binds the full suite (5,048 passed, 39 skipped) and zero GateMetrics findings to `648fc772e`.
The run on `36c5b9ce8` has four distinct skips and no terminal result, exit or cleanup receipt.
There is no final-tree area or local static receipt for that revision.

### Hostile run He, the whole area

Ha's hostile profile with `TMPDIR` a git checkout, from a fresh private folder outside the repo:
a hostile global and system git config whose `insteadOf` and `pushInsteadOf` point at a local decoy
bare repository; `GIT_SSH_COMMAND`, an `ssh` and a `gh` on PATH that only touch a marker file;
`BASH_ENV` and `ENV` markers; `XDG_CONFIG_HOME`, `GH_TOKEN` and `GH_HOST` set; every proxy variable
pointing at a closed local port. The values reached only the test process, not the gate lock.

| Run | Area | Hostile folder after |
|---|---|---|
| He, first attempt | 587 passed, 2 failed | Not the candidate: it copied the tree while plant G was still applied, and the 2 failures are G's rows. Not counted |
| He2, final tree identity unverified | 589 passed | The writer reported no marker, no decoy refs and only Reqnroll's `userid` under `XDG_CONFIG_HOME` |

## Unrun

- The canonical `gap_check.py gate static` and its toolchain install, held on Balázs. The
  GateMetrics producer ran directly; the analyzer half of the gate did not.
- Blocker 8 remains open. Hosted results belong to the revisions they checked.
- Windows: no Windows plants or rows (16 Dec ruling).
- The hostile runs: only He was repeated for the whole area. Ha, Hb, Hc and Hd were not
  repeated separately.
- Plants for unchanged rows from parts 1 to 4b, beyond those their own records list.

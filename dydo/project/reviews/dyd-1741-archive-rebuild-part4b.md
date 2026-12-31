---
area: project
type: reference
---

# DYD-3322 - Archive rebuild, part 4b

Part 4b of [the archive rebuild record](./dyd-1741-archive-rebuild.md),
[DYD-3433](https://linear.app/bodnar-balazs/issue/DYD-3433): the leased remote delete and its order,
the rechecks before each step, the fetch into a temporary ref, remote-only tips and
`archive restore --remote`. It continues on `dyd-3322-archive-rebuild` from part 4a's head
`094135c38`, with part 1's isolated base. 4c (CI selection and the PR) follows.

## Behaviours this part rows

From the main record's list: B12, B13, B14, B21's remote half, B30's remote-only tip and B33.

## Rows

`DynaDocs.Tests/Integration/Archive/`, four new classes on a new base, `LiveGitHubCaseBase` (on
4a's `GitHubCaseBase`). Every class is marked unsupported on Windows. Each row is a real run
against the served remote. A row that acts between two steps does it at the command's named
checkpoint, and asserts that the checkpoint was reached, so it cannot pass because the run stopped
earlier.

- **`ArchiveLeasedDeleteTests`** (B12, B21):
  - Order, 4 rows (branch and worktree; public, a public fork with 12 forks, private): at the
    worktree step the remote ref is gone and the worktree and branch remain; at the local step the
    worktree is gone too. One push reaches the remote. The archive restores the branch, and the
    remote stays without it.
  - The lease, 2 rows: a rival push moves the ref after the last check and before ours. The moved
    ref, the branch and the worktree are kept, with the archive.
  - Rechecks before the push, 8 rows: a new repository id, private visibility, a fork count, the
    fork flag, an open PR using topic as its head, one based on topic, a moved ref, and a failed
    lookup. Each keeps every target, pushes nothing and keeps the archive.
  - Metadata reread after the listings, 2 rows: the fork count or fork flag changes between the
    recheck's first metadata read and the read after its listings (GitHub's second answer from
    that point). Nothing is pushed.
- **`ArchiveOwnDeletionTests`** (B13), on the branch target (local step) and the worktree target
  (worktree step):
  - After its own deletion, 14 rows: the ref recreated at its old commit or another one, a fork
    count, a failed lookup, an open PR based on topic or using it as its head, and GitHub still
    showing the deleted ref. Each stops the remaining steps and keeps the archive and the local
    targets. A recreated ref is left on the remote at the commit it was recreated at.
  - Initially absent, 12 rows: the ref appears, a fork count, the fork flag, an open PR using topic
    as its head or based on it, and a failed lookup. Each keeps the local targets and the archive,
    and nothing is pushed.
  - Initially absent and unchanged, 2 rows (public branch, private worktree): the run completes
    with no push.
- **`ArchiveRemoteHistoryTests`** (B12, B14, B30, B33):
  - A remote ahead of the checkout: the archive holds the remote's commit after the checkout's
    garbage collection, and the checkout's refs after the run are the refs before it, less topic
    and its tracking ref. No fetched ref is left.
  - A ref moved while it is fetched keeps every target.
  - A branch only on the remote is archived and restored at the remote's commit.
  - `--remote` after a diverged archive, 2 rows (with and without `--branch renamed`): the local
    branch at its local tip, the remote ref at the remote tip, and a renamed branch alone.
  - An existing remote ref refuses, 2 rows (at another commit, at the archived remote tip): the
    remote ref and every local ref unchanged, the archive kept.
  - A rival push creates the ref, at an ancestor of the archived tip, just before ours: the
    create-only lease keeps it.
  - No original remote, 2 rows (an archive with no remote tip; origin now leading to another
    repository): nothing pushed, every ref unchanged.
- **`ArchiveLiveFakeTests`**, 4 rows: the fakes below.

Expected values come from the spec, the refs and commits the rows set up, and the exit codes. No
row reads dydo's wording or its constants: the temporary ref is shown absent by comparing the
checkout's refs before and after, not by its name.

## The fakes

- **Live GitHub.** In live mode the fake `gh` reads the served repository's `refs/heads/<ref>` at
  each listing. While the ref exists, GitHub's listing carries its commit. Once it is deleted, the
  listing is the scripted "absent" answer (`ref: null`). A recreated or moved ref is seen at once.
  No row rewrites an answer behind the run, so a recreated ref at the old commit is exactly the
  ref GitHub showed first. A live listing for a repository the fake ssh does not serve exits 98
  (plant X06).
- **Changing answers.** `AnswerFrom(kind, page, n, body)` makes GitHub answer `body` from its nth
  read of that request on. `Served` counts the reads.
- **A rival push.** `ArchiveHost.RivalPush` holds `<ref> <commit>`. The fake ssh sets it in the
  served repository once, when the next `git-receive-pack` arrives and before the receiving side
  starts. The client then sees it, as it would see another user's push on a real server.
- A row that recreates a ref writes it straight into the served repository, or pushes there by
  path. Either way it goes past the logged fake ssh, so "nothing pushed" still means the run's own
  pushes.

## Traps

From `107394cea`, read with `git show` and `git grep` on that commit:

- `SafeDeleteGitHubTests`: `PublicFork_LeasedOwnDeletionAuthorizesRemainingLocalSteps` is the order
  row's public fork. `AfterOwnDeletion_ApiRefSurvivesWhileGitIsAbsent` is "GitHub still shows the
  deleted ref" (plant K05). `FinalPrePushChange`, `FinalMetadataRead_AfterCompletePrTraversal`,
  `AfterOwnDeletion_RecheckFailure`, `EveryRemainingDestructiveStep_RechecksPrEligibility` and the
  `InitiallyAbsent_FinalLocalStep`/`FinalMetadataRead` rows are the recheck rows above, each change
  carried. Their file-change and local-ref-change inputs are part 2's local rechecks.
  `OwnDeletionReceipt_MissingOrUnownedContext` called the lookup with a hand-set receipt that no run
  can produce, and is not rowed. A receipt without its lease is K05's input reached by a run.
- `SafeDeleteTests`: "unfetched remote" is the remote-only row (plant B30). "Remote ref race" is
  "the remote ref moved" before the push.
- `SafeDeleteBoundaryTests.ExplicitRemoteRestore_UsesOriginalRemoteTipAndRenamesOnlyPrimary` is the
  diverged `--remote --branch renamed` row. `PostFetchReserveShortfall` is part 2's reserve.
- The feature's "remote restore collision" is the existing-ref row.

## Red check

The driver is kept out of the repo and copies part 4a's: exact source edits, each anchor once, the
named rows through `run_tests.py` under the gate lock and the 8G cap, and the bytes restored and
hash-checked. `git status` was clean after each round. **r1** ran every plant on `98522dacc`.
Five failed to build on the analyzers (an unused parameter, a nullable argument); **r2** reshaped
them so only the check goes, and added K06K13. **r3** added K06K13K14, which failed to build on an
unused parameter; **r4** reshaped it. No row changed between the rounds.

Groups: L the leased delete, K the rechecks, F the fetch, B the remote-only tip, R restore
`--remote`, X the fakes.

| Plant | Planted in | Tests | Run | Result | First failure |
|---|---|---|---|---|---|
| L01-delete-lease-dropped | SafeDeleteService | RemoteMovedJustBeforeThePush | r1 | RED 2/2 | a rival push before ours: exit 0 |
| L02-worktree-before-remote | SafeDeleteService | EligibleRemoteTarget | r1 | RED 2/4 (the worktree rows) | Expected success but got exit code 2. |
| L03-receipt-not-set | SafeDeleteService | EligibleRemoteTarget, InitiallyAbsentRef_Unchanged | r1 | RED 4/6 (no receipt when absent) | Expected success but got exit code 2. |
| K01-recheck-before-push-dropped | SafeDeleteService | ChangeSeenBeforeThePush, ForkMetadataChanges | r1 | RED 10/10 | Assert.Equal() Failure: Strings differ |
| K01L01-recheck-and-lease-dropped | SafeDeleteService | ChangeSeenBeforeThePush | r1 | RED 8/8 | Assert.Equal() Failure: Strings differ |
| K02-recheck-at-worktree-step-dropped | SafeDeleteService | ChangeAfterItsOwnDeletion, InitiallyAbsentRef_ChangeAtALaterStep | r1 | RED 13/26 (the worktree rows) | the worktree's files are gone |
| K03-recheck-at-local-step-dropped | SafeDeleteService | as K02 | r1 | RED 13/26 (the branch rows) | GitHub's lookup fails: exit 0 |
| K04-ls-remote-rechecks-dropped | SafeDeleteService | as K02 | r2 | GREEN 0/26 | |
| K05-receipt-accepts-a-shown-ref | SafeDeleteGitHub | ChangeAfterItsOwnDeletion | r1 | RED 2/14 | GitHub still shows the deleted ref: exit 0 |
| K04K05-recreated-ref-accepted | both | ChangeAfterItsOwnDeletion | r2 | RED 6/14 | the ref is recreated at another commit: exit 0 |
| K06-metadata-change-accepted | SafeDeleteGitHub | ChangeSeenBeforeThePush, ChangeAfterItsOwnDeletion | r1 | RED 5/22 | the repository gained a fork: exit 0 |
| K06K13-and-graphql-identity | SafeDeleteGitHub | ChangeSeenBeforeThePush | r2 | RED 3/8 | the repository became private: exit 0 |
| K06K13K14-every-identity-check | SafeDeleteGitHub | ChangeSeenBeforeThePush | r4 | RED 4/8 | the repository's id changed: exit 0 |
| K07-final-metadata-read-dropped | SafeDeleteGitHub | ForkMetadataChanges | r1 | RED 2/2 | Assert.Equal() Failure: Strings differ |
| K08-own-listing-skipped-after-receipt | SafeDeleteGitHub | ChangeAfterItsOwnDeletion | r1 | RED 8/14 | an open PR is now based on topic: exit 0 |
| K09-absent-closed-world-unchecked | SafeDeleteGitHub | InitiallyAbsentRef_ChangeAtALaterStep | r1 | GREEN 0/12 | |
| K06K09-absent-fork-accepted | SafeDeleteGitHub | InitiallyAbsentRef_ChangeAtALaterStep | r1 | RED 4/12 | the repository became a fork: exit 0 |
| K10-absent-ref-appearing-accepted | SafeDeleteGitHub | InitiallyAbsentRef_ChangeAtALaterStep | r1 | GREEN 0/12 | |
| K04K10-appeared-ref-accepted | both | InitiallyAbsentRef_ChangeAtALaterStep | r2 | RED 2/12 | the ref appears: exit 0 |
| K11-recheck-lookup-ignored | SafeDeleteService | ChangeSeenBeforeThePush, and as K02 | r1 | RED 27/34 | the repository became a fork: exit 0 |
| K12-fork-refused-after-own-deletion | SafeDeleteGitHub | EligibleRemoteTarget | r1 | RED 1/4 | Expected success but got exit code 2. |
| F01-remote-history-not-fetched | SafeDeleteService | RemoteAheadOfTheCheckout | r1 | RED 1/1 | Expected success but got exit code 2. |
| F02-fetched-ref-left | SafeDeleteService | RemoteAheadOfTheCheckout | r1 | RED 1/1 | Assert.Equal() Failure: Collections differ |
| F03-fetch-move-unchecked | SafeDeleteService | RemoteMovedAsItIsFetched | r1 | GREEN 0/1 | |
| F03K01L01-fetch-move-reaches-the-push | SafeDeleteService | RemoteMovedAsItIsFetched | r1 | RED 1/1 | exit 0 |
| B30-remote-only-tip-ignored | SafeDeleteService | BranchOnlyOnTheRemote | r1 | RED 1/1 | Expected success but got exit code 2. |
| R01-restore-lease-dropped | SafeDeleteService | RemoteRestore_RefCreatedJustBeforeThePush | r1 | RED 1/1 | exit 0 |
| R02-restore-pushes-the-local-tip | SafeDeleteService | RemoteRestore_RepublishesTheOriginalRemoteTip | r1 | RED 2/2 | Assert.Equal() Failure: Strings differ |
| R03-existing-remote-ref-unchecked | SafeDeleteService | RemoteRestore_WhenTheRemoteRefExists | r1 | RED 2/2 | Assert.Equal() Failure: Strings differ |
| R04-remote-identity-unchecked | SafeDeleteService | RemoteRestore_WithoutTheOriginalRemote | r1 | RED 1/2 | origin now leads to another repository: exit 0 |
| R05-no-remote-tip-unchecked | SafeDeleteService | RemoteRestore_WithoutTheOriginalRemote | r2 | RED 1/2 | the archive has no remote tip: exit 0 |
| R06-early-remote-check-dropped | SafeDeleteService | RemoteRestore_WhenTheRemoteRefExists, RemoteRestore_WithoutTheOriginalRemote | r2 | RED 4/4 | Assert.Equal() Failure: Strings differ |
| X03-fake-gh-not-live | FakeGitHub | LiveListing_FollowsTheServedRef, EligibleRemoteTarget | r1 | RED 5/5 | Assert.Equal() Failure: Strings differ |
| X04-rival-push-ignored | ArchiveHost | RivalPush, RemoteMovedJustBeforeThePush, RemoteRestore_RefCreatedJustBeforeThePush | r1 | RED 4/4 | exit 0 |
| X05-answer-from-ignored | FakeGitHub | AnswerFrom, ForkMetadataChanges | r1 | RED 3/3 | Assert.Equal() Failure: Collections differ |
| X06-live-without-a-repository-answered | FakeGitHub | LiveListing_WithoutAServedRepository | r1 | RED 1/1 | Assert.Equal() Failure: Values differ |

A partial count is a plant whose filter took more rows than it reaches; each count's survivors are
the rows another check holds. K06's survivor is explained under the greens. K11's 7 are the rows
where git itself shows the ref changed (recreated, appeared or moved), which the `ls-remote`
recheck or the lease refuses before the lookup.

36 plants: 32 red, 4 green.

### The greens

Each green row's promise held through a check the plant left in place, and its pair is red:

- **K04** drops both `ls-remote` rechecks. Live GitHub then shows the recreated or appeared ref,
  and the lookup refuses it. **K04K05** and **K04K10** also drop that, and are red.
- **K09** drops the closed-world check for an absent ref. The metadata-change check refuses the new
  fork. **K06K09** drops both, and is red.
- **K10** drops the "absent ref appeared" check. The `ls-remote` recheck refuses first.
- **F03** drops the moved-while-fetched check. The recheck before the push, then the lease, refuse
  the moved ref. **F03K01L01** drops all three, and the moved ref is deleted.
- **K06** left the new-id row green: GitHub's GraphQL repository identity and the ref's own
  repository identity both refuse it. **K06K13** drops the first and is still green there;
  **K06K13K14** drops both, and is red.

## Hostile runs

Part 1's driver and its five environments ran the whole area, 527 rows, on `98522dacc`, through
a wrapper with this part's own folders (`/var/tmp/dyd3433-hostile/<run>`):

| Run | Area | Hostile folder after |
|---|---|---|
| Ha | 527 passed | Reqnroll's `xdg/Reqnroll/userid` only; no marker |
| Hb | 527 passed | unchanged |
| Hc | 251 fail at setup ("the fixture folder … holds ':'"), 276 guard rows pass | unchanged |
| Hd | 251 fail at setup ("… sits under a /.t3/worktrees/ folder"), 276 guard rows pass | unchanged |
| He | 527 passed | Reqnroll's `userid` only; no marker |

Each of the 502 Hc and Hd failures is the setup refusal, counted in the logs. Ha and He carry
`BASH_ENV`, XDG and HOME git configs, an `insteadOf` rewrite, proxies, tokens and a marker `gh`
and `ssh` first on PATH. The live fake's `git` call and the rival push ran in those hosts, behind
the base's isolation, and wrote no marker.

## Findings

1. `archive restore --remote` creates the local branch and the recovery refs before it pushes.
   When the create-only lease refuses at the push (a ref created after the check), the restore
   exits 2 with the local branch already restored. The spec does not say whether a refused remote
   restore leaves local refs. The row asserts the remote ref, exit 2 and the archive. An existing
   ref seen before any ref is written refuses with nothing changed (plant R06).
2. A dydo run whose remote ref moved while it was fetched leaves its temporary fetched ref in place
   "for inspection". The spec does not say. The row asserts only the targets.

## Gaps

1. **Static gate not run.** Its toolchain install is held on Balázs (DYD-3395), so it was not
   attempted. The test build ran the repository's analyzers with warnings as errors, and they
   passed; `gap_check.py gate static` itself did not run.
2. **The trap files were not copied out.** The step that wrote the old files to `/tmp` was refused
   twice (Refusals, 1 and 2) and stopped there. The trap pass then read the same commit,
   `107394cea`, with single read-only `git grep` and `git show` commands, and wrote nothing. That is
   another command for the reading the refused step served, so it is recorded here for review.

## Refusals

1. A shell step writing the old test files to `/tmp` with a loop: refused for variable expansion
   and command substitution, prescribing literal paths.
2. The same step with literal paths, one command per file on separate lines: refused for embedded
   newlines. The step stopped (Gaps, 2).
3. A chained `cd` before a `grep` of the plant logs: the guard prescribed running the command
   without it. It ran once, without the `cd`, with the logs named by literal paths, and returned
   the build errors read above.

## Counts and times

| | Methods | Rows | Test duration |
|---|---|---|---|
| Part 4a, `f09c778e2` | 61 in 12 classes | 469 | 1 m 38 s |
| Part 4b, `98522dacc` | 79 in 16 classes | 527 (58 new: 16 leased delete, 28 own deletion, 10 remote history, 4 fakes) | 1 m 57 s |

The new rows add about 20 s; the rest of the area is unchanged.

The full suite ran once, on `98522dacc` (this record not yet written; no code differs). It used
plain `run_tests.py` under the gate lock and the 8G cap: `Passed! - Failed: 0, Passed: 4968,
Skipped: 39, Total: 5007, Duration: 7 m 44 s`, exit 0.

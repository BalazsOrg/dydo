---
area: project
type: reference
---

# DYD-1741 - The `dydo merge` tests, rebuilt from the spec

[DYD-3327](https://linear.app/bodnar-balazs/issue/DYD-3327), one area of
[DYD-1741](https://linear.app/bodnar-balazs/issue/DYD-1741), on base `51d4bdaa8`. It follows the method in
[the guard-hook rebuild](./dyd-1734-guard-hook-rebuild.md). The author wrote this record; it claims no
independent review. The wipe is `29a6af33c`. The trap pass read the old files at `51d4bdaa8`.

## The behaviour list

Spec: `dydo/reference/dydo-commands-delivery.md` (`dydo merge`), DR 061, DR 058, DR 065,
`dydo/guides/working-tree-standard.md` (Merging), and
`dydo/reference/working-specs/dydo-3-6-0/safe-feature-merging.md`. Every case drives `dydo merge` as an
officer meets it. `MergeCommandLineTests` parses the real command line. The rest call
`PullRequestMerge.Run`, the command's action, with the values the parser passes, so a pause before a reread
is recorded, not slept. The answer comes from the exit code, stdout, stderr and what was written to the fake
GitHub, or where the target ref ended. Each method carries one `Job` trait.

| Behaviour the spec promises | Class |
|---|---|
| Both pins are full 40-character hex SHAs, checked before any call, head first; `--dry-run` writes nothing | `MergeCommandLineTests` |
| The repository is the one origin names (HTTPS, scp, `ssh://`, ports, credentials, `insteadOf`); refusals for no origin, no project, a nested repository and a top level that is not the `dydo.json` folder; an SSH alias host and an unreachable GitHub are tool errors; `GIT_*`, `GH_REPO` and `GH_HOST` change nothing; the PR is in that repository | `MergeRepositoryTests` |
| A closed PR first (already integrated whatever the pin, else refused); draft and fork refused; Base (feature pattern, git's branch-name rule, default branch read fresh in any case, `origin/HEAD`, master/main, unreadable default); Head; the tip from the ref equals the pin, dry run or real | `MergeTargetTests` |
| The Independent review section and its bounds, the PASS line grammar, abbreviations GitHub resolves, the rubric, a FAIL for the SHA, the reviewed base, the no-base note, the `found PASS` lines | `MergeReviewTests` |
| Suites, runs and statuses to the last page; green conclusions; required checks from protection and rulesets; the `blacksmith-sh` exception in every form; ignored suites named; unreadable checks are tool errors | `MergeChecksTests` |
| `POST /merges` with the validated base and SHA after a re-read of the ref; the commit message and trailers; 409, 404, 204, 403 and 422; the first-parent check; the receipt; `yes`, `pending` or `unverified`, never `no`; the default-branch warning; a safe rerun | `MergeLandingTests` |
| The two-parent commit and the unforced `updateRefs` from the pin; a base that moved, a base that is gone, a failed move, a lost answer; every write on the pin | `MergeTwoParentTests` |

`MergeScenario`, `FakeGitHub` and `TargetBranch` stay as fixtures. The scenario now allocates under
`FixtureRoot` and swaps the homes through `HostIsolation`.

**Spec promises with no code behind them.** The working-tree standard (Merging, second rule) and DR 065 §11
say `dydo merge` accepts a PASS on an ancestor reached by clean syncs, needs a green DYTEST receipt keyed by
the combined tree, and refuses a hand-shaped merge. None of these is built: the command reads only a PASS on
the head and has no receipt or merge-tree check. The command contract
(`dydo-commands-delivery.md`) promises none of them. No case was written for them. They are reported to the
captain as a spec-code gap and not fixed here.

## Traps

Ported as boundary cases, each tagged `trap:`:
- **DYD-523:** a stale `base.sha` with the pin on the ref lands on the ref; a pin off the ref is refused,
  dry run or real; the ref is re-read before the POST.
- **DYD-523 r1:** a base moved into the SHA's history fails the two-parent move.
- **DYD-535:** the receipt never says `no` after a successful write.
- **DYD-618, DYD-624:** colon fields. The pr-ready half of the shared-grammar scenario goes to guard-routes.
- **DYD-1105, DYD-1121:** the inert app's suite is ignored only in its exact form, and named.
- **LC on a free plan:** the rulesets read answers `403 Upgrade to GitHub`, and nothing is required.

Dropped, since they test what never happens in practice:
- a merge commit GitHub names as all zeros, `3333` or nothing;
- a repository with no `node_id`;
- the `OriginRepository.Parse` and `FeatureBranch.IsValid` unit rows, which the boundary rows replace
  (P07-P10, P30-P33 show the boundary goes red for the same bugs);
- the direct `CommitChecks.Refusal` and `IndependentReview.Parse` rows, ported as dry-run rows.

## Out of area, and where each cut goes

| Deleted at `51d4bdaa8` | What it tests | Goes to |
|---|---|---|
| `review-pass-grammar.feature`, the `pr-ready` half | `dydo pr-ready` reading the same PASS grammar | guard-routes |
| `ReviewPassGrammarSteps.cs` | step bindings only the deleted feature used | deleted with it |
| The DR 065 ancestor-PASS, DYTEST-receipt and hand-shaped rules | unbuilt behaviour | the captain, as a spec-code gap |

## Red-check record

Each plant was applied to the working tree by a driver kept outside the repo
(`/tmp/dyd3327/driver/plants.py` and `drive.py`). It ran the named tests with
`python3.14 DynaDocs.Tests/coverage/gap_check.py test --stack dotnet -- --filter <tests>` under the gate
lock and the 8G cap, on `a8b3a0cac`, then restored the bytes. After the last plant, `git status` showed the
production tree clean. 110 plants: 109 red, 1 equivalent. Three first went to a build error, not red
(IDE0051, IDE0052, IDE0060 on an orphaned member). They were rewritten to keep the member referenced and
re-run red: P12, P57 and P60. Most reds are an assertion on the exit, line or write. Some show the fake
GitHub refusing an unserved call, where the plant took the run past the check it removed, or to the wrong
repository: P08, P14, P36-P38 and P53.

P32 is equivalent. `git check-ref-format --branch` refuses `feature//x`, `feature/x/` and `feature/x/.y` on
its own, so the regex's empty-segment rule has no outcome of its own.

Tests are named by class and the method's first part (`CommandLine.AnythingButTwoFullPins` is
`MergeCommandLineTests.AnythingButTwoFullPins_IsRefusedBeforeAnyCall`). Red rows are failed of total.

| Plant | Planted in | Tests selected | Red rows |
|---|---|---|---|
| P01-head-pin-any-text | `PullRequestMerge.cs` | CommandLine.AnythingButTwoFullPins | 5/13 |
| P02-base-pin-any-text | `PullRequestMerge.cs` | CommandLine.AnythingButTwoFullPins | 5/13 |
| P03-base-pin-first | `PullRequestMerge.cs` | CommandLine.AnythingButTwoFullPins | 2/13 |
| P04-head-pin-case-kept | `PullRequestMerge.cs` | CommandLine.UpperCasePins | 2/3 |
| P05-base-pin-case-kept | `PullRequestMerge.cs` | CommandLine.UpperCasePins | 2/3 |
| P06-dry-run-merges | `PullRequestMerge.cs` | CommandLine.TheDryRunOption | 1/1 |
| P07-host-case-kept | `OriginRepository.cs` | Repository.OriginsUrl | 1/9 |
| P08-dot-git-kept | `OriginRepository.cs` | Repository.OriginsUrl | 5/9 |
| P09-scp-form-unread | `OriginRepository.cs` | Repository.OriginsUrl, Repository.AnOriginOnAnSshAliasHost | 3/11 |
| P10-https-port-unread | `OriginRepository.cs` | Repository.OriginsUrl | 2/9 |
| P11-ssh-alias-passes | `MergeCheckout.cs` | Repository.AnOriginOnAnSshAliasHost | 2/2 |
| P12-any-top-level | `MergeCheckout.cs` | Repository.AnythingButTheProjectsOwnCheckout | 2/3 |
| P13-no-project-uses-cwd | `MergeCheckout.cs` | Repository.AnythingButTheProjectsOwnCheckout | 1/3 |
| P14-git-inherits-env | `MergeCheckout.cs` | Repository.AnEnvironmentPointingElsewhere | 1/4 |
| P15-gh-keeps-gh-repo | `GhApi.cs` | Repository.AnEnvironmentPointingElsewhere | 1/4 |
| P16-gh-keeps-gh-host | `GhApi.cs` | Repository.AnEnvironmentPointingElsewhere | 1/4 |
| P17-pr-any-repository | `PullRequestMerge.cs` | Repository.APrOutsideOriginsRepository | 1/2 |
| P18-pr-404-tool-error | `PullRequestMerge.cs` | Repository.APrOutsideOriginsRepository | 1/2 |
| P19-ssh-hint-gone | `PullRequestMerge.cs` | Repository.GhThatCannotReachGitHub | 1/2 |
| P20-reconcile-compares-pin | `PullRequestMerge.cs` | Target.AClosedPrAlreadyInItsFeatureBase | 2/3 |
| P21-reconcile-any-base | `PullRequestMerge.cs` | Target.AnyOtherClosedPr | 3/5 |
| P22-reconcile-any-sha | `PullRequestMerge.cs` | Target.AnyOtherClosedPr | 1/5 |
| P23-draft-passes | `PullRequestMerge.cs` | Target.ADraftOrAForkPr | 1/3 |
| P24-fork-passes | `PullRequestMerge.cs` | Target.ADraftOrAForkPr | 2/3 |
| P25-default-passes | `PullRequestMerge.cs` | Target.TheDefaultBranch, Target.TheLocalOriginHeadsBranch | 5/8 |
| P26-default-case-sensitive | `PullRequestMerge.cs` | Target.TheDefaultBranch, Target.TheLocalOriginHeadsBranch | 2/8 |
| P27-origin-head-unread | `PullRequestMerge.cs` | Target.TheLocalOriginHeadsBranch | 2/2 |
| P28-master-main-pass | `PullRequestMerge.cs` | Target.TheDefaultBranch | 3/6 |
| P29-master-main-case-sensitive | `PullRequestMerge.cs` | Target.TheDefaultBranch | 1/6 |
| P30-feature-any-case | `FeatureBranch.cs` | Target.ABaseOutsideTheFeaturePattern | 1/15 |
| P31-segment-any-start | `FeatureBranch.cs` | Target.ABaseOutsideTheFeaturePattern | 2/15 |
| P32-empty-segments | `FeatureBranch.cs` | Target.ABaseOutsideTheFeaturePattern | 0/15 (equivalent) |
| P33-no-check-ref-format | `FeatureBranch.cs` | Target.ABaseOutsideTheFeaturePattern | 2/15 |
| P34-unreadable-default-assumed | `PullRequestMerge.cs` | Target.AnUnreadableDefaultBranch | 4/4 |
| P35-head-unchecked | `PullRequestMerge.cs` | Target.AHeadThatMovedPastTheReview | 1/1 |
| P36-pin-unchecked | `PullRequestMerge.cs` | Target.ABranchOffThePin, TwoParent.EveryWrite, Landing.ATipThatMovedBeforeThePost | 7/9 |
| P37-dyd523-trusts-base-sha | `PullRequestMerge.cs` | Target.AStaleBaseShaWithThePinOnTheRef, Target.ABranchOffThePin, TwoParent.EveryWrite | 8/10 |
| P38-dry-run-skips-pin | `PullRequestMerge.cs` | Target.ABranchOffThePin | 2/4 |
| P39-no-reread-before-post | `PullRequestMerge.cs` | Landing.ATipThatMovedBeforeThePost, Landing.AReviewedGreenPr | 2/2 |
| P40-base-gone-tool-error | `PullRequestMerge.cs` | Target.ABaseGoneBeforeTheChecks | 1/1 |
| P41-base-gone-at-move-tool-error | `PullRequestMerge.cs` | TwoParent.ABaseGoneBeforeTheRefMove | 1/1 |
| P42-section-ends-only-at-h2 | `IndependentReview.cs` | Review.AnythingButAPassLineForTheSha | 1/10 |
| P43-section-unbounded | `IndependentReview.cs` | Review.AnythingButAPassLineForTheSha | 2/10 |
| P44-h3-ends-section | `IndependentReview.cs` | Review.APassLineForTheSha | 1/13 |
| P45-whole-body-read | `IndependentReview.cs` | Review.AnythingButAPassLineForTheSha | 3/10 |
| P46-hyphen-only | `IndependentReview.cs` | Review.APassLineForTheSha | 3/13 |
| P47-fences-dropped | `IndependentReview.cs` | Review.APassLineForTheSha | 1/13 |
| P48-candidate-colon | `IndependentReview.cs` | Review.APassLineForTheSha | 2/13 |
| P49-base-colon | `IndependentReview.cs` | Review.APassLineForTheSha | 2/13 |
| P50-candidate-backtick | `IndependentReview.cs` | Review.APassLineForTheSha | 1/13 |
| P51-base-backtick | `IndependentReview.cs` | Review.APassLineForTheSha | 1/13 |
| P52-candidate-anywhere | `IndependentReview.cs` | Review.AnythingButAPassLineForTheSha | 1/10 |
| P53-six-hex | `IndependentReview.cs` | Review.AnythingButAPassLineForTheSha | 1/10 |
| P54-case-kept | `IndependentReview.cs` | Review.APassLineForTheSha | 1/13 |
| P55-prefix-trusted | `PullRequestMerge.cs` | Review.AnAbbreviatedCandidate | 2/4 |
| P56-ambiguous-tool-error | `PullRequestMerge.cs` | Review.AnAbbreviatedCandidate | 1/4 |
| P57-any-rubric | `PullRequestMerge.cs` | Review.APassOfAnotherRubric, Review.ACodeDocsOrPass | 6/6 |
| P58-fail-ignored | `PullRequestMerge.cs` | Review.AFailForTheSha | 2/2 |
| P59-any-fail-refuses | `PullRequestMerge.cs` | Review.AFailForAnotherCandidate | 1/1 |
| P60-base-unchecked | `PullRequestMerge.cs` | Review.APassNamingABase | 3/5 |
| P61-contains-any-relation | `PullRequestMerge.cs` | Review.APassNamingABase | 2/5 |
| P62-contains-not-identical | `PullRequestMerge.cs` | Review.APassNamingABase, Target.AClosedPrAlreadyInItsFeatureBase | 2/8 |
| P63-no-base-note-gone | `PullRequestMerge.cs` | Review.APassNamingNoBase | 1/1 |
| P64-found-lists-fails | `PullRequestMerge.cs` | Review.AMissingPass | 1/1 |
| P65-found-repeats | `PullRequestMerge.cs` | Review.AMissingPass | 1/1 |
| P66-neutral-red | `CommitChecks.cs` | Checks.AGreenConclusion | 1/3 |
| P67-skipped-red | `CommitChecks.cs` | Checks.AGreenConclusion | 1/3 |
| P68-statuses-pending-green | `CommitChecks.cs` | Checks.ALegacyStatusThatIsNotSuccess | 2/4 |
| P69-runs-unjudged | `CommitChecks.cs` | Checks.ARunWithAnyOtherConclusion, Checks.AnUnfinishedCheck, Checks.EveryProblem | 13/17 |
| P70-suites-unjudged | `CommitChecks.cs` | Checks.AnUnfinishedCheck, Checks.AnInertAppsSuiteOutsideTheException, Checks.ACompletedSuiteWithNoRuns | 21/26 |
| P71-first-page-only | `CommitChecks.cs` | Checks.AProblemBeyondPageOne | 3/3 |
| P72-protection-ignored | `CommitChecks.cs` | Checks.ARequiredCheckMissing | 1/2 |
| P73-protection-always-on | `CommitChecks.cs` | Checks.ProtectionThatIsOff | 1/1 |
| P74-rulesets-ignored | `CommitChecks.cs` | Checks.ARequiredCheckMissing | 1/2 |
| P75-free-plan-403-error | `CommitChecks.cs` | Checks.APrivateFreePlanRepositorysRulesets | 1/1 |
| P76-any-403-no-rulesets | `CommitChecks.cs` | Checks.UnreadableChecks | 1/3 |
| P77-inert-statuses-narrowed | `CommitChecks.cs` | Checks.AnInertAppsWaitingEmptySuite | 2/5 |
| P78-inert-any-status | `CommitChecks.cs` | Checks.AnInertAppsSuiteOutsideTheException, Checks.ACompletedSuiteWithNoRuns | 8/18 |
| P79-inert-negative-count | `CommitChecks.cs` | Checks.AnInertAppsSuiteOutsideTheException | 1/14 |
| P80-inert-missing-count | `CommitChecks.cs` | Checks.AnInertAppsSuiteOutsideTheException | 3/14 |
| P81-inert-any-count | `CommitChecks.cs` | Checks.AnInertAppsSuiteOutsideTheException | 1/14 |
| P82-more-inert-apps | `CommitChecks.cs` | Checks.AnotherAppsWaitingEmptySuite | 3/3 |
| P83-inert-by-name | `CommitChecks.cs` | Checks.AnInertAppsWaitingEmptySuite | 5/5 |
| P84-ignored-not-noted | `PullRequestMerge.cs` | Checks.AnInertAppsWaitingEmptySuite | 5/5 |
| P85-not-green-hides-ignored | `CommitChecks.cs` | Checks.ARefusalBesideAnIgnoredSuite | 1/2 |
| P86-no-checks-hides-ignored | `CommitChecks.cs` | Checks.ARefusalBesideAnIgnoredSuite | 1/2 |
| P87-suite-named-by-app | `CommitChecks.cs` | Checks.AnotherAppsWaitingEmptySuite | 3/3 |
| P88-unreadable-checks-refused | `CommitChecks.cs` | Checks.UnreadableChecks | 3/3 |
| P89-target-tip-trailer-gone | `PullRequestMerge.cs` | Landing.TheCommitMessage, TwoParent.APinInTheShasHistory | 2/2 |
| P90-review-untruncated | `PullRequestMerge.cs` | Landing.TheCommitMessage, TwoParent.APinInTheShasHistory | 2/2 |
| P91-first-parent-unchecked | `PullRequestMerge.cs` | Landing.AWhoseFirstParentIsNotThePin | 2/3 |
| P92-merge-commit-unread | `PullRequestMerge.cs` | Landing.AWhoseFirstParentIsNotThePin | 1/3 |
| P93-conflict-tool-error | `PullRequestMerge.cs` | Landing.GitHubRefusingThePost | 1/2 |
| P94-post-404-tool-error | `PullRequestMerge.cs` | Landing.GitHubRefusingThePost | 1/2 |
| P95-204-error | `PullRequestMerge.cs` | Landing.AShaAlreadyInTheBase, Landing.ARerunAfterALostAnswer | 2/3 |
| P96-unexpected-refused | `PullRequestMerge.cs` | Landing.AnUnexpectedAnswer | 4/4 |
| P97-dyd535-prints-no | `PullRequestMerge.cs` | Landing.AfterALanding | 1/5 |
| P98-failed-reread-no | `PullRequestMerge.cs` | Landing.AfterALanding | 2/5 |
| P99-one-reread | `PullRequestMerge.cs` | Landing.AfterALanding | 3/5 |
| P100-default-switch-unwarned | `PullRequestMerge.cs` | Landing.ADefaultBranchSwitchedDuringTheRun | 1/1 |
| P101-receipt-names-pr-base-sha | `PullRequestMerge.cs` | Landing.AReviewedGreenPr | 1/1 |
| P102-never-two-parent | `PullRequestMerge.cs` | TwoParent.APinInTheShasHistory | 1/1 |
| P103-parents-swapped | `PullRequestMerge.cs` | TwoParent.APinInTheShasHistory, TwoParent.EveryWrite | 2/5 |
| P104-wrong-tree | `PullRequestMerge.cs` | TwoParent.APinInTheShasHistory | 1/1 |
| P105-forced-move | `PullRequestMerge.cs` | TwoParent.APinInTheShasHistory, TwoParent.ABaseThatMovedBeforeTheRefMove | 1/3 |
| P106-dyd523r1-no-before-oid | `PullRequestMerge.cs` | TwoParent.ABaseThatMovedBeforeTheRefMove, TwoParent.EveryWrite | 2/6 |
| P107-unmoved-failure-refused | `PullRequestMerge.cs` | TwoParent.AFailedMoveFromAnUnmovedBase | 7/7 |
| P108-lost-but-landed-error | `PullRequestMerge.cs` | TwoParent.AMoveWhoseAnswerWasLostButLanded | 1/1 |
| P109-errors-ignored-on-data | `PullRequestMerge.cs` | TwoParent.AFailedMoveFromAnUnmovedBase | 1/7 |
| P110-moved-tool-error | `PullRequestMerge.cs` | TwoParent.ABaseThatMovedBeforeTheRefMove | 2/2 |

## Hermeticity

Every row whose answer git or GitHub decides runs in its own checkout, a fresh `git init` with its own
origin URL, against `FakeGitHub`. No row reaches a real remote: a call nobody registered fails the row.

| Input | Read by | Fixture control |
|---|---|---|
| A `dydo.json` at or above the temp folder | the project walk-up | `FixtureRoot` refuses it at setup (Ha) |
| A git checkout above the temp folder | git | every scenario is its own repository (Hb) |
| `TMPDIR` with a quote, a space and `é` | allocation | only `FixtureRoot` reads it; paths go to git as arguments (Hc) |
| `HOME`, `XDG_CONFIG_HOME`, `GIT_CONFIG_GLOBAL` (an `insteadOf` to `evil.example`, hooks, signing) | git's URL rewrite and config | the scenario sets scratch homes through `HostIsolation` and restores them on dispose (Hd) |
| `GIT_DIR`, `GIT_WORK_TREE`, `GH_REPO`, `GH_HOST` | git, gh | cleared for the scenario; `dydo merge` also strips them (Hd, P14-P16) |
| The system git config, `PATH` | git | not controlled, as in the guard-hook record |

The driver `/tmp/dyd3327/driver/hostile.sh` builds each hostile folder fresh under
`/var/tmp/dyd3327-hostile/<run>`. It passes the hostile values to the test host through a `.runsettings`
file, runs the area under the gate lock and the cap, and diffs a listing of the folder before and after.

| Run | Area | Exit | Hostile folder after | Result |
|---|---|---|---|---|
| Ha | 242 fail at setup: `a dydo.json at …/Ha/dydo.json sits above the temp folder` | 1 | unchanged; no `foreign-dydo` | `run-1797491603289-c77216c1` |
| Hb | 242 passed | 0 | unchanged | `run-1797491627500-0fdf9c71` |
| Hc | 242 passed | 0 | unchanged | `run-1797491650092-170aada3` |
| Hd | 242 passed | 0 | `xdg/Reqnroll/userid` only (the framework's); no hook marker | `run-1797491670929-f45ede96` |
| Hd with the scenario's isolation planted off | 242 failed: the hostile `GIT_DIR` took over the scenario's own git | 1 | `xdg/Reqnroll/userid` only | `run-1797491708098-aa010f7e` |

## Counts and times

Same runner and host, 2026-12-17, `gap_check.py test --stack dotnet -- --filter <area>`, gate lock and cap.

| | Cases (rows) | Test duration | Wall |
|---|---|---|---|
| Old area at `51d4bdaa8` | 82 methods in 6 classes + 3 scenario outlines, 260 rows | 2 s | 20 s |
| New area | 68 methods in 7 classes, 242 rows | 2 s | 23 s |

Full suite on the candidate's tree: 4826 passed, 39 skipped, 0 failed, 4865 total, 5 m 25 s test
duration, 374 s wall, exit 0 (`run-1797491825941-b1416527`).

## Host refusals

These are recorded, not retried:
- The comparison of the installed skills with the feature branch's copies was refused for variable
  expansion. That step was not run.
- `git worktree remove` of the timing checkout `/tmp/dyd3327/before` was refused as a destructive git
  deletion. It is left for its owner to archive.

## Related

- [Review evidence](./_reviews.md)
- [DYD-1734 guard-hook rebuild](./dyd-1734-guard-hook-rebuild.md) - the method this record copies

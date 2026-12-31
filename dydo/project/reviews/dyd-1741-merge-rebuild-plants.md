---
area: project
type: reference
---

# DYD-1741 - The `dydo merge` rebuild's plants

The plant tables of [the merge rebuild](./dyd-1741-merge-rebuild.md), which says how they ran. Tests are
named by class and the method's first part: `CommandLine.AnythingButTwoFullPins` is
`MergeCommandLineTests.AnythingButTwoFullPins_IsRefusedBeforeAnyCall`. Red rows are failed of total.

## The first candidate, on `a8b3a0cac`

P93 and P94 selected `Landing.GitHubRefusingThePost`. The round-1 fix split that method; R08 and R09 replace
them.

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
| P57-any-rubric | `PullRequestMerge.cs` | Review.APassOfAnotherRubric, Review.ACodeDocsOrMergePass | 6/6 |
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
| P89-target-tip-trailer-gone | `PullRequestMerge.cs` | Landing.TheMergeCommitMessage, TwoParent.APinInTheShasHistory | 2/2 |
| P90-review-untruncated | `PullRequestMerge.cs` | Landing.TheMergeCommitMessage, TwoParent.APinInTheShasHistory | 2/2 |
| P91-first-parent-unchecked | `PullRequestMerge.cs` | Landing.AMergeWhoseFirstParentIsNotThePin | 2/3 |
| P92-merge-commit-unread | `PullRequestMerge.cs` | Landing.AMergeWhoseFirstParentIsNotThePin | 1/3 |
| P93-conflict-tool-error | `PullRequestMerge.cs` | Landing.GitHubRefusingThePost | 1/2 |
| P94-post-404-tool-error | `PullRequestMerge.cs` | Landing.GitHubRefusingThePost | 1/2 |
| P95-204-error | `PullRequestMerge.cs` | Landing.AShaAlreadyInTheBase, Landing.ARerunAfterALostMergeAnswer | 2/3 |
| P96-unexpected-refused | `PullRequestMerge.cs` | Landing.AnUnexpectedMergeAnswer | 4/4 |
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

## The round-1 fix, on its working tree over `1f4faf8e2`

| Plant | Planted in | Tests selected | Red rows |
|---|---|---|---|
| R01-checks-only-in-dry-run | `PullRequestMerge.cs` | Checks.ARealMergeWhoseChecksAreNotGreen | 6/6 |
| R02-review-only-in-dry-run | `PullRequestMerge.cs` | Review.ARealMergeWithoutAUsablePass | 6/6 |
| R03-note-only-in-dry-run | `PullRequestMerge.cs` | Checks.AnInertAppsWaitingEmptySuite | 2/7 |
| R04-dyd1121-dytest-ci-inert | `CommitChecks.cs` | Checks.AnotherAppsWaitingEmptySuite | 1/4 |
| R05-dyd535-hand-built-receipt-unread | `PullRequestMerge.cs` | TwoParent.AfterTheHandBuiltMerge | 4/5 |
| R06-rereads-without-pauses | `PullRequestMerge.cs` | TwoParent.AfterTheHandBuiltMerge, Landing.AfterALanding | 6/10 |
| R07-unparsed-base-refused | `PullRequestMerge.cs` | Review.APassNamingNoBase | 2/3 |
| R08-conflict-tool-error | `PullRequestMerge.cs` | Landing.AConflict | 1/1 |
| R09-post-404-tool-error | `PullRequestMerge.cs` | Landing.ABaseGoneWhenTheMergeArrives | 1/1 |
| R10-no-suite-passes | `CommitChecks.cs` | Checks.NoSuite | 1/1 |
| R11-command-line-wrong-pr | `MergeCommand.cs` | CommandLine.TheCommandLine | 1/1 |
| R12-command-line-dry-run-inverted | `MergeCommand.cs` | CommandLine.TheCommandLine | 1/1 |
| R13-shipped-head-option-required | `MergeCommand.cs` | CommandLine.TheShippedCommandWithoutPins | 1/1 |
| R14-origin-read-without-insteadof | `MergeCheckout.cs` | Repository.AnInsteadOfRewrite | 1/1 |
| R15-unnamed-origin-defaulted | `MergeCheckout.cs` | Repository.AnOriginThatNamesNoRepository | 6/6 |
| R16-only-the-project-root | `MergeCheckout.cs` | Repository.AFolderInsideTheCheckout | 1/1 |
| R17-one-segment-only | `FeatureBranch.cs` | Target.AFeatureBranch | 1/4 |
| R18-segment-letters-only | `FeatureBranch.cs` | Target.AFeatureBranch | 2/4 |

## Related

- [The merge rebuild](./dyd-1741-merge-rebuild.md)

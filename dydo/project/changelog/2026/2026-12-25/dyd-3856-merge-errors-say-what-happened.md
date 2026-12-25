---
area: project
type: changelog
date: 2026-12-25
---

# DYD-3856 - `dydo merge` says what happened and what to do next

## Summary

Some lines of `dydo merge` told a captain about something that had not happened, or sent them to do the wrong thing.
Every exit code and every write stays as it was. The lines now say:

- **A lost answer at the write.** GitHub gave no clear answer and the merge may have landed, so rerun. Before, the line
  said that GitHub had refused the merge.
- **A landing that no read shows.** "GitHub says PR #7 is merged" is printed only when GitHub does say so.
- **A git error.** "this run merged nothing", since an earlier run may have landed the PR.
- **The head to pin.** `--match-head-commit` takes the PR's head, which is the reviewed commit or a later one that adds
  only clean syncs. The refusal for another head gives the SHA to rerun with. Before, it asked for another review
  (DYD-3841).
- **A head that landed through another commit.** The line tells three cases apart: a later head of the same PR, a merge
  of the feature branch into someone's stale copy of it, and another PR built on this one. For a later head it gives the
  SHA to rerun with (DYD-3899).

[dydo merge](../../../../reference/dydo-commands-delivery.md#dydo-merge) has the rules.

## Files Changed

- `Services/Merge/`: `PullRequestMerge.cs`, `PullRequestMerge.Landing.cs`, `GitCommitGraph.cs`, `MergeStop.cs`,
  `MergeRequest.cs`
- `Commands/MergeCommand.cs`, `Commands/GuardCommand.MergeRoutes.cs`
- `DynaDocs.Tests/Merge/`: `ReconcileTests.cs`, `MergeLandingTests.cs`, `MergeTwoParentTests.cs`, `MergeTargetTests.cs`,
  `CombinedMergeTests.cs`
- `dydo/reference/dydo-commands-delivery.md` with its `Scaffold/` copy, and this entry

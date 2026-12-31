---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4620 - Two more `dydo merge` lines say what happened

## Summary

- When the head came in through a pull over another PR's merge, the line called that merge this PR's. It now says so only
  of a merge that names this PR.
- When GitHub answers the move of the branch with a server error that also lists errors, the line said that GitHub had
  refused. It now says that the merge may have landed and to rerun, and keeps GitHub's words (DYD-4621).

Exit codes and writes are as before.

## Files Changed

- `Services/Merge/PullRequestMerge.Landing.cs`
- `DynaDocs.Tests/Merge/`: `ReconcileTests.cs`, `MergeTwoParentTests.cs`
- this entry

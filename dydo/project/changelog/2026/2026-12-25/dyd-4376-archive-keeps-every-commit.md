---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4376 - dydo archive keeps every commit it lets go of

## Summary

`dydo archive clean` deleted a branch with no changes left to merge, such as a squash-merged one, and kept none of its commits. Every commit that
`dydo archive` takes the last name from is now in an entry, and `dydo archive restore` brings it back.

- What holds a commit is judged as things stand when the whole run is over: the branches it leaves, the tags and origin's default branch. A branch the run
  deletes no longer counts, nor does the copy of another branch of origin, which goes once origin drops that branch.
- `archive clean` reads both commits of each log line, as git's garbage collection does, and the logs of a worktree's private refs.
- `archive clean` no longer prunes the copies of origin's branches.
- `archive branch` and `archive worktree` also keep what the local copy of the remote branch and its log name, since git deletes both with the branch.

Users see more entries: one for each squash-merged branch `archive clean` deletes. Such an entry holds no files, only a ref to the commits, for 90 days.

## Files Changed

- `Services/CommitHolders.cs`, `Services/RefLog.cs`, `Services/WorktreeWork.cs`, `Services/WorktreeCleaner.cs`, `Services/MergedBranchJudge.cs`,
  `Services/SafeDeleteHistory.cs`, `Services/SafeDeleteService.cs`, `Models/SafeDeleteManifest.cs`
- `DynaDocs.Tests/Machine/Clean/CleanCommitTests.cs`, `CleanBranchTests.cs` and `DynaDocs.Tests/Integration/Archive/ArchiveCommitTests.cs`
- `dydo/reference/dydo-commands-archive-clean.md`, `dydo/reference/dydo-commands-worktrees.md` and their `Scaffold/` copies

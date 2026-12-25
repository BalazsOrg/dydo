---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4376 - dydo archive loses no commit, no file and no copy without saying so

## Summary

`dydo archive clean` deleted a branch with no changes left to merge, such as a squash-merged one, and kept none of its commits. Every commit that
`dydo archive` takes the last name from is now in an entry, and `dydo archive restore` brings it back.

- What holds a commit is judged as things stand when the whole run is over: the branches it leaves, the tags and origin's default branch. A branch the run
  deletes no longer counts, nor does the copy of another branch of origin, which goes once origin drops that branch.
- `archive clean` reads both commits of each log line, as git's garbage collection does, and the logs of a worktree's private refs.
- `archive clean` no longer prunes the copies of origin's branches.
- `archive branch` and `archive worktree` also keep what the local copy of the remote branch and its log name, since git deletes both with the branch.

- An ignored file in a folder named `bin`, `obj`, `node_modules` or `.vs` was dropped without a word, also from tracked source (DYD-4424). Such a folder is build output now only
  when git ignores it as a folder and nothing in it is tracked, and the worktree's line names it.
- The size cap no longer removes an entry (DYD-3831). One entry larger than `clean.archiveSizeCapMb` used to push out every older copy and then went itself.
  Now a worktree whose work would pass the cap stays, its line says what is large and how to go on, and entries go only when their time is over.
- A folder named `.git` that is no repository, an unfinished merge of notes and a private ref that names no commit keep the worktree. A commit that only the log of a submodule or clone names is named as `NOT KEPT`.

Users see more entries: one for each squash-merged branch `archive clean` deletes. Such an entry holds no files, only a ref to the commits, for 90 days.

## Upgrade steps

1. If `dydo archive clean` says the archive has no room, raise `clean.archiveSizeCapMb` in `dydo.json`, commit or move the files it names, or use `dydo archive worktree <path>`.

## Files Changed

- `Services/CommitHolders.cs`, `Services/RefLog.cs`, `Services/WorktreeWork.cs`, `Services/WorktreeCleaner.cs`, `Services/MergedBranchJudge.cs`,
  `Services/BuildOutput.cs`, `Services/CleanWarning.cs`, `Services/ArchivePlan.cs`, `Services/NestedRepositories.cs`, `Services/InnerRepository.cs`, `Services/UncommittedArchive.cs`,
  `Services/ArchiveCleanup.cs`, `Services/SafeDeleteRepository.cs`, `Models/CleanConfig.cs`,
  `Services/SafeDeleteHistory.cs`, `Services/SafeDeleteService.cs`, `Models/SafeDeleteManifest.cs`
- `DynaDocs.Tests/Machine/Clean/CleanCommitTests.cs`, `CleanNothingUnsaidTests.cs`, `CleanRetentionTests.cs`, `CleanBranchTests.cs` and `DynaDocs.Tests/Integration/Archive/ArchiveCommitTests.cs`
- `dydo/reference/dydo-commands-archive-clean.md`, `dydo/reference/dydo-commands-worktrees.md`, their `Scaffold/` copies and `dydo/reference/configuration.md`

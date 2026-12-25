---
area: project
type: changelog
date: 2026-12-23
---

# DYD-1261 - One dydo archive command, with dydo clean folded in

## Summary

`dydo archive` is the one command for removing branches and worktrees safely, with one archive, one list, one restore and
one cleanup. The job of `dydo clean` is now
[dydo archive clean](../../../../reference/dydo-commands-archive-clean.md#dydo-archive-clean); the old name still works and says so.

- `dydo archive restore <id>` now restores uncommitted work, the entries `dydo clean` made before included. Those stay where
  they are until their 90 days are over; nothing is moved.
- The old `dydo clean` removed some work without a copy, or with one that did not come back. All of this is archived now, and an entry is
  rebuilt and compared before anything is removed: commits nothing else held (a detached HEAD, one behind a stale remote-tracking ref, one only the
  worktree's log or the log of a deleted branch names), a staged version under a newer working one, edits hidden by `skip-worktree` or `assume-unchanged`, files ignored one by one
  such as `.env`, and the exact bytes of files Git converts.
- The default branch stays. Before, `dydo archive branch master` deleted it in a repository with no remote while the main checkout stood on another branch, and
  `dydo clean` deleted the local one with a worktree on it.
- A worktree that contains another registered worktree, or a submodule or clone holding work its remotes lack or with a linked worktree of its own elsewhere, is refused; before, that went with it
  unless a submodule's own status or remote-tracking refs showed it. What a submodule ignores is named as `NOT KEPT`.
- The fetch before the branches are judged writes only `refs/remotes/origin/`. Before, `dydo clean` followed the user's own fetch settings with `--prune`: in a mirror or
  a bare clone that deleted every branch never pushed, and with `fetch.pruneTags` or a notes setting local tags or notes.
- One run holds the archive at a time.
- A refused restore leaves nothing behind (DYD-3407). Before, a restore refused for changed shared Git settings left its
  branch and worktree, so the retry collided.
- A refused T3 worktree is named in one line: path, branch and reason.

## Upgrade steps

Nothing has to change for scripts to keep working. To move to the new name:

1. Replace `dydo clean <worktree>` with `dydo archive clean <worktree>`, `dydo clean --all` with `dydo archive clean --all`
   and `dydo clean --archive` with `dydo archive list`. The arguments are the same, and a removed worktree's line reads as before; the new list has its own format.
2. Restore old and new entries with `dydo archive restore <id>` instead of `git apply` by hand. The changes of an old entry come back staged,
   because it does not say what was staged, and a file it lists but holds no change for is named as `NOT RESTORED`. It never held line endings or `ident` text as they were, nor hidden edits.
3. Expect new refusals: a worktree in the middle of a merge, rebase or bisect, with unresolved conflicts, with another worktree inside, or a
   repository holding work its remotes lack, or under any folder T3's settings name. `--all` skips one whose folder is missing. A second
   run at the same time exits 2. A worktree with submodules or clones inside needs their remotes to answer.
   `archive branch` and `archive worktree` refuse a branch that is or may be the default of this repository or any of its remotes, and every branch while nothing tells
   which one is. The refusal says what names the branch and how to change that; where nothing does, settle it once with
   `git config --local init.defaultBranch <name>`. `archive clean` keeps such a branch. All three ask every remote which branch is its default, so remove remotes that are gone.
4. Every `dydo archive clean`, and every `branch` or `worktree` run that succeeds, now applies `clean.archiveSizeCapMb` to uncommitted-work entries, not only `dydo clean`, and never to one
   younger than a day.
5. A folder ignored as a whole is still not archived by `clean`. The `WARNING:` names it as `NOT KEPT`; use
   `dydo archive worktree <path>` when it matters.
6. A path that differs from the registered worktree's only in letter case is refused where the file system tells the two apart (DYD-1821).

## Files Changed

- `Commands/ArchiveCommand.cs`, `Commands/CleanCommand.cs`, `Commands/HelpCommand.cs`
- `Services/Uncommitted*.cs`, `Services/ArchiveCleanup.cs`, `Services/ArchiveFailure.cs`, `Services/RestoreUndo.cs`,
  `Services/WorktreeCleaner.cs`, `Services/WorktreeWork.cs`, `Services/NestedRepositories.cs`, `Services/InnerRepository.cs`, `Services/WorktreeEntry.cs`, `Services/ArchivePlan.cs`,
  `Services/MergedBranchJudge.cs`, `Utils/PathContainment.cs`; `Services/CleanArchive.cs` and `Services/SubmoduleWork.cs` are gone
- `Services/SafeDelete*.cs`; restore and proof moved to their own files for the size limit
- `Models/Uncommitted*.cs`, `Serialization/SafeDeleteJsonContext.cs`
- `DynaDocs.Tests/Machine/Clean/` and `DynaDocs.Tests/Integration/Archive/`
- `dydo/reference/`, its `Scaffold/` copies, the two guides that named `dydo clean`, and this entry

---
area: project
type: changelog
date: 2026-12-23
---

# DYD-1261 - One dydo archive command, with dydo clean folded in

## Summary

`dydo archive` is the one command for removing branches and worktrees safely, with one archive, one list, one restore and
one cleanup. The job of `dydo clean` is now
[dydo archive clean](../../../../reference/dydo-commands-worktrees.md#dydo-archive-clean); the old name still works and says so.

- `dydo archive restore <id>` now restores uncommitted work, the entries `dydo clean` made before included. Those stay where
  they are until their 90 days are over; nothing is moved.
- The old `dydo clean` removed some work without a copy: commits on a detached HEAD that no ref held, a staged version under a newer
  working one, edits hidden by `skip-worktree` or `assume-unchanged`, and files whose diff the user's Git
  configuration converted. All are archived now, and each copy is proved before anything is removed.
- One run holds the archive at a time.
- A refused restore leaves nothing behind (DYD-3407). Before, a restore refused for changed shared Git settings left its
  branch and worktree, so the retry collided.
- A refused T3 worktree is named in one line: path, branch and reason.

## Upgrade steps

Nothing has to change for scripts to keep working. To move to the new name:

1. Replace `dydo clean <worktree>` with `dydo archive clean <worktree>`, `dydo clean --all` with `dydo archive clean --all`
   and `dydo clean --archive` with `dydo archive list`. Arguments, stdout lines and exit codes are the same; the new list has its own format.
2. Restore old and new entries with `dydo archive restore <id>` instead of `git apply` by hand.
3. Expect new refusals: a worktree in the middle of a merge, rebase or bisect, or with unresolved conflicts, is skipped, a worktree under any folder T3's
   settings name counts as T3's, and a second run at the same time exits 2.
4. Every real `dydo archive` run now also applies `clean.archiveSizeCapMb` to uncommitted-work entries, not only `dydo clean`.
5. Ignored files outside dydo's evidence folders, such as a local `.env`, are still not archived by `clean`. Use
   `dydo archive worktree <path>` for a worktree whose every file matters.

## Files Changed

- `Commands/ArchiveCommand.cs`, `Commands/CleanCommand.cs`, `Commands/HelpCommand.cs`
- `Services/Uncommitted*.cs`, `Services/ArchiveCleanup.cs`, `Services/ArchiveFailure.cs`, `Services/RestoreUndo.cs`,
  `Services/WorktreeCleaner.cs`, `Services/WorktreeEntry.cs`, `Services/ArchivePlan.cs`; `Services/CleanArchive.cs` is gone
- `Services/SafeDelete*.cs`; restore and proof moved to their own files for the size limit
- `Models/Uncommitted*.cs`, `Serialization/SafeDeleteJsonContext.cs`
- `DynaDocs.Tests/Machine/Clean/` and `DynaDocs.Tests/Integration/Archive/`
- `dydo/reference/`, its `Scaffold/` copies, the two guides that named `dydo clean`, and this entry

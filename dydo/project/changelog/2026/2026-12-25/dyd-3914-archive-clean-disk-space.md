---
area: project
type: changelog
date: 2026-12-25
---

# DYD-3914 - dydo archive clean says up front when the disk has no room for its copy

## Summary

`dydo archive clean` copies files that Git ignores one by one, build products such as `*.o` among them. It now compares their size with the free space on the disk first, in a dry run too.
A worktree whose work does not fit stays, and its line gives both sizes. Before, the copy failed part way; nothing was lost then either.

**Two exit codes change.** With `--all`, such a worktree was a `failed` line and exit `2`; it is now a `skipped` line and
exit `0`. A `--dry-run` that names the worktree said `would archive and remove` and exited `0`; it now says `skipped` and
exits `2`, as a real run that names it does.

## Files Changed

- `Services/WorktreeCleaner.cs`, `Services/UncommittedArchive.cs` and `DynaDocs.Tests/Integration/Archive/ArchiveCleanSpaceTests.cs`
- `dydo/reference/dydo-commands-archive-clean.md` and its `Scaffold/` copy

---
area: project
type: changelog
date: 2026-12-25
---

# DYD-3914 - dydo archive clean says up front when the disk has no room for its copy

## Summary

`dydo archive clean` copies files that Git ignores one by one, build products such as `*.o` among them. It now compares their size with the free space on the disk first, in a dry run too.
A worktree whose work does not fit stays, and its line gives both sizes. Before, the copy failed part way; nothing was lost then either.

## Files Changed

- `Services/WorktreeCleaner.cs`, `Services/UncommittedArchive.cs` and `DynaDocs.Tests/Integration/Archive/ArchiveCleanSpaceTests.cs`
- `dydo/reference/dydo-commands-archive-clean.md` and its `Scaffold/` copy

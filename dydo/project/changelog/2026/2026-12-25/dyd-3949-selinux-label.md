---
area: project
type: changelog
date: 2026-12-25
---

# DYD-3949 - dydo archive worktree accepts files that carry an SELinux label

## Summary

On a system with SELinux, such as Fedora, every file has a label, and `dydo archive worktree` took it for the user's own metadata and refused every worktree. The label no longer counts.
It is not recorded: the system labels a restored file by its own policy, so a label set by hand with `chcon` does not come back. Any other extended attribute still refuses.

Not yet run on a machine with SELinux.

## Files Changed

- `Services/SafeDeleteFiles.cs` and `DynaDocs.Tests/Integration/Archive/ArchiveSystemLabelTests.cs`
- `dydo/reference/dydo-commands-worktrees.md` and its `Scaffold/` copy

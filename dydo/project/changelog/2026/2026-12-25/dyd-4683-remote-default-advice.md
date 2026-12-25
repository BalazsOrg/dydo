---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4683 - dydo archive says how to name the default branch of a remote that is away

## Summary

While a remote whose default branch was never known here does not answer, `dydo archive branch` and `archive worktree` refuse every branch. When that remote's fetch setting takes every branch and the
refused branch has no copy from it here, the refusal now names a way on that needs no connection: `git remote set-head <remote> <branch>`. The reference says so too, and that an askpass program or credential helper of your own can still ask during a call to a remote.

## Files Changed

- `Services/SafeDeleteRepository.cs`, `Services/RemoteGit.cs`, `Services/WorktreeCleaner.cs` and `Services/MergedBranchJudge.cs`
- `DynaDocs.Tests/Integration/Archive/ArchiveProtectionTests.cs` and `DynaDocs.Tests/Machine/Clean/CleanBranchTests.cs`
- `dydo/reference/dydo-commands-worktrees.md` and its `Scaffold/` copy

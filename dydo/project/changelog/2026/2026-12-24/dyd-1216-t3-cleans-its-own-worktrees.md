---
area: project
type: changelog
date: 2026-12-24
---

# DYD-1216 - T3 cleans up its own worktrees, and dydo says so

## Summary

No agent should ever ask the user to delete a worktree. On a worktree in T3's folder, `dydo archive worktree`, `dydo archive clean` and
the former `dydo clean` now change nothing and answer that T3 cleans it up by itself, instead of refusing.
See [dydo archive](../../../../reference/dydo-commands-worktrees.md#dydo-archive).

- The answer comes before every other check, so it is the same from inside the worktree, for a locked one, and while T3's settings cannot be read.
- It says so when the worktree has uncommitted changes, which T3 keeps.
- `--all` gives the number of T3 worktrees in one line.
- `dydo archive branch` still refuses a branch that a T3 worktree has checked out, and now says that T3 cleans the worktree up (DYD-4227).

## Upgrade steps

1. A script that reads the exit code: a named T3 worktree now exits `0` with nothing archived or removed; it was `2`.
2. Check that T3's own cleanup is on, in T3 under **Settings → Worktrees → Cleanup**. T3 ships it switched off.

## Files Changed

- `Services/T3Worktrees.cs`, `Services/T3Claim.cs`, `Services/ISafeDeleteT3Policy.cs`, `Services/SafeDeleteT3Policy.cs`,
  `Services/SafeDeleteRepository.cs`, `Services/SafeDeleteService.cs`, `Services/WorktreeCleaner.cs`
- `DynaDocs.Tests/Integration/Archive/ArchiveProtectionTests.cs`, `DynaDocs.Tests/Machine/Clean/CleanTargetTests.cs`
- The working-tree standard and the two archive reference pages with their `Scaffold/` copies, the statechart's README and the archive feature map

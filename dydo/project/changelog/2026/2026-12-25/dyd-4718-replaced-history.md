---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4718 - dydo archive clean follows no git replace and no grafts when it decides what is merged

## Summary

A `git replace --graft`, or a line in the long deprecated `.git/info/grafts`, can make origin's default branch seem to contain a commit that was never pushed. `dydo archive clean` believed it: it deleted the
branch as merged, or removed a detached worktree, with no warning and no archive entry. Once the replacement was dropped, nothing named the commit any more.

What is merged, and what still holds a commit, is now read from the commits as they were written, as origin has them. A branch that a replacement only makes look unmerged goes now too.

## Files Changed

- `Services/GitRunner.cs`, `Services/MergedBranchJudge.cs` and `Services/CommitHolders.cs`
- `DynaDocs.Tests/Machine/Clean/CleanReplacedHistoryTests.cs` and `CleanShallowBaseTests.cs`
- `dydo/reference/dydo-commands-archive-clean.md` and its `Scaffold/` copy

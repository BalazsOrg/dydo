---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4722 - dydo archive clean follows no grafts of a clone inside a worktree

## Summary

A line in the `.git/info/grafts` of a submodule or clone inside a worktree could make a commit there look pushed when it was not. `dydo archive clean` then removed the worktree, and the clone with the
only copy of the commit went with it. What such a repository holds is now read from its commits as they were written, so the worktree stays and its line names the repository.

The reference now names a limit of `dydo archive restore`: an entry made while `git replace` gave HEAD other files needs that replacement to be there again.

## Files Changed

- `Services/InnerRepository.cs` and `DynaDocs.Tests/Machine/Clean/CleanReplacedHistoryTests.cs`
- `dydo/reference/dydo-commands-archive-clean.md` and its `Scaffold/` copy

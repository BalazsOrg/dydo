---
area: project
type: changelog
date: 2026-12-29
---

# DYD-5242 - A finished rebase no longer keeps a worktree

## Summary

When a rebase stopped at a conflict in its last commit and was then finished, `dydo archive clean` refused the worktree for good and
said to finish or abort an operation that was over. Git leaves the file `REBASE_HEAD` behind there, and dydo took it for a rebase under
way. It now goes by `rebase-merge` and `rebase-apply`, which Git keeps for as long as a rebase or `git am` runs. The same goes for
submodules and clones inside the worktree. A rebase that is still running keeps the worktree as before.

## Files Changed

- `Services/SafeDeleteRepository.cs`
- `DynaDocs.Tests/Machine/Clean/CleanUnseenWorkTests.cs`

---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4670 - dydo archive clean recognises a squash-merged branch in a shallow clone

## Summary

In a shallow clone, `dydo archive clean` kept every squash-merged and rebase-merged branch, with `the squash check failed: error: Could not read`. It now deletes one that changes nothing origin lacks,
as in a full clone. It fetches no more history for that. When the clone lacks history the check needs, the branch stays and the line names `git fetch --unshallow origin`.

This needs Git 2.40 or later; with an older one such a branch stays, as before.

## Files Changed

- `Services/MergedBranchJudge.cs`, `Services/AutomaticMerge.cs` and `DynaDocs.Tests/Machine/Clean/CleanSquashCheckTests.cs`
- `dydo/reference/dydo-commands-archive-clean.md` and its `Scaffold/` copy

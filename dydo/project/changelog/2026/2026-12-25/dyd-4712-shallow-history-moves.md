---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4712 - dydo archive clean notices a fetch that changes a shallow clone during its check

## Summary

A `git fetch --deepen` or `--depth` in the same milliseconds as the squash check of [DYD-4670](./dyd-4670-shallow-squash-check.md) could make `dydo archive clean` delete a branch in a shallow clone that was not merged.
Its commits were archived, so `dydo archive restore` brought them back. Now the branch stays when the end of the clone's history changed during the check, and the line says so.

The reference now says that the check needs Git 2.40 in a shallow clone.

## Files Changed

- `Services/MergedBranchJudge.cs`, `DynaDocs.Tests/Machine/Clean/CleanShallowBaseTests.cs` and `CleanSquashCheckTests.cs`
- `dydo/reference/dydo-commands-archive-clean.md` and its `Scaffold/` copy

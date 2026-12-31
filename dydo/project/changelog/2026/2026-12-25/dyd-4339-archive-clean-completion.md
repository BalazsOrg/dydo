---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4339 - Completion offers archive clean, and the working-tree standard states today's cleanup

## Summary

Shell completion after `dydo archive` now offers `clean`. The former name `dydo clean` is still listed among the top-level
commands, as help and the README list it.

The [Working-Tree Standard](../../../../guides/working-tree-standard.md) now says how long each kind of archive entry is
kept, 30 days or 90, and that a `dydo archive clean` run purges expired entries too.

## Files Changed

- `Services/CompletionProvider.cs`, `DynaDocs.Tests/Machine/CompletionsTests.cs`
- `dydo/guides/working-tree-standard.md` with its `Scaffold/` copy, and this entry

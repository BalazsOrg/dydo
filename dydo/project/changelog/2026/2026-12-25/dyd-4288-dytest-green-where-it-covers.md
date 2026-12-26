---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4288 - Three more pages say when a merge needs DYTEST's green

## Summary

`dydo merge` asks for DYTEST's green only when a pull request changes source that the project has DYTEST cover.
The working-tree standard, the glossary and the work model have said so since
[DYD-3496](../2026-12-24/dyd-3496-merge-asks-dytest.md). Getting started, the task lifecycle and the README's
diagram still said that every merge has one. They are corrected.

## Files Changed

- `README.md`, `dydo/guides/getting-started.md` and `dydo/understand/task-lifecycle.md`

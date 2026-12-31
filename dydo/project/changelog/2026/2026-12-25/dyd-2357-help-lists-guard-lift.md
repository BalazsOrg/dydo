---
area: project
type: changelog
date: 2026-12-25
---

# DYD-2357 - dydo help lists guard lift

## Summary

`dydo help` did not list [`dydo guard lift`](../../../../reference/dydo-commands-guard.md#dydo-guard-lift),
the command that opens a protected file for writing. It does now, and the
[guard glossary](../../../../glossary-guard.md#protected) names it too.

The command's reference now says how far a lift reaches outside Git: each project keeps its own record, so a lift there
holds for that project alone. Nothing in the command changed.

## Files Changed

- `Commands/HelpCommand.cs` and `DynaDocs.Tests/Docs/IndexGraphHelpTests.cs`
- `dydo/glossary-guard.md`, `dydo/reference/dydo-commands-guard.md` and this entry

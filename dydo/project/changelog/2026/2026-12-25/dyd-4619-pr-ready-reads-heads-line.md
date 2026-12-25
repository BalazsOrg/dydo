---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4619 - `dydo pr-ready` checks the PASS line for HEAD

## Summary

`dydo pr-ready --body` called a body ready when the PASS line for HEAD named no Review ticket and an earlier round's line
did. `dydo merge` starts at the head and refuses such a body. `pr-ready` now reports the line for HEAD.

[dydo pr-ready](../../../../reference/dydo-commands-delivery.md#dydo-pr-ready) has the rules.

## Files Changed

- `Commands/PrReadyCommand.cs`
- `DynaDocs.Tests/Integration/GuardRoutes/GuardRoutesPrReadyBodyTests.cs`
- `dydo/reference/dydo-commands-delivery.md` with its `Scaffold/` copy, and this entry

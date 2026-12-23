---
area: project
type: changelog
date: 2026-12-23
---

# DYD-1207 - The guard's refusals name `dydo merge`'s route into the default branch

## Summary

The guard's refusals said a two-way PR's way into the default branch was not built yet. They now say what
[`dydo merge` lands there](../../../../reference/dydo-merge-into-master.md) and what waits for the user's
click. No block changed: the guard already passed `dydo merge`, and still refuses the other merges and pushes
it refused before. New tests hold a raw merge or push refused behind `dydo merge` on the same line. The guard's page now names five raw
API writes to a branch that it has never read.

## Files Changed

- `Commands/GuardCommand.MergeRoutes.cs`
- `DynaDocs.Tests/Integration/GuardRoutes/GuardRoutesBesideDydoMergeTests.cs`
- `dydo/understand/guard-system-enforcement.md`, both copies of `dydo-commands-core.md` and this entry

---
area: project
type: changelog
date: 2026-12-25
---

# DYD-3842 - `dydo pr-ready` reports a PASS line that names no Review ticket

## Summary

`dydo pr-ready --body` called a body ready whose PASS line had no `review` field, or one that names no single ticket.
`dydo merge` refuses such a line, so the mistake showed only at the merge. `pr-ready` now reports it, and the form it
prints shows the field: `PASS - rubric/type: code; candidate <SHA>; base <SHA>; review <Review ticket link>`.

It still checks the form only and does not read Linear. A line for another commit, such as an earlier round's, does not
count against a good one.

[dydo pr-ready](../../../../reference/dydo-commands-delivery.md#dydo-pr-ready) has the rules.

## Files Changed

- `Commands/PrReadyCommand.cs`
- `DynaDocs.Tests/Integration/GuardRoutes/`: `GuardRoutesPrReadyBodyTests.cs`, `GuardRoutesPrReadyTreeTests.cs`
- `dydo/reference/dydo-commands-delivery.md` with its `Scaffold/` copy, and this entry

---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4619 - `dydo pr-ready` checks the PASS line for HEAD

## Summary

This completes [DYD-3842](./dyd-3842-pr-ready-review-field.md) in the same release, and for the release notes the two are
one change. dydo 4.0.0's `pr-ready` did not read the `review` field at all. As `dydo merge` does, `pr-ready` now starts at
the head: a PASS line for HEAD that names no Review ticket is reported, even when an earlier round's line names one.

**A body that 4.0.0 called ready can now be refused.** A key in the `review` field of a review line names the Review,
so it no longer counts as the ticket the body must name. Anywhere else in the body a key counts, below the review line
too. `--opening` is as before (DYD-4651).

[dydo pr-ready](../../../../reference/dydo-commands-pr-ready.md#dydo-pr-ready) has the rules.

## Files Changed

- `Commands/PrReadyCommand.cs`, `Services/Merge/IndependentReview.cs`
- `DynaDocs.Tests/Integration/GuardRoutes/GuardRoutesPrReadyBodyTests.cs`
- `dydo/reference/dydo-commands-delivery.md` with its `Scaffold/` copy, and this entry

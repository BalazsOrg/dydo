---
area: project
type: changelog
date: 2026-12-23
---

# DYD-2274 and DYD-2504 - The PR guard says how to get past another checkout

## Summary

The [PR-ready check](../../../../understand/guard-system-enforcement.md#also-enforced) allows and
refuses the same calls as before; two of its refusals now say what clears them. A call that names no
branch, such as `gh pr ready NUMBER`, checks the call's own checkout, and its refusal says to name the
branch, which checks the worktree holding it (DYD-2274). A checkout strictly behind its upstream, such
as an earlier agent's worktree that still holds the PR's branch, gets the exact fast-forward command
(DYD-2504). `dydo pr-ready` prints the same command.

## Files Changed

- `Commands/GuardCommand.PrReady.cs` and `Services/PrReadyCheck.cs`
- `DynaDocs.Tests/Integration/GuardRoutes/GuardRoutesPrOtherCheckoutTests.cs`
- `dydo/understand/guard-system-enforcement.md` and this entry

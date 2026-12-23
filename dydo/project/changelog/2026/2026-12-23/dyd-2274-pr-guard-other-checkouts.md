---
area: project
type: changelog
date: 2026-12-23
---

# DYD-2274 and DYD-2504 - The PR guard and other checkouts

## Summary

The [PR-ready check](../../../../understand/guard-system-enforcement.md#also-enforced) refused two
calls that were safe or had a working form. `gh pr create --head BRANCH` and `gh pr ready BRANCH` no
longer stop at an earlier agent's clean worktree that is only behind the pushed branch; the guard
prints a `NOTICE` instead (DYD-2504). `gh pr ready NUMBER` from a checkout that does not hold the PR's
branch is still refused, because the check asks GitHub nothing, but the refusal now says to name the
branch, which checks the worktree that holds it (DYD-2274). A checkout that is dirty, ahead, diverged
or without an upstream still refuses the call, and so does the call's own checkout when it is behind.

## Files Changed

- `Commands/GuardCommand.PrReady.cs` and `Services/PrReadyCheck.cs`
- `DynaDocs.Tests/Integration/GuardRoutes/GuardRoutesPrOtherCheckoutTests.cs`
- `dydo/understand/guard-system-enforcement.md` and this entry

---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4103 - The guard gives a true reason when a named checkout won't do

## Summary

A pull request in another repository is opened from that repository's checkout, named with `env -C`. When the guard refuses
the folder it says why, and two of those reasons could be untrue. Only the wording changed. What the guard allows and refuses
is the same. See [the PR-ready check](../../../../understand/guard-system-enforcement.md).

- A file, or a folder under one you cannot enter, was said not to exist. It now "is not a folder the guard can find".
- A clone that git cannot open was said to have no origin. It now "is a folder where git reads no origin that names a
  repository".

## Upgrade steps

None.

## Files Changed

- `Commands/GuardCommand.PrReady.cs`
- `DynaDocs.Tests/Integration/GuardRoutes/GuardRoutesPrOtherRepositoryTests.cs`

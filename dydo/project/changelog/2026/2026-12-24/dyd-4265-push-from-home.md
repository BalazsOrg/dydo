---
area: project
type: changelog
date: 2026-12-24
---

# DYD-4265 - A push from `~/clone` is judged in that folder

## Summary

The guard refuses an agent's `git push` that updates the default branch. It missed one whose folder was named
through the home or the current folder, such as `git -C ~/clone push`, because it looked for a folder literally
called `~/clone`. It now expands `~`, `$HOME`, `${HOME}`, `$PWD` and `${PWD}` as the shell does with the quoting
used, and judges the push there. A push to a feature branch written that way still passes. A folder named through
any other variable or a substitution is still not judged, and the
[guard guide](../../../../understand/guard-system-enforcement.md#also-enforced) lists that as an accepted residual.

## Files Changed

- `Services/PlainExpansion.cs`, new
- `Services/PrCallScanner.MergeRoutes.cs` and `Commands/GuardCommand.MergeRoutes.cs`
- `DynaDocs.Tests/Integration/GuardRoutes/GuardRoutesPushFolderTests.cs`
- `.github/workflows/ci.yml`: that class added to `GUARD_CLASSES`
- `dydo/understand/guard-system-enforcement.md` and this entry

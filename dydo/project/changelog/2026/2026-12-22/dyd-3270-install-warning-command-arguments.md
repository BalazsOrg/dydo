---
area: project
type: changelog
date: 2026-12-22
---

# DYD-3270 - Install warnings follow package arguments past redirects

## Summary

The [install warning](../../../../understand/guard-system-nudges.md) now reads command words.
A package after a redirect triggers the first warning, and a quoted test name containing
`install` stays quiet. Store and cache options have the same effect with either separator.
Quoted numeric paths stay arguments next to redirects. A brace list or a leading option
whose value is uncertain can no longer clear a matching install warning (DYD-3676).
The stored pattern and adoption rules stay unchanged.

## Files Changed

- `Services/InstallCommandAnalysis.cs` and `Services/ConfigFactory.cs`
- `Commands/GuardCommand.cs`, `Commands/GuardCommand.Nudges.cs`, `Commands/GuardCommand.Paths.cs`
  and `Commands/GuardCommand.Shell.cs`. The last two hold existing methods moved for the file limit.
- `DynaDocs.Tests/Services/InstallNudgeTests.cs`
- `dydo/understand/guard-system-nudges.md` and this entry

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
The guard checks for missing arguments before clearing a warning (DYD-3676, DYD-3679).
This covers quoted numeric paths beside here-strings, numbers before combined output
redirects, brace lists and npm flags with explicit Boolean values.
The guard also keeps a warning when a glob or variable could change the arguments
(DYD-3681). A double-quoted plain variable stays one argument in Bash, so
`npm ci --cache "$HOME/.npm"` stays quiet (DYD-3684). Adjacent redirects such as `npm ci 2>&1>build.log` leave the restore quiet
and a trailing package visible (DYD-3682). A `~` path or a leading `NAME=$VALUE` keeps a
restore quiet. `yarn global add` and `yarn workspace <name> add` now warn, and so do
`dotnet package add`, `dotnet package update`, `dotnet tool exec` and `dnx` (DYD-3684).
The check stops accidents and is best effort. The guide lists what it knowingly misses.
The stored pattern and adoption rules stay unchanged. A project whose `dydo.json` holds the current
default gets all of this without an edit. A copy of an older default, such as the one 3.6.0 shipped,
keeps its plain regex: `dotnet package add` stays silent and some locked restores still warn. Its
owner gets the new behavior by replacing that pattern with the current default.

## Files Changed

- `Services/InstallCommandAnalysis.cs` and `Services/ConfigFactory.cs`
- `Commands/GuardCommand.cs`, `Commands/GuardCommand.Nudges.cs`, `Commands/GuardCommand.Paths.cs`
  and `Commands/GuardCommand.Shell.cs`. The last two hold existing methods moved for the file limit.
- `DynaDocs.Tests/Services/InstallNudgeTests.cs`
- `dydo/understand/guard-system-nudges.md` and this entry

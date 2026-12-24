---
area: project
type: changelog
date: 2026-12-24
---

# DYD-4236 - dydo starts installed programs from PATH only

## Summary

dydo used to start `git`, `gh`, `dytest`, the configured test runner and the browser opener by their bare names. .NET,
and Windows itself, look for a bare name in the current folder first. A repository that held a runnable file called
`git` could so get it run, with the user's rights, by anyone who ran dydo with that folder as the current one, and dydo
believed its answers. The guard was affected too, for the calls where it asks git.

dydo now searches PATH alone, and passes over an empty or relative entry in it. A program that is not on PATH gives the
same message as before.

A `testing.runner` that is a bare name of a file in the project's own root has to become a path, such as `./run.sh`.

`dydo archive` still starts `gh` the old way; that is DYD-4235.

## Files Changed

- `Utils/InstalledProgram.cs`, and its callers `Services/GitRunner.cs`, `Services/Merge/GhApi.cs`,
  `Commands/TestCommand.cs`, `Commands/GapCheckCommand.cs`, `Services/Map/BrowserLauncher.cs` and
  `Services/Statechart/StatechartPrerequisites.cs`
- `DynaDocs.Tests/Services/InstalledProgramTests.cs`, `InstalledProgramWindowsTests.cs`, and the Windows tests CI runs in
  `DynaDocs.Tests/coverage/dotnet-platforms.json`
- `dydo-commands-utilities.md` in `dydo/` and `Scaffold/`, and this entry

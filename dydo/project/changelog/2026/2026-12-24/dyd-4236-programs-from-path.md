---
area: project
type: changelog
date: 2026-12-24
---

# DYD-4236 - dydo starts installed programs from PATH only

## Summary

dydo used to start `git`, `gh`, `dytest`, the configured test runner and the browser opener by their bare names. .NET,
and Windows itself, look for a bare name beside dydo's own file and in the current folder before PATH. A repository that
held a runnable file called `git` could so get it run, with the user's rights, by anyone who ran dydo with that folder
as the current one, and dydo believed its answers. The guard was affected too, for the calls where it asks git.

dydo now searches PATH alone. It passes over an empty or relative entry, and one it cannot run, such as the broken link
a removed tool leaves. A program that is not on PATH is still reported by the same command in the same place; the reason
now reads `no git on PATH`. A program that lies only beside dydo's own file, or on Windows only in a system folder that
PATH does not name, is no longer found.

A `testing.runner` that is a bare name of a file in the project's own root has to become a path, such as `./run.sh`. The
error says so.

The guard now refuses a `git push` and a call that opens a pull request when git cannot start at all. Before, it took
that for "not a repository" and let the call through.

## Files Changed

- `Utils/InstalledProgram.cs`, and its callers `Services/GitRunner.cs`, `Services/Merge/GhApi.cs`,
  `Services/SafeDeleteGitHub.cs`, `Commands/TestCommand.cs`, `Commands/GapCheckCommand.cs`,
  `Services/Map/BrowserLauncher.cs` and `Services/Statechart/StatechartPrerequisites.cs`
- the guard: `Services/GitResult.cs`, `Services/PrReadyCheck.cs`, `Commands/GuardCommand.MergeRoutes.cs`,
  `dydo/understand/guard-system-enforcement.md` and `GuardRoutesGitMissingTests.cs`
- `DynaDocs.Tests/Services/InstalledProgramTests.cs`, `InstalledProgramWindowsTests.cs`, and the Windows tests CI runs in
  `DynaDocs.Tests/coverage/dotnet-platforms.json`
- `dydo/reference/configuration.md` and this entry

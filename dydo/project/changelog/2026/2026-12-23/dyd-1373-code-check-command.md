---
area: project
type: changelog
date: 2026-12-23
---

# DYD-1373 - dydo code-check runs the project's check runner

## Summary

`dydo code-check` is the command that runs a project's own check runner, the one `testing.runner` in
its `dydo.json` names. It is `dydo gap-check` under its settled name. Help and shell completion show only
the new name; the [command reference](../../../../reference/dydo-commands-utilities.md#dydo-code-check)
also documents the old one.

`dydo gap-check` stays as a compatibility alias through 4.0.0. It starts the same runner once, with
the same arguments, output, exit code and cancellation. dydo's own error lines start with the name
the caller typed, so a script that reads `gap-check:` still works.

The guard lets sub-agents run `dydo code-check`, as it already lets them run `dydo gap-check`.

## Upgrade steps

None for the command: `dydo gap-check` keeps working through 4.0.0. Changing scripts that call it to
`dydo code-check` is optional in this release.

## Files Changed

- `Commands/CodeCheckCommand.cs` (was `Commands/GapCheckCommand.cs`), `Program.cs`,
  `Commands/DydoRootCommand.cs`, `Commands/HelpCommand.cs` and `Services/CompletionProvider.cs`
- `Commands/GuardCommand.WorkerLane.cs`, `dydo/understand/guard-system-hook.md` and
  `DynaDocs.Tests/Integration/GuardRoutes/GuardRoutesWorkerLaneTests.cs`
- `DynaDocs.Tests/EndToEnd/CodeCheckProcessTests.cs` (was `GapCheckProcessTests.cs`),
  `DynaDocs.Tests/Docs/IndexGraphHelpTests.cs` and `DynaDocs.Tests/Machine/CompletionsTests.cs`
- `README.md`, `npm/README.md`, `dydo/reference/dydo-commands.md`,
  `dydo/reference/dydo-commands-utilities.md`, their `Scaffold/` copies,
  `dydo/reference/configuration.md` and `dydo/reference/coverage-tools-running.md`

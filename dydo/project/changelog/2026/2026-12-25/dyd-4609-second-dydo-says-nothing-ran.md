---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4609 - A second dydo before code-check or test is an error

## Summary

`dydo dydo code-check`, `dydo dydo gap-check` and `dydo dydo test` ran the check in dydo 4.0.0, because the command
tree took them. They now print `nothing ran` and exit `2`: only a command line whose first word is the command reaches
the runner or DYTEST. See [the testing commands](../../../../reference/dydo-commands-utilities.md#testing-command).

## Upgrade steps

1. A script or hook that writes `dydo` twice before `code-check`, `gap-check` or `test`: write it once.

## Files Changed

- `Commands/ForwardedCommand.cs`, `Commands/CodeCheckCommand.cs`, `Commands/TestCommand.cs`
- `DynaDocs.Tests/EndToEnd/ForwardedCommandProcessTests.cs`
- `dydo/reference/dydo-commands-utilities.md` with its `Scaffold/` copy, which states this rule and DYD-4616's since DYD-4706,
  and this entry

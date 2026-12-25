---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4609 - Another word before code-check or test is no longer a failed check

## Summary

A call with another word before the command, such as `dydo run code-check`, ran nothing and exited `1`, the code of a
check that failed. `code-check`, `gap-check` and `test` now print `nothing ran` and exit `2` there. A second `dydo` before
any command is refused since [DYD-4705](./dyd-4705-own-name.md).
See [the testing commands](../../../../reference/dydo-commands-utilities.md#testing-command).

## Files Changed

- `Commands/ForwardedCommand.cs`, `Commands/CodeCheckCommand.cs`, `Commands/TestCommand.cs`
- `DynaDocs.Tests/EndToEnd/ForwardedCommandProcessTests.cs`
- `dydo/reference/dydo-commands-utilities.md` with its `Scaffold/` copy, which states this rule and DYD-4616's since DYD-4706,
  and this entry

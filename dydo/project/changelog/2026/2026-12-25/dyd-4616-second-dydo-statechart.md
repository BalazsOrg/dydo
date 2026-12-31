---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4616 - A statechart call that did not run no longer exits with a verdict

## Summary

A `dydo statechart` call with another word before it, or one that uses `--help` as a value, as in
`dydo statechart --out --help`, ran nothing and exited `1`, the verdict of a model that failed. It now prints
`nothing ran` and exits `2`, and so do `resume` and `install-skill`. A second `dydo` before any command is refused since
[DYD-4705](./dyd-4705-own-name.md). See [dydo statechart](../../../../reference/dydo-commands-utilities.md#dydo-statechart).

## Files Changed

- `Commands/StatechartCommand.cs`, `Commands/ForwardedCommand.cs`
- `DynaDocs.Tests/EndToEnd/ForwardedCommandProcessTests.cs`
- `dydo/reference/dydo-commands-utilities.md` and this entry

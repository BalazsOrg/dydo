---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4616 - A statechart resume that did not run no longer exits 0

## Summary

`dydo dydo statechart resume` and `dydo dydo statechart install-skill` exited `0` with no output and did nothing, and
`0` is the verdict of a model that passed. They now print `nothing ran` and exit `2`, as does
`dydo dydo statechart` with a model, which exited `1`, the verdict of a model that failed. The same holds for a path to
dydo as the first word. See [dydo statechart](../../../../reference/dydo-commands-utilities.md#dydo-statechart).

## Files Changed

- `Commands/StatechartCommand.cs`, `Commands/ForwardedCommand.cs`
- `DynaDocs.Tests/EndToEnd/ForwardedCommandProcessTests.cs`
- `dydo/reference/dydo-commands-utilities.md` and this entry

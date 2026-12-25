---
area: project
type: changelog
date: 2026-12-25
---

# DYD-3890 - Shell completion offers `survey board`

## Summary

`dydo survey ` completed to nothing. It now offers `board`.

The [survey reference](../../../../reference/dydo-commands-linear.md#dydo-survey) also says that `pickable` and
`uncontracted` leave out a ticket labelled `Review` and `Inquisition` that has no parent (DYD-3700).

## Files Changed

- `Services/CompletionProvider.cs`
- `DynaDocs.Tests/Commands/CompletionsCommandTests.cs`, `DynaDocs.Tests/Map/LinearBoard.cs`,
  `DynaDocs.Tests/Map/FakeLinear.cs`
- `dydo/reference/dydo-commands-linear.md` with its `Scaffold/` copy, and this entry

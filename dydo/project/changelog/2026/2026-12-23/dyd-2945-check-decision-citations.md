---
area: project
type: changelog
date: 2026-12-23
---

# DYD-2945 - dydo check validates a decision record's slugs

## Summary

`dydo check` looks up every slug in a decision record's `applies:` and on both sides of its `weighed:`
entries. An unknown slug is an error only when the project's list of principles, axioms and retired
principles is complete and readable; otherwise it is a warning. The
[command reference](../../../../reference/dydo-commands-core.md) says where the lists are read.
This repository's own records produce no finding.

The decision template that `dydo init` writes now asks for `applies:` on every new record and for
`weighed:` on every tension it resolved, whether or not the project keeps principles yet (DYD-2946).

## Files Changed

- `Commands/CheckDocValidator.cs`
- `Services/DecisionCitation.cs`, `Services/DecisionCitationCheck.cs` and `Services/PrincipleList.cs`
- `DynaDocs.Tests/Commands/DecisionCitationTests.cs`
- `Scaffold/dydo/project/decisions/_decisions.md`
- `Scaffold/dydo/reference/dydo-commands-core.md`, `dydo/reference/dydo-commands-core.md` and this entry

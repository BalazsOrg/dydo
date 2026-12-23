---
area: project
type: changelog
date: 2026-12-23
---

# DYD-3850 - dydo check never fails a correct decision record

## Summary

`dydo check` could call a slug unknown although the project declares it, when the project lays out its
principles differently from what `author-principles` prescribes. An unknown slug is now an error only
when dydo reads every part of the index, the axioms and the retired list, and none of them mentions the
slug. In every other case it is a warning that says what dydo could not read.

A slug longer than 100 characters is an entry dydo cannot read. One of 40,000 characters used to
exhaust memory (DYD-3851), and so did thousands of documents sharing one title (DYD-3905).

A list dydo cannot read, such as one with a comment inside, no longer hangs the check when its commas
have a space before them (DYD-3852). The patterns that read the entries now give up after a second, and
the check then warns that the field takes too long to read.

## Files Changed

- `Services/PrincipleList.cs`, `Services/DecisionCitationCheck.cs` and `Services/DecisionCitation.cs`
- `DynaDocs.Tests/Commands/DecisionCitationTests.cs`
- `Scaffold/dydo/reference/dydo-commands-core.md`, `dydo/reference/dydo-commands-core.md` and this entry

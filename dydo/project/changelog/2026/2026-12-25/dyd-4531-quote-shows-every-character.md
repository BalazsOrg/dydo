---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4531 - The quote in a door refusal hides nothing

## Summary

When `dydo merge` refuses a PR body over its door words, it quotes the text around them. Some invisible characters, such
as Unicode's tag characters, stayed in that quote, and a cut could leave half an emoji at its edge. The quote now shows a
space for each invisible character and keeps a character whole.

Two pages promised more than the command does. They now say when a word is quoted, and which parts of a DYTEST profile
dydo reads.

## Files Changed

- `Services/Merge/DoorLine.cs`, and a comment in `Services/Merge/DytestCoverage.cs`
- `DynaDocs.Tests/Merge/MasterRefusalTests.cs`
- `dydo/reference/dydo-merge-into-master.md` and `dydo/reference/dydo-merge-dytest.md` with their `Scaffold/` copies,
  and this entry

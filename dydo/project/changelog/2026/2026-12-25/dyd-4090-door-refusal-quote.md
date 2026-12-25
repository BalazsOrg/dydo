---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4090 - The door refusal always shows the word it is about

## Summary

When a PR's body says one-way, two-way or door where it should not, `dydo merge` refuses it and quotes the line. It
quoted the line's first 100 characters, so a word further on, often in a ticket link, was cut off. The refusal now
quotes the 100 characters around the word, also when it runs over a line end. When the word stands above the door
line, it quotes that word and no longer the door line itself. Characters that would break or reverse the quote show as
spaces. Which bodies are refused has not changed.

[Merging into the default branch](../../../../reference/dydo-merge-into-master.md) has the rule.

## Files Changed

- `Services/Merge/DoorLine.cs`
- `DynaDocs.Tests/Merge/MasterRefusalTests.cs`
- `dydo/reference/dydo-merge-into-master.md` with its `Scaffold/` copy, and this entry

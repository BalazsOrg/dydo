---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4041 - `dydo help` says `dydo merge` reaches the default branch

## Summary

The `dydo help` line for `merge` said a two-way PR can merge "into master"; it now says "into the default branch", which
covers a default branch named `main`. `dydo merge --help` still says "into master or main as the default branch".

## Files Changed

- `Commands/HelpCommand.cs` and this entry

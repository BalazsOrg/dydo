---
area: project
type: changelog
date: 2026-12-23
---

# DYD-4109 - New projects are told how work happens

## Summary

The `AGENTS.md` that `dydo init` writes now has the section "How work happens here", with the same
words as dydo's own `AGENTS.md`. It says that one agent holds one ticket, when a ticket is the right
size, and that every agent on a ticket is its captain. The 4.0.0 skills build on it, and it was held
back until they ship.

`dydo init` still leaves an `AGENTS.md` that already exists as it is. `update-dydo` merges the section
into a project whose `AGENTS.md` came from dydo.

## Files Changed

- `Scaffold/entry-point.md` and this entry

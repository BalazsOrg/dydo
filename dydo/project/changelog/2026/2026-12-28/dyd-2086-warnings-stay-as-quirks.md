---
area: project
type: changelog
date: 2026-12-28
---

# DYD-2086 - The warnings in dydo's old comments stay as one line each

## Summary

dydo's old comments go in 4.0.1. Before that, 72 of them that warn of something outside dydo become one line in the form
`QUIRK(<upstream>): <reason>`, which the comment rule allows. They are about hosts, Git, GitHub, .NET, Linear and Windows, where a
reader of the code cannot see the trap. Each says what a ticket, a test, the upstream's own page or a trial shows. No code changes.

Three reasons of dydo's own, about the order in which it deletes, stood only in comments. They are in the
[architecture overview](../../../../understand/architecture.md#when-dydo-deletes).

What stood in a comment about the map's sample boards, where they come from and how their values were derived, is in a README beside
them.

## Files Changed

- 57 source files, one comment line each time, and the four files that pin hashes of changed sources
- `dydo/understand/architecture.md`
- `viewer/fixtures/README.md` (new) and `viewer/fixtures/fixtures.test.ts`

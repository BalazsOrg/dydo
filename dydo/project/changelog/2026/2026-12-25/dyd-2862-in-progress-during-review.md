---
area: project
type: changelog
date: 2026-12-25
---

# DYD-2862 - A ticket stays In Progress during its review

## Summary

dydo's workspace standard has seven ticket statuses, and `In Review` is none of them. The skills still told a
writer to set it. Now a change stays `In Progress` until its merge is green. Its Review, a ticket of its own, shows
that it is being reviewed. `dydo survey` reports the same tickets as quiet as before, because to Linear both
statuses mean started work.

## Files Changed

- `skills/roles/officers/ticket-captain/resources/`: `change.md` and `merge.md`
- `skills/roles/officers/coordinator/resources/writer-handoff.md`
- `dydo/reference/dydo-glossary.md` and its `Scaffold/` copy

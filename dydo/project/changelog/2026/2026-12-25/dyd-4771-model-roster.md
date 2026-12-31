---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4771 - The model roster has a placeholder list

## Summary

`roster.md`, the page captains choose models from, named no models yet. It now holds a short list, labelled as
a placeholder. It was accepted as that on 26 December, and the maker's own roster follows. Every project can write
its own at any time. The list goes by the tiers of
[DR 065](../../../decisions/065-review-placement-and-the-merge-review-cut.md) decision 8, which the coordinator
skill already names.

The page is also the one place that says which model family reviews. A review goes to another family than the
author's while one has allowance. When none has, a different model of the same family reviews: Fable 5.2 reviews
what Opus wrote. Its verdict counts
([DR 066](../../../decisions/066-the-law-councils-and-the-tribunal.md) decision 14). Before, a level-0 review always
needed another family, and a reviewer of the author's family had to hand the work back.

## Files Changed

- `skills/roles/officers/ticket-captain/resources/`: `roster.md`, `brief.md` and `verdict.md`
- `skills/roles/officers/coordinator/`: `SKILL.md` and `resources/writer-handoff.md`

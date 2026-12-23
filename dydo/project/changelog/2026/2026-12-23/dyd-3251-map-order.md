---
area: project
type: changelog
date: 2026-12-23
---

# DYD-3251 - `dydo map` lays out every depth by one order

## Summary

`dydo map` packed its groups by size, so the map said nothing about time, and the cards inside an expanded card
followed another rule than the top level. One order now draws both: a blocker left of what it blocks, the longest
blocking chain as the top row, and the other groups below it, oldest left. The
[command reference](../../../../reference/dydo-commands-linear.md#dydo-map) states the rule.

Each level is laid out for itself, the innermost first, where ELK used to lay out a group with everything inside
it at once. ELK still places the cards of a group and routes the links between them. A link that ends inside an
expanded card has a lane of its own between the groups there, and so does a link between a card and a ticket inside
it, which used to be drawn straight across the others. On the top level the lines of one card still run together.

## Files Changed

- `viewer/src/graph/mapOrder.ts`, `viewer/src/layout/arrange.ts`, `viewer/src/layout/crossings.ts` and
  `viewer/src/layout/elkLevel.ts` (new)
- `viewer/src/graph/mapModel.ts`, `viewer/src/layout/layout.ts` and `viewer/src/layout/toFlow.ts`
- `viewer/src/graph/mapModel.test.ts`, `viewer/src/layout/layout.test.ts`, `viewer/src/layout/toFlow.test.ts` and
  `viewer/src/app/savedVisit.test.tsx`
- `dydo/reference/dydo-commands-linear.md`, its scaffold copy and this entry

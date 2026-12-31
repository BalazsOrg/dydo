---
area: project
type: changelog
date: 2026-12-25
---

# DYD-3959 - `dydo map` keeps blockers left and the longest chain on top

## Summary

`dydo map` could draw a blocker right of the ticket it blocks: beside two blocking loops, and more often with "Show
related" on. It now works out each ticket's column itself. Only a link of a blocking loop goes back to the left, and
of two related tickets the older sits left unless blocking links put it right.

The longest chain of a group is now its top row everywhere: its cards share one top edge whatever their height, and no
other card of the group rises above it. Lines no longer run through a "▾ n sub-tickets" pill, the lines of blockers
stacked below a card of the chain no longer all cross one another on the way into it, and with dozens of lines between
two cards the chain's own link stays apart from the rest. The
[command reference](../../../../reference/dydo-commands-linear.md#dydo-map) states the order.

Covers DYD-3959, DYD-3864, DYD-3958, DYD-4006, DYD-3952, DYD-4007, DYD-3932, DYD-4685, DYD-4679, DYD-4680,
DYD-4696, DYD-4694, DYD-4695 and DYD-4726.

## Files Changed

- `viewer/src/graph/columns.ts`, `viewer/src/graph/mapOrder.ts` and `viewer/src/graph/mapModel.ts`
- `viewer/src/layout/elkLevel.ts`, `chainRow.ts`, `ports.ts`, `arrange.ts` and `layout.ts` in the same folder
- `viewer/src/layout/mapRules.test.ts`, `layout.test.ts` and `testMap.ts` in the same folder
- `dydo/reference/dydo-commands-linear.md`, its scaffold copy and this entry

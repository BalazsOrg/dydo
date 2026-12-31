---
area: project
type: changelog
date: 2026-12-25
---

# DYD-3866 - `dydo map` breaks ties by the tickets, not by the order Linear sent them

## Summary

Two chains of the same length, or two tickets opened at the same moment, were placed by the order Linear's answer
listed them in. The older ticket now goes first, then the one with the lower Linear id, so the same tickets and links
are always drawn alike. A ticket whose opening time cannot be read goes last and no longer mixes up the others. The
[command reference](../../../../reference/dydo-commands-linear.md#dydo-map) states the order.

## Files Changed

- `viewer/src/graph/mapModel.ts` and `viewer/src/graph/mapOrder.ts`
- `viewer/src/layout/layout.test.ts`, `viewer/src/graph/mapModel.test.ts` and `viewer/e2e/theme.spec.ts`
- `dydo/reference/dydo-commands-linear.md`, its scaffold copy and this entry

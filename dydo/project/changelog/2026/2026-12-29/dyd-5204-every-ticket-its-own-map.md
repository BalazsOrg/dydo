---
area: project
type: changelog
date: 2026-12-29
---

# DYD-5204 - dydo map shows where the work stands at every level

## Summary

- In 4.0.0, a ticket with sub-tickets opens its own map: the same drawing, with its own arrows, at any depth.
  A path at the top and the browser's Back lead out again, and the URL holds the place. A small button expands
  it in place, one level only. Cards no longer unfold inside unfolded cards.
- Left to right is time. Tickets linked to nothing stand in blocks by the day they were opened, four wide.
- A card with sub-tickets has a bar with numbers: closed, in review, in progress, not started, at any depth.
  It shows as in progress when work inside moves, whatever Linear says, and an open ticket with everything
  inside closed is marked.
- Closed tickets are smaller, and closed tickets outside the map are no longer drawn. A closed blocker leaves
  a small sign.
- A card shows its ticket's due date, red once it is past, and labels start with a capital. Review verdicts and
  quiet work are no longer on the map; `dydo survey board` has them.
- Tooltips are the map's own, everything that opens has the same chevron, and text stands in the middle of its
  button.
- `dydo survey board` says the same of each ticket in text: what is inside and what it waits for.

## Files Changed

- `viewer/src/`, its tests and browser tests
- `Services/Map/`, `Services/Survey/` and their tests
- `dydo/reference/dydo-commands-linear.md` with its scaffold copy, and [DR 070](../../../decisions/070-statuses-as-sub-tickets-shoulds-and-the-map.md) rule 12

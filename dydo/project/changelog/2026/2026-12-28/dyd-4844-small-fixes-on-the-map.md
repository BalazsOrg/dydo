---
area: project
type: changelog
date: 2026-12-28
---

# DYD-4844, DYD-5075, DYD-5030, DYD-5032, DYD-5069, DYD-5087 - Small fixes on the map

## Summary

- **The zoom and fit buttons can be clicked.** They lay under the legend at the bottom left. They now stand in a row at the bottom,
  in the middle.
- **A review of three tickets counts for all three.** In a Review titled "Review DYD-1, DYD-2, and DYD-3", the comma before the "and"
  made `dydo board` and the map miss the last ticket.
- **The reason a refresh failed stays on screen** while the next refresh runs. A new failure replaces it, a fresh map removes it.
- **An empty Project list says why.** It said "This team has no Projects." also while they were loading, when they could not be read,
  and when all of them were canceled. Each has its own sentence now.
- **R refreshes while a checkbox has the focus,** for example right after a click on "Show related". Shift+R there does nothing.
- **"1 ticket, 1 plate"** instead of "1 tickets, 1 plates" in the toolbar.

## Upgrade steps

None.

## Files Changed

- `Services/Map/ReviewRounds.cs` and `DynaDocs.Tests/Survey/BoardAndMapTests.cs`
- `viewer/src/map/MapCanvas.tsx` and `viewer/e2e/scenario.spec.ts`
- `viewer/src/app/App.tsx`, `ProjectVisit.ts`, `RefreshButton.tsx`, `Toolbar.tsx` and their tests
- `viewer/src/picker/ProjectPicker.tsx` and its test

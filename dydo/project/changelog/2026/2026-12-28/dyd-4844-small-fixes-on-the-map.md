---
area: project
type: changelog
date: 2026-12-28
---

# DYD-4844, DYD-5075, DYD-5106, DYD-5030, DYD-5032, DYD-5069, DYD-5087 - Small fixes on the map

## Summary

- **The zoom and fit buttons can be clicked.** They lay under the legend at the bottom left. They now stand in a row at the bottom,
  in the middle.
- **A review of several tickets counts for all of them.** `dydo survey board` and the map missed the later tickets in titles such as
  "Review DYD-1, DYD-2, and DYD-3", "Review DYD-1 with DYD-3: …" and "Review DYD-1–DYD-3", so an old PASS could hide a newer FAIL.
  Every ticket before the title's explanation counts now, and none after it.
- **The reason a refresh failed stays on screen** while the next refresh runs. A new failure replaces it, a fresh map removes it.
- **An empty Project list says why.** It said "This team has no Projects." also while they were loading, when they could not be read,
  and when all of them were canceled. Each has its own sentence now.
- **R refreshes while a checkbox has the focus,** for example right after a click on "Show related". Shift+R there does nothing.
- **"1 ticket, 1 plate"** instead of "1 tickets, 1 plates" in the toolbar.

## Upgrade steps

None.

## Files Changed

- `Services/Map/ReviewTitle.cs` (new), `ReviewRounds.cs` and `LinearReader.Map.cs`
- `DynaDocs.Tests/Map/ReviewTitleTests.cs` (new), `MapWorkTests.cs` and `DynaDocs.Tests/Survey/BoardAndMapTests.cs`
- Both copies of `dydo-commands-linear.md`
- `viewer/src/map/MapCanvas.tsx` and `viewer/e2e/scenario.spec.ts`
- `viewer/src/app/App.tsx`, `ProjectVisit.ts`, `RefreshButton.tsx`, `Toolbar.tsx` and their tests
- `viewer/src/picker/ProjectPicker.tsx` and its test

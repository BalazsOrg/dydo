---
area: project
type: changelog
date: 2026-12-23
---

# DYD-3250 - `dydo map` shows open work and what closed in the last 3 days

## Summary

`dydo map` used to draw every ticket a Project ever had. It now shows the open ones and those closed in the
last 3 days, faded, at every depth. A ticket closed earlier stays only while something shown sits under it, as
[DYD-3248](https://linear.app/bodnar-balazs/issue/DYD-3248) decided. Linear does the filtering, so a Project's
old closed tickets no longer cost requests. The
[command reference](../../../../reference/dydo-commands-linear.md#dydo-map) states the rule.

The map reads through the survey board's query parts: a relation names its far end by id, and only the far ends
outside the Project are then looked up. Each ticket now carries when it was opened and closed.
Maps saved by an older dydo count as a miss once.

`dydo map` also saved its maps in `./dydo/map` of the current folder on a Linux account without `~/.local/share`,
where Linear data could be committed ([DYD-3752](https://linear.app/bodnar-balazs/issue/DYD-3752)). It now
creates that folder, as `dydo mode` does.

`dydo survey <project>` still reads every ticket of the Project.

## Files Changed

- `Services/Map/LinearReader.Map.cs` (new), `Services/Map/LinearReader.cs`, `Services/Map/LinearReader.Board.cs`,
  `Services/Map/MapSnapshotCache.cs`, `Services/Map/Contract/MapIssue.cs` and `Services/Map/Contract/MapGraph.cs`
- `DynaDocs.Tests/Map/` and `DynaDocs.Tests/Survey/LinearBoard.cs`
- `viewer/src/api/types.ts`, `viewer/src/graph/testIssues.ts`, `viewer/src/app/App.test.tsx`,
  `viewer/fixtures/loadGraph.ts` (new), `viewer/fixtures/fixtures.test.ts` and `viewer/e2e/`
- `dydo/reference/dydo-commands-linear.md`, its scaffold copy and this entry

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
old closed tickets are no longer paged ([DR 070](../../../decisions/070-statuses-as-sub-tickets-shoulds-and-the-map.md), decision 12); a closed
ticket above a shown one is still read, by id. The
[command reference](../../../../reference/dydo-commands-linear.md#dydo-map) states the rule.

The map reads through the survey board's query parts: a relation names its far end by id, and only the far ends
the map does not show yet are then looked up, the Project's own old closed tickets included. Each ticket now carries when it was opened and closed.
Maps saved by an older dydo count as a miss once.

`dydo map` also saved its maps in `./dydo/map` of the current folder on a Linux account without `~/.local/share`,
where Linear data could be committed ([DYD-3752](https://linear.app/bodnar-balazs/issue/DYD-3752)). It now
creates that folder, as `dydo mode` does.

`dydo survey <project>` still reads every ticket of the Project.

## Files Changed

- `Services/Map/LinearReader.Map.cs` (new), `Services/Map/LinearReader.cs`, `Services/Map/LinearReader.Board.cs`,
  `Services/Map/MapSnapshotCache.cs`, `Services/Map/Contract/MapIssue.cs` and `Services/Map/Contract/MapGraph.cs`
- `DynaDocs.Tests/Map/`, where `LinearBoard.cs` moved from `DynaDocs.Tests/Survey/`
- `viewer/src/api/types.ts`, `viewer/src/graph/testIssues.ts`, `viewer/fixtures/loadGraph.ts` (new),
  `viewer/fixtures/fixtures.test.ts` and `viewer/e2e/`
- `dydo/reference/dydo-commands-linear.md`, its scaffold copy and this entry

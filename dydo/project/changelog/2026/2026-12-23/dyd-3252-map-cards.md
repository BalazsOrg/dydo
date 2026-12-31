---
area: project
type: changelog
date: 2026-12-23
---

# DYD-3252 - `dydo map` cards show what runs now

## Summary

A card on `dydo map` used to show a ticket's title, status and labels only. It now also names what runs on the
ticket and the verdict of its latest Review, and carries chips for quiet work, a blocker in another group and open
shoulds. The [command reference](../../../../reference/dydo-commands-linear.md#dydo-map) describes each.

The survey board and the map compute what runs, the verdict and what is quiet in one place, `RunningWork`, from one
read, `LinearWork`. The board prints what it printed before. Maps saved by an older dydo count as a miss once.

## Files Changed

- `Services/Map/RunningWork.cs`, `Services/Map/LinearWork.cs`, `Services/Map/IssueRules.cs`,
  `Services/Map/Contract/MapWork.cs` and `Services/Map/Contract/MapPart.cs` (new)
- `Services/Map/ReviewRounds.cs`, moved from `Services/Survey/`
- `Services/Map/LinearReader.Map.cs`, `Services/Map/LinearReader.Board.cs`, `Services/Map/LinearBoardRead.cs`,
  `Services/Map/MapApi.cs`, `Services/Map/MapSnapshotCache.cs` and `Services/Map/Contract/MapIssue.cs`
- `Services/Survey/SurveyBoard.cs`, `Services/Survey/BoardFindings.cs`, `Services/Survey/SurveyRules.cs` and
  `Services/Survey/ClickRequests.cs`
- `viewer/src/map/WorkRows.tsx` and `viewer/src/layout/cardSize.ts` (new), and the viewer's model, layout, cards,
  legend and styles
- `DynaDocs.Tests/Map/`, `DynaDocs.Tests/Survey/BoardAndMapTests.cs`, and the viewer's tests, fixtures and e2e fake
- `dydo/reference/dydo-commands-linear.md`, its scaffold copy and this entry

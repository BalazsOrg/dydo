---
area: project
type: changelog
date: 2026-12-23
---

# DYD-1374 - dydo survey board shows a Project's open work

## Summary

`dydo survey board <project>` prints a Linear Project's open tickets by group, with what runs on
each, its recorded holder and its latest Review verdict. Open shoulds and nits follow, then what
waits on the user: open `HITL` tickets and recorded click requests. It reads Linear once and writes
nothing. The [command reference](../../../../reference/dydo-commands-linear.md#board) describes each part.

The board repeats what Linear records and proves none of it. A click request is a comment that opens
`Click requested: <PR URL>`. This replaces the JSON form drafted on DYD-2650, which nothing had used.

`dydo survey <project>` and `dydo map` are unchanged.

## Files Changed

- `Commands/SurveyCommand.cs`
- `Services/Survey/SurveyBoard.cs`, `Services/Survey/ReviewRounds.cs`, `Services/Survey/ClickRequests.cs`
  and `Services/Survey/SurveyRules.cs`
- `Services/Map/LinearReader.cs`, `Services/Map/LinearReader.Board.cs` and `Services/Map/LinearBoardRead.cs`
- `DynaDocs.Tests/Survey/SurveyBoardTests.cs`, `DynaDocs.Tests/Survey/LinearBoard.cs`,
  `DynaDocs.Tests/Map/GraphQLShape.cs` and `DynaDocs.Tests/Map/LinearQueries.cs`
- `dydo/reference/dydo-commands-linear.md` and this entry

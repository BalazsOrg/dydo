---
area: project
type: changelog
date: 2026-12-25
---

# DYD-3873 - `dydo map` reads only the old Reviews its tickets need

## Summary

`dydo map` read every completed Review a Project ever had, to find the latest verdict of the tickets it shows, so
opening the map cost more with every Review. It now asks Linear, from the tickets shown, for the older Reviews that
name one in the title, sit under one or are linked to one, as
[DR 070](../../../decisions/070-statuses-as-sub-tickets-shoulds-and-the-map.md) decision 12 asks. A ticket still shows its latest verdict, however old
that Review is. The [command reference](../../../../reference/dydo-commands-linear.md#dydo-map) states what is read.

Tickets are asked about 100 at a time, so a Project with many tickets shown and few old Reviews can take more
requests than before, though fewer of Linear's points. On 2026-12-25 dydo 4.0.0, with 894 tickets shown, went from
232,792 points in 66 requests to 147,572 in 74, with the same verdict on every ticket.

`dydo survey board` still reads every completed Review.

## Files Changed

- `Services/Map/LinearReader.Map.cs`, `Services/Map/LinearReader.Board.cs` and `Services/Map/ReviewRounds.cs`
- `DynaDocs.Tests/Map/`: the fake Linear, `MapWorkTests.cs`, `MapWindowTests.cs`, `MapApiTests.cs` and `MapGraphTests.cs`
- `viewer/e2e/fake-linear/`
- `dydo/reference/dydo-commands-linear.md`, its scaffold copy and this entry

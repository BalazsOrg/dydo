---
area: project
type: changelog
date: 2026-12-25
---

# DYD-3872 - Only a liveness comment resets the quiet clock

## Summary

`dydo map` and `dydo survey board` mark a ticket in progress as quiet after two hours. Any comment, a reply included,
used to silence that for two more hours, so asking "where are you?" on a dead ticket hid it. Now only a
`liveness <UTC time>: <outcome>` comment does, beside the ticket's own last change, as
[DR 070](../../../decisions/070-statuses-as-sub-tickets-shoulds-and-the-map.md) decision 14 says. The
[command reference](../../../../reference/dydo-commands-linear.md#board) says the same.

## Files Changed

- `Services/Map/LinearWork.cs`
- `DynaDocs.Tests/Survey/BoardFindingsTests.cs` and `DynaDocs.Tests/Map/MapWorkTests.cs`
- `dydo/reference/dydo-commands-linear.md`, its scaffold copy and this entry

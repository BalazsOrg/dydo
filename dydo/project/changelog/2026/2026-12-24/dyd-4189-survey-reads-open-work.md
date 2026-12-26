---
area: project
type: changelog
date: 2026-12-24
---

# DYD-4189 - `dydo survey <project>` reads open work only

## Summary

`dydo survey <project>` used to page through every ticket a Project ever had. Linear now filters its read to
open tickets, as it does for `dydo map` and `dydo survey board`, so old closed work costs no requests. The
findings are the same.

`unblocked` also lists tickets outside the Project whose blockers in it are all closed. Those were found by
reading the closed blockers. They are now found from their own side, by a read of the open, unassigned tickets
that Linear counts as related. Linear's `hasBlockedByRelations` would miss them: it counts a link only while both
ends are open. That read grows with the open tickets the key can see, whatever the Project's size, so a small
Project now costs more requests than before, though fewer of Linear's points. On 2026-12-24 dydo 4.0.0 went from
333 requests and 66 seconds to 27 and 7, and Guard hardening, 60 tickets, from 6 and 1.4 to 17 and 5.

## Files Changed

- `Services/Map/LinearReader.Survey.cs` (new), `Services/Map/LinearReader.cs`, `Services/Map/LinearProjectRead.cs`,
  `Services/Survey/SurveyRules.cs` and `Commands/SurveyCommand.cs`
- `DynaDocs.Tests/Survey/SurveyFindingsTests.cs`, `DynaDocs.Tests/Survey/SurveyCommandTests.cs` and the fake Linear
  in `DynaDocs.Tests/Map/`
- `dydo/reference/dydo-commands-linear.md`, its scaffold copy and this entry

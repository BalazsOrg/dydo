---
area: project
type: changelog
date: 2026-12-23
---

# DYD-1374 - The survey board finds stale work, and the lane ledger is gone

## Summary

`dydo survey board <project>` now opens with its findings: work in progress and quiet for 2 hours, open
shoulds past 7 days under a Done parent, one thread holding two lanes, and a completed Project that still has its
spec. A project sets the 7 days in `dydo.json` as `survey.shouldDays`. The
[command reference](../../../../reference/dydo-commands-linear.md#board) states each rule.

The board asks Linear for a linked ticket's id instead of the whole ticket, so it takes far fewer requests.

`dydo survey <project>` no longer reads the Project's body. The lane ledger retired
([DR 070](../../../decisions/070-statuses-as-sub-tickets-shoulds-and-the-map.md) decision 15), so the kinds `no-ledger`, `unlaned`,
`stale-row` and `started-unassigned` are gone. No shipped skill read them.

## Files Changed

- `Commands/SurveyCommand.cs` and `Commands/HelpCommand.cs`
- `Services/Survey/BoardFindings.cs`, `Services/Survey/SurveyBoard.cs`, `Services/Survey/ReviewRounds.cs`
  and `Services/Survey/SurveyRules.cs`; `Services/Survey/Ledger.cs` and `Services/Survey/LedgerRow.cs` deleted
- `Services/Map/LinearReader.cs`, `Services/Map/LinearReader.Board.cs`, `Services/Map/LinearBoardRead.cs`
  and `Services/Map/LinearProjectRead.cs`
- `Models/SurveyConfig.cs`, `Models/DydoConfig.cs` and `Serialization/DydoConfigJsonContext.cs`
- `DynaDocs.Tests/Survey/` and `DynaDocs.Tests/Map/`
- The command reference and its scaffold copy, `dydo/reference/configuration.md`, `dydo/understand/work-model.md`,
  `dydo/understand/architecture.md`, `about-dynadocs.md` and its scaffold copy, `README.md`,
  `npm/README.md` and this entry

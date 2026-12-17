---
area: project
type: reference
---

# DYD-3328 - Round 1's fixes and their red check

Review round 1, [DYD-3369](https://linear.app/bodnar-balazs/issue/DYD-3369), failed
[the map and survey rebuild](./dyd-1741-map-survey-rebuild.md) at `97d836ad` with nine blockers and
two shoulds, [DYD-3370](https://linear.app/bodnar-balazs/issue/DYD-3370) and
[DYD-3371](https://linear.app/bodnar-balazs/issue/DYD-3371), folded in here. The reviewer could not
run the candidate, so each proposed plant was run here as a counterexample. This record is the author's.

## What changed

| Blocker | Fix | Plants |
|---|---|---|
| 1 A `:` in the real temp path split the stub `PATH` | `PATH` is the relative `../bin` from the scratch working directory; `MapFixtureTests` builds `<private>/foreign/bin:tmp` with a foreign opener that touches a sentinel | F01 |
| 2 C08b survived | `SavingOneProject_KeepsAnothersSavedMap` saves A, then B, and reads both after a restart | C08b |
| 3 No proof of failed writes or independent writers | `MapWriterTests`: a write into a read-only partition keeps the old whole graph and leaves no temporary file; three `dydo map` processes saving at once leave one map, the whole graph one of them read. The fresh-map row compares the whole saved graph with a populated fresh one | W01, W02 |
| 4 Selections unchecked | The fake parses each query and refuses one missing a field its answer holds or a cursor or id binding; page sizes are not compared. The survey row checks the body read names the Project the graph read returned | Q01-Q08 |
| 5 The key on success paths | `NoSuccessfulAnswer_CarriesTheKey` reads `/`, teams, projects, graph and saved, as raw bodies | K01, K02 |
| 6 Exit values from production | 0 and 2 are literals; `AQuietProject_Exits0_WithZeroFindings` has an empty ledger and no issues | E01, E02 |
| 7 Two error paths dropped | The survey's null-field row is back beside the missing-field row; `ALinearThatNeverAnswers_Exits2_NamingIt` waits out dydo's 100 s client timeout, bounded at 140 s | N01, N02, T01 |
| 8 Circular or over-specific expectations | Whether the viewer is built is read from the assembly's resources; `MapRun` looks for the URL only; a non-GET refusal may be 404 or 405; the DYD-264 trap sends 13 relations each way, ten on the first page | V01-V05 |
| 9 Fresh lists, order, fields | Teams and projects change between two requests in one run and come back sorted by name; every Project date set and null; state and label colours; the graph's Project id, name and url | L01-L08 |
| DYD-3370 | `LinearCase` builds the fake and the environment in one step and closes the fake if setup fails | F02 |
| DYD-3371 | On Windows each proxy variable is saved once, in any case; on Unix both cases stay distinct | F03 |

## The hosted static gate

Hosted `dotnet-tests (ubuntu-24.04)` failed at `97d836ad` in "Canonical .NET static gate", not in a
test: 4747 passed, 0 failed. The gate's C# metrics producer, run here over the test project, named one
finding: `LinearJson.Issue` took 8 parameters, past its limit of 7 (`gate_collect.metric_findings`).
`Archived(issue)` now replaces the parameter, and the producer reports none. The gate's analyzer half
reports only warnings and errors, which the build already refuses. The local gate as a whole cannot
run here: it needs CI's provisioned `.static-gates/python`.

## Red check, round 3

Run as before ([the plant record](./dyd-1741-map-survey-rebuild-plants.md)), on the working tree over
`8f7a3af12`. Most plants run the area without the 100-second row; T01 runs that row alone.

| Plant | What it breaks | Result | Rows red |
|---|---|---|---|
| F01 | `PATH` absolute again | RED | AColonInTheTempPath_CannotLetAForeignOpenerRun (the foreign opener ran; the stub never did) |
| F02 | a failed setup leaves the fake open | RED | AFailedSetup_ClosesTheFake_AndRestoresTheEnvironment |
| F03 | proxy names fold case everywhere | RED | EveryProxyVariable_IsRestored_InEachCaseItWasSet |
| C08b | one file for every Project, the envelope check kept | RED | SavingOneProject_KeepsAnothersSavedMap |
| W01 | the write goes straight to the snapshot | RED | AFailedWrite_KeepsTheOldSnapshot_AndLeavesNoTemporaryFile |
| W02 | the saved graph loses its relations | PARTIAL | AFreshMap_IsSavedWhole_WithItsUtcTime_AndOutlivesARestart, SeparateProcessesSavingAtOnce_LeaveOneCompleteMap. The failed-write row compares the saved map with itself, so it cannot see this; the driver's list was wrong |
| Q01 | `priority` not selected | RED | 80 rows: every read of an issue |
| Q02 | `archivedAt` not selected | RED | 80 rows |
| Q03 | `canceledAt` not selected | RED | the three projects rows |
| Q04 | `content` not selected | RED | 35 rows: every survey read |
| Q05 | the incoming cursor bound to `$after` | RED | the four overflow rows |
| Q06 | label `color` not selected | RED | 80 rows |
| Q07 | the body read names the argument, not the Project read | RED | ASurvey_OnlyReads_Once_AndWritesNothing |
| Q08 | the team id not bound | RED | the three projects rows |
| K01 | the key served at `/` | RED | NoSuccessfulAnswer_CarriesTheKey, TheRootPage_AndHelp_SayWhetherTheViewerWasBuilt |
| K02 | the key in a saved map's Project name | RED | NoSuccessfulAnswer_CarriesTheKey and both whole-graph rows |
| E01 | `ToolError` is 1 | RED | 30 rows: every exit-2 row |
| E02 | the count is never 0 | RED | AQuietProject_Exits0_WithZeroFindings |
| N01 | the survey lets a null field escape | RED | ALinearFailure_Exits2_NamingIt |
| N02 | the survey lets a missing field escape | RED | ALinearFailure_Exits2_NamingIt |
| T01 | no timeout branch | RED | ALinearThatNeverAnswers_Exits2_NamingIt |
| V01 | the not-built page stops saying so | RED | TheRootPage_AndHelp_SayWhetherTheViewerWasBuilt |
| V02 | help stops saying so | RED | TheRootPage_AndHelp_SayWhetherTheViewerWasBuilt |
| V03 | control: the serving sentence reworded, the URL kept | GREEN | - |
| V04 | control: a non-GET answered 405 | GREEN | - |
| V05 | relation overflow not followed | RED | the four overflow rows |
| L01 | teams kept from the first request | RED | Teams_ListsEveryTeam_SortedByName_ReadAfresh |
| L02 | projects kept from the first request | RED | Projects_ListTheTeamsProjects_SortedByName_ReadAfresh_WithStatusAndDates |
| L03 | teams sorted by case | RED | Teams_ListsEveryTeam_SortedByName_ReadAfresh |
| L04 | projects unsorted | RED | Projects_ListTheTeamsProjects_SortedByName_ReadAfresh_WithStatusAndDates |
| L05 | `canceledAt` dropped | RED | Projects_ListTheTeamsProjects_SortedByName_ReadAfresh_WithStatusAndDates |
| L06 | state colour dropped | RED | EachIssue_CarriesItsFields |
| L07 | label colour dropped | RED | EachIssue_CarriesItsFields |
| L08 | the Project url is its name | RED | EachIssue_CarriesItsFields |

## Still not run

- **A plant that widens the bind.** No private network namespace here, as before.
- **Windows.** The browser, colon, failed-write rows skip there. F03's Windows half, a name saved once
  in any case, is shown by the Unix plant that folds case everywhere, not by a Windows run.
- **A write that fails after its temporary file exists.** No input makes the move fail with the
  temporary file in place, so the cleanup in that path has no row.

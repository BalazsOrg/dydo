---
area: project
type: reference
---

# DYD-3328 - The map and survey tests, rebuilt from the spec

[DYD-3328](https://linear.app/bodnar-balazs/issue/DYD-3328), the `dydo map` and `dydo survey` area of
[DYD-1741](https://linear.app/bodnar-balazs/issue/DYD-1741), on base `7868e5111`. It follows the
method in [the guard-hook rebuild](./dyd-1734-guard-hook-rebuild.md). This record is the author's;
it claims no independent review.

## What ran

1. **Wipe.** `4d0eb3c42` deletes the six test files, their helpers (`FakeLinear`, `LinearCall`,
   `LinearJson`, `FakeLinearServer`, `KeptFindings`), `map-memory.feature`, `survey.feature` and
   their step bindings, which nothing else used. The trap pass read them at `7868e5111`.
2. **Boundary cases.** Six test files under `DynaDocs.Tests/Map/` and `DynaDocs.Tests/Survey/` run
   `dydo map` and `dydo survey` through the registered command line, in process. A map case starts
   `dydo map`, waits for the URL it prints, browses it over HTTP, then stops it as Ctrl+C does
   (`MapRun`). A survey case runs `dydo survey <argument>` (`SurveyRun`). Linear is
   `FakeLinear`, an HTTP server on `127.0.0.1` that dydo reaches through `DYDO_LINEAR_ENDPOINT`.
   Expected values come from the spec text. Messages the spec does not word are asserted by what
   they name.
3. **Tags.** Each method carries one `Job`: `contract:` cites the spec source, `trap:` names the bug.
4. **Red check.** 139 plants in two rounds, recorded in
   [the red-check record](./dyd-1741-map-survey-rebuild-plants.md).

## Spec sources and the rulings that bound them

- `dydo/reference/dydo-commands-linear.md` (`dydo map`, `dydo survey`), DR 052 with its amendments,
  DR 063, and the plan's API contract at `b995a19` for the error codes DR 052 points to.
- **DR 070 retires the lane ledger** (decision 15) and `started-unassigned`. The code still prints
  `no-ledger`, `unlaned`, `stale-row` and `started-unassigned`, and the reference still documents them.
  No case reads those kinds (`SurveyRun.KeptKinds`), so the rows stay true when they go.
- **The Type filter.** `pickable` and `uncontracted` go only to captain-held Types, never to a nit
  (the DYD-964 and DYD-1704 rulings). The reference does not say so; the row cites the rulings, and
  [DYD-3364](https://linear.app/bodnar-balazs/issue/DYD-3364) records the gap.

## Behaviours and where they are tested

| Spec source | Behaviour | Method |
|---|---|---|
| map; DR 052 §2 | no key, or a blank one: the key help, exit 2, no network call, no browser | `MapCommandTests.WithoutAKey_ItPrintsHowToCreateOne_AndExits2BeforeAnyNetworkCall` |
| map | serves `http://localhost:<port>/`, prints it, never prints the key, runs until Ctrl+C, exit 0 | `WithAKey_ItServesLocalhost_PrintsTheUrl_AndRunsUntilCtrlC` |
| map | opens the URL unless `--no-browser` | `WithoutNoBrowser_ItOpensTheServedUrl` and the no-browser rows |
| map | GET only | `AnythingButGet_IsRefused_AndNeverReachesLinear` |
| plan API contract | `not_found` for an unknown path | `AnUnknownPath_IsNotFound_WithoutReadingLinear` |
| map | without the viewer, `/` and `--help` say it was not built | `TheRootPage_AndHelp_AgreeOnWhetherTheViewerIsBuilt` |
| DR 052 §3 | answers only requests addressed to localhost | `ARequestNamingAnotherHost_IsRefused` |
| map | `/api/teams`, `/api/projects?team=` across Linear's pages | `MapApiTests` first two methods |
| plan API contract | `missing_parameter` 400, `not_found` 404, `linear_auth` and `linear_error` 502, `linear_rate_limited` 503; the key never in a body | `AMissingParameter_Is400…`, `ATeamOrProjectLinearLacks_IsNotFound`, `ALinearFailure_AnswersOneErrorCode_WithoutTheKey`, `AnUnreachableLinear_IsALinearError` |
| map; DR 052 §1 | `/api/graph` reads Linear afresh each time | `Graph_ReadsLinearAfresh_OnEveryRequest` |
| DR 052 §1 §5; plan | every issue page; issue fields; `blocks` and `related` once each; external far ends with or without a Project; archived issues out with their relations; resolved blockers kept; relation overflow; an issue gone mid-read | `MapGraphTests` |
| map; DR 052 amendment | saved maps: an explicit miss, saved with a UTC `fetchedAt`, kept across a restart, kept on a failed fetch and replaced on success; per Project, key and endpoint; any UUID spelling; no key stored; unusable files are misses; same-Project reads take turns; a saved read answers while another fetch waits, and shutdown does not wait for Linear | `MapMemoryTests` |
| survey | UUID, slugId or Project URL; anything else is exit 2 before any request | `SurveyCommandTests` first two methods |
| survey; DR 063 §1 | no key: dydo map's key help, byte for byte | `WithoutAKey_ItPrintsDydoMapsKeyHelp_BeforeAnyRequest` |
| survey; DR 063 §5 | an unknown Project, an API or network failure, a ticket gone mid-read: exit 2, named | three methods |
| survey | exit 0, the header with Project name, UTC time and count, one line per finding | `ARead_Exits0_WithAHeader_AndOneLinePerFinding` |
| survey; DR 063 §1 | one read with the key, queries only, nothing written | `ASurvey_OnlyReads_Once_AndWritesNothing` |
| survey; DR 063 §4 | `unblocked`, `pickable`, `uncontracted`, `question-no-priority`; closed states; sort order | `SurveyFindingsTests` |
| DR 063 §2 | the survey reads every issue page and every relation page | `TheSurvey_ReadsEveryIssuePage_AndEveryRelationPage` |

## Traps ported

| Trap | Old home | New method |
|---|---|---|
| DYD-264 a personal key sent as Bearer is refused | `LinearGraphQLTests` | `EveryLinearRequest_CarriesTheKeyBare_AsAQuery` |
| DYD-264 more than ten relations overflow into further pages | `LinearReaderTests` | `RelationsPastTheFirstPage_AreReadUntilBothListsEnd` |
| A failed bind disposed the listener, so the retry failed too | `MapServerTests` | `APortTakenBetweenProbeAndBind_IsRetriedOnAnother` |
| DYD-530 a cancelled run reported as Linear's answer | `SurveyCommandTests` | `ACancelledRun_PrintsNoDigest` |
| An archived blocker still blocked | `SurveyCommandTests` | `AnArchivedBlocker_IsNoBlocker` |

The bind-retry trap builds `MapServer` with its port seam: no input to `dydo map` can take a port
between the probe and the bind on demand. Planting the original bug (M18) turns it red.

## Dropped

- The slow-Linear row: `HttpClient`'s 100-second timeout is out of reach at the boundary. The
  unreachable row covers the same classification, and S20 plants the cancellation filter beside it.
- The ten-writer cache row and the atomic temp-file write: cross-process last-commit-wins is not
  observable in one process, and in-process writes are serialised, which `SimultaneousReadsOfOneProject_TakeTurns_AndLeaveOneCompleteMap` proves.
- The scenario's "a restart takes another port": no spec source promises it.
- `MapCommand.RunAsync` and `SurveyRules` unit rows: the command-line rows go red for the same bugs.
- An in-flight request's answer at shutdown: the server stops it with an empty 200, and the spec
  promises only that requests stay independent and drain.

## Out of area

| Not here | Why | Goes to |
|---|---|---|
| `viewer/` tests | another test root | [DYD-3318](https://linear.app/bodnar-balazs/issue/DYD-3318) |
| The ledger kinds and `started-unassigned` | retired by DR 070 | whoever retires the ledger under DR 070 |
| `dydo survey board`, liveness and DR 070's new findings | not built at this base | [DYD-1374](https://linear.app/bodnar-balazs/issue/DYD-1374) |
| The map's server-side state and `completedAt` filter (DR 070 decision 12) | not built at this base | the DR 070 map work |
| A `Question` label past an issue's tenth (DR 063 §2) | an accepted limit | [DYD-2951](https://linear.app/bodnar-balazs/issue/DYD-2951) |

## Hermetic fixtures

Every case gets `LinearIsolation`. Its scratch folder is under `FixtureRoot`, and it restores every
value on dispose and on a failed setup.

| Input | Read by | Fixture control |
|---|---|---|
| `LINEAR_API_KEY` | map, survey | the fake's key; a no-key row clears it |
| `DYDO_LINEAR_ENDPOINT` | map, survey | the loopback fake, set even for no-key rows, so a regression meets the fake, never Linear |
| `DYDO_MAP_CACHE_DIR` | map | scratch |
| `HOME`, `XDG_DATA_HOME`, `XDG_CONFIG_HOME` | the default cache root off Windows | scratch, so a cache that ignored its override still lands in scratch (C12) |
| `PATH` | the browser opener | only a scratch folder whose `xdg-open` and `open` record their URL |
| proxy variables and `HttpClient.DefaultProxy` | dydo's client, the cases' clients | cleared; the process-wide default proxy, which .NET reads once, is no proxy until dispose |
| the working directory | survey's "writes nothing" | the scratch project folder |
| the network | both | the fake and the map server bind loopback only |

**Proof, on the working tree over `ffa19b125` with the `419bdb38e` fixture.** The test host ran
with `HOME`, `XDG_DATA_HOME`, `XDG_CONFIG_HOME` and `DYDO_MAP_CACHE_DIR` in a hostile folder, a
hostile `LINEAR_API_KEY`, `DYDO_LINEAR_ENDPOINT` at a closed port, every proxy at a closed port, and
`PATH` led by a hostile `xdg-open` that leaves a marker. These came through a `.runsettings`
file's `EnvironmentVariables`. The first run failed 78 of 126: dydo's client sent its Linear calls
through the hostile proxy. With the default proxy pinned, 126 of 126 passed. A sha256 listing of the
hostile folder differed only by `config/Reqnroll/userid`, Reqnroll's telemetry id, as the guard-hook
record found. No browser marker appeared, and the real `~/.local/share/dydo/map` is unchanged.

## Not run

- **A plant that widens the bind.** The Host-header row's plant would bind every interface. This
  host refuses `unshare` (no private network namespace), so it did not run. The row runs against the
  real bind.
- **Windows.** `WithoutNoBrowser_ItOpensTheServedUrl` skips there: Windows opens a URL through the
  shell, which no test can stand in for. No class of this area is on the Windows list.

## Counts and times

Same runner, `run_tests.py -- --filter <area>`, this host, 2026-12-17.

| | Methods | Rows | Test duration | Wall |
|---|---|---|---|---|
| Old area at `7868e5111` | 43, 13 scenarios | 109 passed | 0.9 s | 15 s |
| New area | 52 | 126 passed | 1 s | 16 s |

The full suite on `419bdb38e`: 4774 passed, 39 skipped, 0 failed, 4 m 52 s, exit 0.

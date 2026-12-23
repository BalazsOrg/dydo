---
area: project
type: reference
---

# DYD-3328 - The map and survey tests, rebuilt from the spec

[DYD-3328](https://linear.app/bodnar-balazs/issue/DYD-3328), the `dydo map` and `dydo survey` area of
[DYD-1741](https://linear.app/bodnar-balazs/issue/DYD-1741), on base `7868e5111`, merged forward to
`107394ce`. It follows the method in [the guard-hook rebuild](./dyd-1734-guard-hook-rebuild.md). This
record is the author's. Round 1 of review ([DYD-3369](https://linear.app/bodnar-balazs/issue/DYD-3369))
failed it with nine blockers; [Round 1's fixes](#round-1s-fixes) says what changed.

## What ran

1. **Wipe.** `4d0eb3c42` deletes the six test files, their helpers (`FakeLinear`, `LinearCall`,
   `LinearJson`, `FakeLinearServer`, `KeptFindings`), `map-memory.feature`, `survey.feature` and
   their step bindings, which nothing else used. The trap pass read them at `7868e5111`.
2. **Boundary cases.** Eight test classes under `DynaDocs.Tests/Map/` and `DynaDocs.Tests/Survey/`.
   Seven of them run `dydo map` and `dydo survey` through the registered command line, in process.
   The eighth, `MapFixtureTests`, proves the fixture itself. A map case starts `dydo map`, waits for
   the URL it prints, browses it over HTTP, then stops it as Ctrl+C does (`MapRun`). One writer row,
   `SeparateProcessesSavingAtOnce_LeaveOneCompleteMap`, starts three `dydo map` processes from the
   active build (`MapProcess`). A survey case runs `dydo survey <argument>` (`SurveyRun`). Linear is
   `FakeLinear`, an HTTP server on `127.0.0.1` that dydo reaches through `DYDO_LINEAR_ENDPOINT`. The
   fake ignores comments and rejects aliases and directives because it cannot model their response
   keys or conditional fields. It refuses a query that does not select what its answer
   holds, bind its cursors and ids, or read labels ten at a time (`LinearQueries`, `GraphQLShape`), as
   Linear would leave the field out. Expected values come from
   the spec text, exit values included: 0 and 2 are literals, not dydo's own constants. Messages the
   spec does not word are asserted by what they name.
3. **Tags.** Each method carries one `Job`: `contract:` cites the spec source, `trap:` names the bug.
4. **Red check.** 139 plants in two rounds, recorded in
   [the red-check record](./dyd-1741-map-survey-rebuild-plants.md), then 34 for round 1's blockers
   and 7 for round 2's in [round 1's fixes](./dyd-1741-map-survey-rebuild-round-1.md).

## Round 1's fixes

Review round 1 found nine blockers: an escape through `PATH`, a surviving plant (C08b), no proof of
failed or independent writes, unchecked query selections, the key unchecked on success, exit values
taken from production, two dropped error paths, circular expectations and incomplete list reads.
[Round 1's fixes](./dyd-1741-map-survey-rebuild-round-1.md) gives each fix, its plants, and the
hosted static-gate failure's cause: `LinearJson.Issue` took eight parameters, past the gate's seven.

### Fixture corrections after review

[DYD-3597](https://linear.app/bodnar-balazs/issue/DYD-3597) corrects two claims in the round 1 record.
For F01, the missing stub output caught the split `PATH`, but the foreign opener depended on
`touch`, absent from that path. Both openers now use the same shell redirection and quote the
record path. In the split-path control the foreign marker recorded the localhost URL even with
an apostrophe in its name.

For T01, the old 140-second check ran only after the command returned. The test now waits up to
140 seconds for the command, then releases the fake in `finally` and allows 10 seconds for the
command to finish cleanup. It requires exit 2, the timeout message and empty stdout, with no
minimum duration.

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
| map | GET only: any other method is refused (404 or 405; the reference names no status) | `AnythingButGet_IsRefused_AndNeverReachesLinear` |
| plan API contract | `not_found` for an unknown path | `AnUnknownPath_IsNotFound_WithoutReadingLinear` |
| map | without the viewer, `/` and `--help` say it was not built; whether it was built is read from the assembly's resources | `TheRootPage_AndHelp_SayWhetherTheViewerWasBuilt` |
| DR 052 §3 | answers only requests addressed to localhost | `ARequestNamingAnotherHost_IsRefused` |
| map; plan API contract | `/api/teams` and `/api/projects?team=`: every page, sorted by name, read afresh when the list changes, JSON; Project status and every date, set or null | `MapApiTests` first two methods |
| plan API contract | `missing_parameter` 400, `not_found` 404, `linear_auth` and `linear_error` 502, `linear_rate_limited` 503, as JSON | `AMissingParameter_Is400…`, `ATeamOrProjectLinearLacks_IsNotFound`, `ALinearFailure_AnswersOneErrorCode_WithoutTheKey`, `AnUnreachableLinear_IsALinearError` |
| DR 052 §3 | the key in no answer: not `/`, teams, projects, graph or saved, nor any error | `NoSuccessfulAnswer_CarriesTheKey`, the error rows |
| map; DR 052 §1 | `/api/graph` reads Linear afresh each time | `Graph_ReadsLinearAfresh_OnEveryRequest` |
| DR 052 §1 §5; plan | every issue page; the Project's id, name and url; issue fields with state and label colours; `blocks` and `related` once each; external far ends with or without a Project; archived issues out with their relations; resolved blockers kept; relation overflow; an issue gone mid-read | `MapGraphTests` |
| map; DR 052 amendment | saved maps: an explicit miss; the whole graph saved with a UTC `fetchedAt`, kept across a restart, kept on a failed fetch and replaced on success; per Project (saving B keeps A), key and endpoint; any UUID spelling; no key stored; unusable files are misses; same-Project reads take turns; a saved read answers while another fetch waits, and shutdown does not wait for Linear | `MapMemoryTests` |
| DR 052 amendment | a failed write keeps the old snapshot and leaves no temporary file, whether the folder refuses the file or the snapshot cannot be replaced; separate processes saving at once leave one complete map, the whole graph one of them read, with a UTC `fetchedAt` from the run | `MapWriterTests`, the damaged-cache row |
| DR 063 §2 | labels are the first ten per issue, and the tenth counts | `ATenthLabel_Counts` |
| survey | UUID, slugId or Project URL; anything else is exit 2 before any request | `SurveyCommandTests` first two methods |
| survey; DR 063 §1 | no key: dydo map's key help, byte for byte | `WithoutAKey_ItPrintsDydoMapsKeyHelp_BeforeAnyRequest` |
| survey; DR 063 §5 | an unknown Project; an API or network failure, a missing or null field, a Linear that never answers; a ticket gone mid-read: exit 2, named | four methods |
| survey | exit 0, the header with Project name, UTC time and count, one line per finding; zero findings too | `ARead_Exits0_WithAHeader_AndOneLinePerFinding`, `AQuietProject_Exits0_WithZeroFindings` |
| survey; DR 063 §1 §2 | one read with the key, queries only, the body of the Project it read, nothing written | `ASurvey_OnlyReads_Once_AndWritesNothing` |
| survey; DR 063 §4 | `unblocked`, `pickable`, `uncontracted`, `question-no-priority`; closed states; sort order | `SurveyFindingsTests` |
| DR 063 §2 | the survey reads every issue page and every relation page | `TheSurvey_ReadsEveryIssuePage_AndEveryRelationPage` |

## Traps ported

| Trap | Old home | New method |
|---|---|---|
| DYD-264 a personal key sent as Bearer is refused | `LinearGraphQLTests` | `EveryLinearRequest_CarriesTheKeyBare_AsAQuery` |
| DYD-264 more than ten relations overflow into further pages (13 each way: ten on the first page) | `LinearReaderTests` | `RelationsPastTheFirstPage_AreReadUntilBothListsEnd` |
| A failed bind disposed the listener, so the retry failed too | `MapServerTests` | `APortTakenBetweenProbeAndBind_IsRetriedOnAnother` |
| DYD-530 a cancelled run reported as Linear's answer | `SurveyCommandTests` | `ACancelledRun_PrintsNoDigest` |
| An archived blocker still blocked | `SurveyCommandTests` | `AnArchivedBlocker_IsNoBlocker` |

The bind-retry trap builds `MapServer` with its port seam: no input to `dydo map` can take a port
between the probe and the bind on demand. Planting the original bug (M18) turns it red.

Three fixture traps carry review findings, in `MapFixtureTests`, each building its own layout:
DYD-3369's `:` in the temp path, DYD-3370's listener left running after a failed setup, and DYD-3371's
proxy variable lost on restore.

## Dropped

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

Every case gets a `LinearCase`: the fake and a `LinearIsolation` pointing at it, built in one step.
A setup that fails closes the fake's listener before the exception leaves, and dispose closes it even
when restoring the environment throws. The scratch folder is under `FixtureRoot`, and every value is
restored on dispose and on a failed setup.

| Input | Read by | Fixture control |
|---|---|---|
| `LINEAR_API_KEY` | map, survey | the fake's key; a no-key row clears it |
| `DYDO_LINEAR_ENDPOINT` | map, survey | the loopback fake, set even for no-key rows, so a regression meets the fake, never Linear |
| `DYDO_MAP_CACHE_DIR` | map | scratch |
| `HOME`, `XDG_DATA_HOME`, `XDG_CONFIG_HOME` | the default cache root off Windows | scratch, so a cache that ignored its override still lands in scratch (C12) |
| `PATH` | the browser opener; the writer rows' child processes | one relative entry, `../bin`, from the scratch working directory to a folder whose `xdg-open` and `open` record their URL. Relative, so no character of the real temp path, `:` included, can split it into an entry outside scratch (F01) |
| proxy variables and `HttpClient.DefaultProxy` | dydo's client, the cases' clients | cleared; the process-wide default proxy, which .NET reads once, is no proxy until dispose. On Windows, where names fold case, each is saved once (F03) |
| the working directory | survey's "writes nothing" | the scratch project folder |
| the network | both | the fake and the map server bind loopback only |

**Proof, on the working tree over `ffa19b125` with the `419bdb38e` fixture.** The test host ran
with `HOME`, `XDG_DATA_HOME`, `XDG_CONFIG_HOME` and `DYDO_MAP_CACHE_DIR` in a hostile folder, a
hostile `LINEAR_API_KEY`, `DYDO_LINEAR_ENDPOINT` at a closed port, every proxy at a closed port, and
`PATH` led by a hostile `xdg-open` that leaves a marker. These came through a `.runsettings`
file's `EnvironmentVariables`. The first run failed 78 of 126: dydo's client sent its Linear calls
through the hostile proxy. With the default proxy pinned, 126 of 126 passed. A sha256 listing of the
hostile folder differed only by `config/Reqnroll/userid`, Reqnroll's telemetry id, as the guard-hook
record found. No browser marker appeared, and the real `~/.local/share/dydo/map` is unchanged. After
round 1's fixes, on the working tree over `8f7a3af12`, the same run passed 136 of 136, the writer
row's `dydo map` processes included, with the same one-file difference. After round 2's fixes, over
`325c15a9e`, it passed 137 of 137, again differing by that one file.

## Not run

- **A plant that widens the bind.** The Host-header row's plant would bind every interface. This
  host refuses `unshare` (no private network namespace), so it did not run. The row runs against the
  real bind.
- **Windows.** `WithoutNoBrowser_ItOpensTheServedUrl` skips there: Windows opens a URL through the
  shell, which no test can stand in for. So do the colon and failed-write rows. No class of this
  area is on the Windows list.

## Counts and times

Same runner, `run_tests.py -- --filter <area>`, this host, 2026-12-17.

| | Methods | Rows | Test duration | Wall |
|---|---|---|---|---|
| Old area at `7868e5111` | 43, 13 scenarios | 109 passed | 0.9 s | 15 s |
| New area, round 0 | 52 | 126 passed | 1 s | 16 s |
| New area after round 1 | 61 | 136 passed | 1 m 42 s | 119 s |
| New area after round 2 | 62 | 137 passed | 1 m 42 s | 120 s |

About 100 s of round 1's time is one row, `ALinearThatNeverAnswers_Exits2_NamingIt`, which waits out
the client's then-default 100-second timeout. The full suite on
`419bdb38e`: 4774 passed, 39 skipped, 0 failed, 4 m 52 s, exit 0. On `ab4947ccb`, after merging
`107394ce`, whose setup rebuild changed the suite: 4747 passed, 39 skipped, 0 failed, 6 m 18 s, exit 0.
On `94cd7384a`, after round 2's fixes: 4748 passed, 39 skipped, 0 failed, 6 m 19 s, exit 0. The writer
rows also passed in a Release build (`-c Release`, 2 of 2) in the runner's fresh worktree, which holds
no Debug build.

---
area: project
type: reference
---

# DYD-3326 - Statechart rebuild, part 3: checking and the POSIX lifecycle

Part 3's ([DYD-3333](https://linear.app/bodnar-balazs/issue/DYD-3333)) cases, traps and plants for
[the statechart rebuild](./dyd-1741-statechart-rebuild.md), kept here so each record file stays under
the size limit. The behaviour list and the shared fixtures are in the main record. Linux only.
[The round 1 fix record](./dyd-1741-statechart-fix1.md) supersedes this one where they disagree.

## Fixtures added

- `StatechartReadyRig`: `dydo statechart` and `resume` in process, under a test-built lock whose four
  components the sandbox's fake server serves on loopback. The components are stand-ins that speak
  the native protocol: Node answers the ready/go gate with the nonce dydo passed and logs each call
  and each go it received; Java logs every call and answers its version, SANY, and TLC through the
  loopback bootstrap or raw. Every real check runs: the download, its lock check, extraction,
  readiness through private relaunches of the built dydo's apphost, receipts and re-stamps. Only the
  run is substituted: on Linux the real one replaces the calling process with the checking runtime
  by exec. The substitute records what it was handed and writes the chart a completion records.
- `StatechartProcessCollection`: the rig and the owner rows change this process's `PATH`, `JAVA`,
  `TLA2TOOLS` and XDG homes, so their collection runs with parallelism off.
- `StatechartPosixOwnerTests.OwnerSession`: plays dydo's public process and, after the handoff, the
  checking runtime, against the built dydo's real independent owner over its control channel. Its
  exit wait is bounded at 30 s, only so a wrong owner (one that keeps waiting for a frame) fails the
  row instead of hanging the run, as plant P67 first did.

## Cases by behaviour

| # | Cases |
|---|---|
| B05 | `StatechartReadyRunTests.AReadyRun_ChecksWithoutInstallingOrAskingAgain`: no download, store unchanged, no saved request, no plan printed, only the quick readiness (Java's version, Node's gate; no SANY or TLC), the run handed the managed components |
| B07 | `AResumedRun_RecordsOnlyVerdictsZeroAndOne` (3 rows: 0, 1, 2); POSIX: `StatechartPosixOwnerTests.AHandedOffRequest_RecordsItsVerdictOnlyAfterTheGroupDrains`, `AnUnprovenResult_RecordsNoVerdict_AndStopsTheOwner` (4 rows). The chart's own publication is not dydo's on Linux: the skill's runtime publishes it (`posix-lifetime.ts`), see Out of area |
| B08 | `StatechartSkillCheckTests.ThisReleasesInstalledSkill_IsAccepted`, `AnInstalledSkillThatIsNotThisReleases_IsRefusedBeforeAnyPlan` (2 rows: edited, earlier release) |
| B11 | `AnApprovedResume_InstallsProvesReadyWritesReceiptsAndContinues`, `AResumeWhoseComponentsDoNotProveReady_PlacesNothing_AndKeepsTheRequest` (3 rows: renderer, SANY, TLC) |
| B18 | `AnUpdateThatKeepsTheLock_ReverifiesAndRestamps_WithoutDownloading`; trap row `ARunThatWaitedOnTheInstallLock_*` |
| B28 (POSIX) | `ADrainedLifetime_CleansItsScratch`, `ALostParent_StillDrainsAndCleansTheScratch`, `AFailedHandoff_IsAnError_AndTheOwnerStillCleansUp`, `AContinuationOutsideTheOwnersStore_IsRefusedBeforeExec`, `TheDrain_StopsTheAttachedCheckingChild`, `AMalformedOrForeignControlFrame_StopsTheOwner` (4 rows), `LosingTheNpmLifetime_StopsControl_AndStillCleans`, `APrivateModeWithoutAValidChannel_StartsNothing` (3 rows); the startup gate: trap row `ARuntimeThatAnswersAnotherReadyFrame_*` |
| B29 | `TlcRunsOnlyThroughTheSealedLoopbackBootstrap`: every TLC call names the payload's sealed bootstrap and `dydo.statechart.LoopbackTlc`, never raw `tlc2.TLC` |
| B30 | `0` and `1` (the run's verdict), `2` (skill refusal, a private mode's tool error), `3` (plan, repair plan) |

Open in part 3:
- B28's "uncertainty retains scratch and a durable reason": a replaced scratch path and an
  unregistered reservation now have rows (round 1 fix). A group drain that cannot finish
  (`PosixStatechartOwner.RetainUncertain`) still has none: no boundary input makes it uncertain.
- B29's own claim, that TLC listens only on `127.0.0.1`, lives in the bootstrap jar's Java source,
  not in dydo. dydo's half is that TLC never runs without that bootstrap; that is the row above.

## Traps

| Trap | Old test (at `51d4bdaa8`) | Ported as | Or dropped because |
|---|---|---|---|
| DYD-548: the execution lock survives exec into the continued runtime | `StatechartPosixLifecycleTests.AContinuedHandoff_*` | `AContinuedHandoff_HandsTheRuntimeItsExecutionLock_*` (P60) | |
| A POSIX channel must not leave its socket file in the temp directory | `StatechartPosixLifecycleTests.AConnectedChannelLeavesNoSocketFileBehind` | `AConnectedOwner_LeavesNoSocketFileInTheTempDirectory` (P69) | |
| DYD-415: a run that waited on the install lock rescans before it re-stamps | `StatechartManagedTests.ARestampThatWaitedOnTheLock_*` | `ARunThatWaitedOnTheInstallLock_FindsTheHoldersRestamp_AndDoesNothing` (P50) | |
| A managed runtime that lost its execute bit is not ready | `StatechartManagedTests.AManagedRuntimeThatCannotExecute_*` | `AManagedRuntimeThatCannotExecute_IsPlannedForRepair_AndLeftInPlace` (P51) | |
| DYD-415: crash-left install stages and receipt temp files are swept | `StatechartManagedTests.CrashLeftStagesAndReceiptTempFiles_*` | `AnInstall_SweepsTheStagesAndReceiptTempFilesACrashLeft` (P52), the succeeding install | the failing-install row: the sweep runs before the install can fail, so one row shows it |
| A runtime that does not answer the exact ready frame is never released | `StatechartReadyTests.ABootstrapWithoutTheExactReadyFrameNeverReceivesGo` | `ARuntimeThatAnswersAnotherReadyFrame_IsNeverReleased_AndNothingIsPlaced` (P70) | |
| An installed link whose followed path leaves the root is rejected | `StatechartInventoryTests` | `AManagedComponentWhoseLinkLeavesIt_IsPlannedForRepair` (P71) | |
| DYD-415: an extraction a crash left behind is swept by the next run | `StatechartAssetsTests.AnExtractionACrashLeftBehind_*` | `AnExtractionACrashLeftBehind_IsSweptByTheNextRun` (P72) | |
| A long `TMPDIR` overflows `sun_path`; a socket directory others can enter is refused | `StatechartPosixChannelTests` | `ATempFolderTooLongForASocket_*` (round 1 fix): the sandbox refuses such a root before anything starts | the socket-directory half: the fallback is a fixed per-user folder outside every row, so no row may reach it |
| A NUL inside a native argument vector would truncate the argument | `StatechartArgumentsTests` | | no boundary input carries a NUL: paths and environment values cannot hold one |

Every other old row in `StatechartPosixLifecycleTests`, `StatechartPosixChannelTests`,
`StatechartReadyTests`, `StatechartCheckerTests`, `StatechartLifecycleTests`,
`StatechartAssetsTests`, `StatechartInventoryTests` and `StatechartCommandTests` stays deleted: a
row above covers its behaviour, it drove an internal seam no user meets (the checker copy's
membership checks, socket path arithmetic, version parsing), or it is a Windows row (the cleanup
helper, `doctor`), part 4's. Old publication rows (`StatechartPublicFlowTests.OnlyACompleteVerdict*`,
`AnIncompleteStage*`, `PublicationReplaces*`) test `StatechartRunner.PublishAsync`, which only the
Windows run calls: part 4.

## Out of area

| What | Goes to |
|---|---|
| POSIX chart publication, verdicts 0 and 1 only (`posix-lifetime.ts`) | the statechart skill's TypeScript tests; DYD-3318 decides their area |
| TLC listening on `127.0.0.1` (`LoopbackTlc` in `statechart-tlc-bootstrap.jar`) | the skill's Java bootstrap |

## Runs

- **Green.** `gap_check.py test --stack dotnet -- --filter FullyQualifiedName~DynaDocs.Tests.Statechart`:
  81 passed, 0 failed, 0 skipped, aggregate 0 (`run-1797504654976-b171061b`), Linux, 8G cap.
- **Hostile environment.** The same run, with a `node` and a `java` that log every call put first on
  `PATH`, `JAVA` naming that `java`, `TLA2TOOLS` naming a missing jar, all three
  `DYDO_STATECHART_*_ROOT` overrides and `XDG_CACHE_HOME`, `XDG_DATA_HOME`, `XDG_STATE_HOME` and
  `XDG_CONFIG_HOME` pointing into one hostile folder: 81 passed, 0 skipped, aggregate 0
  (`run-1797505094326-b0cacfcd`). Neither hostile runtime ran, and no managed root got an entry. The
  folder's only new entries were the build's NuGet cache (under `XDG_DATA_HOME`) and Reqnroll's
  telemetry id (under `XDG_CONFIG_HOME`), both from the build and the test host, not dydo. A dead
  proxy was left out: the build's package restore failed under it before any row ran (twice, also
  with `NO_PROXY=nuget.org`). The sandbox's own proxy fence is part 1's F2 and P12.
- **The fixture bug the area run caught.** A failed exec handoff enters the runtime's working
  directory before its exec, so this process stayed in a sandbox folder its disposal deleted, and a
  later part 1 row failed with `getcwd()`. The owner rows now hand off from the current directory.

## Red-check record

The driver (kept out of the repo, like parts 1 and 2) applied each plant as exact source edits, ran
`gap_check.py test --stack dotnet -- --filter <selection>` under the 8G cap in this ticket's agent
slice, and wrote the original bytes back. Every red is a test failure. Plants in
`Services/Statechart/` unless named.

| Plant | Tests selected | Planted in | Red run | First failure |
|---|---|---|---|---|
| P42 a resume does not continue its request | `AnApprovedResume_*` | `StatechartFlow.cs` | 1 failed of 1 | `Assert.Equal()`: continued request differs |
| P43 an install proves readiness without SANY and TLC | `AnApprovedResume_*`, `AResumeWhoseComponents*` | `StatechartManaged.cs` | 3 failed of 4 | `Assert.Throws()`: no exception |
| P44 the renderer's readiness exit is ignored | `AResumeWhoseComponents*` | `StatechartReady.cs` | 1 failed of 3 (renderer) | `Assert.Throws()`: no exception |
| P45 a ready run skips readiness | `AReadyRun_*` | `StatechartFlow.cs` | 1 failed of 1 | `Assert.Equal()`: Java calls differ |
| P46 a ready run plans again | `AReadyRun_*` | `StatechartFlow.cs` | 1 failed of 1 | `Assert.Equal()`: exit differs |
| P47 a resumed run records any status | `AResumedRun_*` | `StatechartFlow.cs` | 1 failed of 3 (status 2) | `InvalidOperationException` from the store's own completion check |
| P48 a re-stamp writes no receipt | `AnUpdateThatKeepsTheLock_*` | `StatechartManaged.cs` | 1 failed of 1 | `Assert.Equal()`: release differs |
| P49 a re-stamp proves readiness without SANY and TLC | `AnUpdateThatKeepsTheLock_*` | `StatechartManaged.cs` | 1 failed of 1 | `Assert.Contains()`: no TLC call |
| P50 a re-stamp trusts its pre-wait scan | `ARunThatWaitedOnTheInstallLock_*` | `StatechartManaged.cs` | 1 failed of 1 | `Assert.DoesNotContain()`: a SANY call |
| P51 a runtime without its execute bit is ready | `AManagedRuntimeThatCannotExecute_*` | `StatechartManaged.cs` | 1 failed of 1 | `IOException`: the adopted Java cannot start |
| P52 an install sweeps nothing | `AnInstall_Sweeps*` | `StatechartManaged.cs` | 1 failed of 1 | `Assert.False()`: stage still there |
| P53 TLC runs raw | `TlcRunsOnlyThrough*` | `StatechartChecker.cs` | 1 failed of 1 | `Assert.Contains()`: no bootstrap on the classpath |
| P54 this release's skill is refused | `ThisReleasesInstalledSkill_*` | `StatechartSkill.cs` | 1 failed of 1 | exit 2 |
| P55 an earlier-release skill is verified as this release's | `AnInstalledSkillThatIsNot*` | `StatechartSkill.cs` | 1 failed of 2 (earlier release) | exit 3 |
| P56 an edited skill is not verified | `AnInstalledSkillThatIsNot*` | `StatechartSkill.cs` | 1 failed of 2 (edited) | exit 3 |
| P57 a completed owner cleans no stage | `ADrainedLifetime_*` | `PosixStatechartOwner.cs` | 1 failed of 1 | `Assert.Empty()`: stage left |
| P58 an owner that loses control cleans nothing | `ALostParent_*`, `LosingTheNpmLifetime_*` | `PosixStatechartOwner.cs` | 2 failed of 2 | `Assert.False()`: stage left |
| P59 a failed exec handoff is not an error | `AFailedHandoff_*` | `PosixStatechartLifetime.cs` | 1 failed of 1 | `Assert.Throws()`: no exception |
| P60 the execution lock is not inherited | `AContinuedHandoff_*` | `PosixStatechartLifetime.cs` | 1 failed of 1 | `Assert.True()`: the child holds no lock |
| P61 the owner does not load the continued request | `AContinuationOutsideTheOwnersStore_*` | `PosixStatechartOwner.cs` | 1 failed of 1 | `Assert.Throws()`: the failed exec's error, not a refusal |
| P62 a result before the drain is accepted | `AnUnprovenResult_*` | `PosixStatechartOwner.cs` | 1 failed of 4 (before the drain) | `Assert.Null()`: a verdict recorded |
| P63 a verdict of 2 completes the request | `AnUnprovenResult_*` | `PosixStatechartOwner.cs`, `StatechartRequests.cs` | 1 failed of 4 (verdict 2) | `IOException` from the completed request's output check |
| P64b a changed request is completed | `AnUnprovenResult_*` | `PosixStatechartOwner.cs` | 1 failed of 4 (changed) | `Assert.Null()`: a verdict recorded |
| P65 an accepted result records no verdict | `AHandedOffRequest_*` | `PosixStatechartOwner.cs` | 1 failed of 1 | `Assert.Equal()`: no verdict |
| P66 the drain stops no checking child | `TheDrain_*` | `PosixStatechartAnchor.cs` | 1 failed of 1 | `Assert.Equal()`: child exit 0, not 137 |
| P67 a child outside the group is attached | `AMalformedOrForeignControlFrame_*` | `PosixStatechartOwner.cs` | 1 failed of 4 (`attach:…:1`) | `TimeoutException`: the owner waits on |
| P68 a private mode's tool error exits 0 | `APrivateModeWithoutAValidChannel_*` | `Program.cs` | 3 failed of 3 | `Assert.Equal()`: exit 0 |
| P69 the channel keeps its socket file | `AConnectedOwner_*` | `PosixStatechartChannel.cs` | 1 failed of 1 | `Assert.False()`: socket file exists |
| P70 any ready frame is accepted | `ARuntimeThatAnswersAnotherReadyFrame_*` | `StatechartProtocol.cs` | 1 failed of 1 | `Assert.Throws()`: no exception |
| P71 an installed link is not resolved | `AManagedComponentWhoseLinkLeavesIt_*` | `StatechartInventory.cs` | 1 failed of 1 | `Assert.Equal()`: exit differs |
| P72 a crash-left extraction is not swept | `AnExtractionACrashLeftBehind_*` | `StatechartAssets.cs` | 1 failed of 1 | `Assert.False()`: stage still there |

First tries that did not count: P51, P54, P61 and P64 failed to compile (CA1416, CS0162, CS0649,
IDE0052); their recorded forms keep each member referenced. P63's first form planted only the
owner's verdict check and stayed green: the store's completion check refuses 2 as well, so the
recorded plant opens both. P64's first form planted only the owner's digest check and stayed green:
the request reload refuses a changed request too, so P64b opens both. P67's first run had no bound
on the owner session's exit wait and hung the driver until the host stopped it at two hours; the
bound above came from it. `LosingTheNpmLifetime_*`'s "stops control" now has its own plant, Q05 in
the round 1 fix record; P58 shows its cleanup.

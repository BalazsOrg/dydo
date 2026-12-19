---
area: project
type: reference
---

# DYD-3326 - Statechart rebuild, round 1 fix

[DYD-3547](https://linear.app/bodnar-balazs/issue/DYD-3547) closes the eight blockers of the
[DYD-3531 round 1 verdict](https://linear.app/bodnar-balazs/issue/DYD-3531) on PR #498 at
`b89fd07a2`. Test and record changes only. Where this record and the
[part 3 record](./dyd-1741-statechart-part3.md) disagree, this one is current.

## Blockers and the rows that close them

| # | Finding, checked against source | Rows now |
|---|---|---|
| 1 | Confirmed. The rig and the owner rows left this process's `TMPDIR` ambient, so the resolver, readiness and run (`StatechartResolver.cs:15-17`, `StatechartReady.cs:11-13`) handed the host temp folder to the owner for scratch and sockets. A temp root too long for `sun_path` sends sockets to `/tmp/dydo-statechart-UID` (`PosixStatechartSocket.cs:13-25`) | `StatechartSandbox.RequireSocketFits` refuses such a root before anything starts; the rig and the owner rows point `TMPDIR` at the row's temp, and private modes get it too. `StatechartHandoffTests.EveryOwnersScratch_LiesInTheRowsTempFolder`, `ATempFolderTooLongForASocket_IsRefusedBeforeAnythingStarts`; `AConnectedOwner_*` checks the row's own socket path |
| 2 | Confirmed: no row replaced or left unregistered a scratch path | `StatechartPosixOwnerTests.AReplacedScratchPath_IsRetainedWithItsReason_EvenAfterTheDrain`, `AReservedButUnregisteredScratch_IsRetainedWithItsReason` |
| 3 | Confirmed: the npm row drove the private owner only, and the substituted run hid `PosixStatechartRun` | `StatechartCancellationTests` (initial run, resume) through the built CLI; `StatechartHandoffTests.ARunWhoseRuntimeCannotExec_*`, `ACancelledRun_*` through the real POSIX run; the rig's substitute now publishes only for verdicts 0 and 1 |
| 4 | Confirmed | `MissingPrerequisites_*` now passes an explicit `--config` and checks each locked URL and integrity against the lock text (`StatechartRows.Locked`), not dydo's selector; `ChangedInputs_*` gains a view row; `ARequestAnEarlierReleaseSaved_*` (release, payload) and `ACompletedRequestOfAnEarlierPayload_*` pass the byte check and reach `ValidateIdentity`; `StatechartReadyRunTests.InputsChangedWhileTheResumeInstalls_*` changes the spec during the install, so only the check before continuing sees it; `AResumeWhoseDownloadFails_*` takes its host set from the lock text |
| 5 | Confirmed | `AnInstalledSkillThatIsNotThisReleases_*` varies release, protocol, payload and lock one at a time; `StatechartInstallSkillTests.AProjectsOwnSetupScript_IsLeftUntouched_AndTheEmbeddedInstallerRuns` seeds the project-root `setup-skills.mjs` (`about-dynadocs.md`) and names the embedded installer exactly |
| 6 | Confirmed: the fake always declared a length | `FakeDownloadServer.ServeUndeclared`; `AnUndeclaredDownloadOverItsBound_IsRefusedWhileStreaming_*`; the declared row now names its own refusal (`compressed bound`) |
| 7 | Confirmed | `StatechartReadyRunTests.ChangedInstalledContent_IsRepairedOnlyOnApproval_AndOnlyThatComponent`: a real stand-in install, ordinary bytes changed under a whole receipt, a repair plan that changes nothing, then a resume that fetches and replaces only that component |
| 8 | Confirmed | `StatechartFixtureTests` keeps two rows, each tagged `trap:` with its fixture pitfall (DYD-1734 step 13); the server-serves and stand-ins rows go, since every install and install-skill row shows both. `AFrameworkDependentDydo_ContinuesThroughItsOwnHostAndAssembly` and `ALinkThroughAnotherLinkThatLeavesTheArchive_*` are their own `trap:` rows |

Fixture changes beside them: `StatechartSandbox.Start` and `Finish` run dydo with standard input open;
`StatechartOwnerSession` moved to its own file, gained `ReserveAsync` and `CloseAsync`, and closes its
channel once.

## Runs

- **Confinement first.** Before any other affected row ran, the confinement rows alone:
  `StatechartHandoffTests`, `StatechartFixtureTests`, `AConnectedOwner_*` (`run-1797707698870-31c5a450`;
  the two handoff rows then needed the state root the flow always makes first, fixed after). The host
  temp folder held no `.statechart-*` or `CoreFxPipe_statechart-*` entry before or after.
- **The shared folder.** `/tmp/dydo-statechart-1000` already existed, empty, mode 700. Its change
  time read 19:50 before any of these runs, 20:18:58 after `run-1797707839647-50281cfc`, and 20:58:47
  after the full suite below. These changes are unattributed: other processes on the host use the
  folder, and a polling watcher that saw no listener can neither assign nor exclude a short-lived socket.
- **Why the rows should not reach the fallback.** By source, not by observation:
  `PosixStatechartSocket.For` falls back only when `TMPDIR/CoreFxPipe_statechart-` plus 32 hex digits
  reaches 108 bytes, and `RequireSocketFits` refuses every row whose temp folder would. Every process
  that opens a control channel (this process, the owner, its anchor, private relaunches) gets the
  row's temp folder; the checking children that get the owner's longer scratch temp open none. No test
  outside `DynaDocs.Tests/Statechart/` launches a statechart process: the three other mentions are
  command strings.
- **F6 and F8 were not enclosed.** Both remove confinement on purpose, and both ran with this process's
  ambient temp, the host's `/tmp`. Their owner scratch and control sockets were made there and removed
  by the owner. Round 2 runs any such plant inside an owned outer temp ([round 2](./dyd-1741-statechart-fix2.md)).
- **Final.** On `37f02c8e7`, through the gate lock: the area, 99 passed, 0 failed, 0 skipped, aggregate
  0 (`run-1797710015502-9c92b8d1`); the full suite, 4621 passed, 0 failed, 12 skipped (none
  statechart), aggregate 0 (`run-1797710087813-9c23769f`).

## Red-check record

The driver (out of the repo) applied each plant, ran its selection through `/var/tmp/dydo-gate-lock.sh`
and the facade under the 8G cap, and wrote the original bytes back. Plants in `Services/Statechart/`
unless named; F plants are in the fixture. 27 plants: F6-F8 and Q01-Q24. The DYD-3547 receipt's "28"
was a miscount.

| Plant | Tests selected | Planted in | Red run | First failure |
|---|---|---|---|---|
| F6 the rig leaves `TMPDIR` ambient | `EveryOwnersScratch_*` | `StatechartReadyRig.cs` | 1 failed of 1 | `Assert.All()`: scratch outside the row's temp |
| F7 the sandbox refuses no temp root | `ATempFolderTooLongForASocket_*` | `StatechartSandbox.cs` | 1 failed of 1 | `Assert.Throws()`: no exception |
| F8 the owner rows leave `TMPDIR` ambient | `AConnectedOwner_*` | `StatechartPosixOwnerTests.cs` | 1 failed of 1 | `TimeoutException`: the owner never reaches the row's socket |
| Q01 a replaced scratch path is cleaned as the owner's | `AReplacedScratchPath_*` | `StatechartScratch.cs` | 1 failed of 1 | `Assert.Null()`: `cleaned` acknowledged |
| Q02 a replaced scratch path keeps no reason | `AReplacedScratchPath_*` | `StatechartScratch.cs` | 1 failed of 1 | `Assert.Contains()`: no journal reason |
| Q03 unregistered scratch keeps no reason | `AReservedButUnregistered*` | `StatechartScratch.cs` | 1 failed of 1 | `Assert.Equal()`: reason count |
| Q04 the public command ignores its npm lifetime | `StatechartCancellationTests` | `Program.cs` | 2 failed of 2 | `TimeoutException`: dydo waits on past the sandbox bound |
| Q05 the owner ignores its npm lifetime | `LosingTheNpmLifetime_*` | `PosixStatechartOwner.cs` | 1 failed of 1 | `TimeoutException`: the owner waits on |
| Q06 the run skips its handoff | `ARunWhoseRuntimeCannotExec_*` | `PosixStatechartRun.cs` | 1 failed of 1 | `Assert.Throws()`: no exception |
| Q07 a cancelled run hands off | `ACancelledRun_*` | `PosixStatechartRun.cs` | 1 failed of 1 | `Assert.ThrowsAny()`: the exec's error, not a cancellation |
| Q08 an explicit config is ignored | `MissingPrerequisites_*` | `StatechartRequest.cs` | 1 failed of 1 | `Assert.Equal()`: config differs |
| Q09 the plan names another URL | `MissingPrerequisites_*` | `StatechartFlow.cs` | 1 failed of 1 | `Assert.Equal()`: URL differs |
| Q10 the plan names another integrity | `MissingPrerequisites_*` | `StatechartFlow.cs` | 1 failed of 1 | `Assert.Equal()`: integrity differs |
| Q11 a changed view is not compared | `ChangedInputs_*` | `StatechartRequest.cs` | 1 failed of 3 (view) | `Assert.Contains()`: no fresh-plan message |
| Q12 the saved release is not compared | `ARequestAnEarlierReleaseSaved_*` | `StatechartRequest.cs` | 1 failed of 2 (release) | `Assert.Contains()`: not refused as stale |
| Q13 the saved payload is not compared | `ARequestAnEarlierReleaseSaved_*`, `ACompletedRequestOfAnEarlierPayload_*` | `StatechartRequest.cs` | 2 failed of 3 (payload rows) | `Assert.Contains()`: not refused as stale |
| Q14 resume skips the check before continuing | `InputsChangedWhileTheResumeInstalls_*` | `StatechartFlow.cs` | 1 failed of 1 | `Assert.Throws()`: no exception |
| Q15 the skill's protocol is not compared | `AnInstalledSkillThatIsNot*` | `StatechartSkill.cs` | 1 failed of 5 (protocol) | exit 3 |
| Q16 the skill's payload is not compared | `AnInstalledSkillThatIsNot*` | `StatechartSkill.cs` | 1 failed of 5 (payload) | exit 3 |
| Q17 the project's setup script projects | `AProjectsOwnSetupScript_*` | `StatechartSkill.cs` | 1 failed of 1 | `Assert.Equal()`: Node call differs |
| Q18 install-skill overwrites the project's setup script | `AProjectsOwnSetupScript_*` | `StatechartSkill.cs` | 1 failed of 1 | `Assert.Equal()`: script bytes differ |
| Q19 the streamed bound is ignored | `AnUndeclaredDownloadOverItsBound_*` | `StatechartDownloads.cs` | 1 failed of 1 | `Assert.Contains()`: refused only at verification |
| Q20 the declared bound is ignored | `ADownloadOverItsCompressedBound_*` | `StatechartDownloads.cs` | 1 failed of 1 | `Assert.Contains()`: refused only while streaming |
| Q21 installed content is not compared | `ChangedInstalledContent_*` | `StatechartManaged.cs` | 1 failed of 1 | `Assert.Equal()`: exit differs |
| Q22 a repair fetches every component | `ChangedInstalledContent_*` | `StatechartManaged.cs` | 1 failed of 1 | `Assert.Equal()`: requests differ |
| Q23 the continuation drops the dydo assembly | `AFrameworkDependentDydo_*` | `StatechartFlow.cs` | 1 failed of 1 | `Assert.Equal()`: continuation differs |
| Q24 links are not expanded while resolving | `ALinkThroughAnotherLink*` | `StatechartLinks.cs` | 1 failed of 1 | `Assert.Contains()`: not refused as leaving the root |

First tries that did not count: Q07 failed to compile (IDE0060); its recorded form keeps `token`
referenced. Q24 stayed green while the composed-link row asserted only "link", which other link
refusals also print; the row now asserts the trap's own reason, "leaves its root". Q04 and Q05 show as
timeouts: a run that ignores its lifetime waits on, so the bounded wait is how it shows.

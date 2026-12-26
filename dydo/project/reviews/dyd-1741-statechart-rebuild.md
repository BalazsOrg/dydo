---
area: project
type: reference
---

# DYD-3326 - The `dydo statechart` tests, rebuilt from the spec

[DYD-3326](https://linear.app/bodnar-balazs/issue/DYD-3326) on base
`51d4bdaa8b4a6e45ec4fa3e83fc2a5a7f4ba7fc5`, one area of
[DYD-1741](https://linear.app/bodnar-balazs/issue/DYD-1741). The method is DYD-1734's, written down
in [the guard-hook record](./dyd-1734-guard-hook-rebuild.md). This record is the authors'; it claims
no independent review.

The ticket is cut into four parts on one branch. Each part fills its own sections below.

| Part | Ticket | Scope |
|---|---|---|
| 1 | [DYD-3331](https://linear.app/bodnar-balazs/issue/DYD-3331) | the wipe, this behaviour list, the shared fixtures, this skeleton, the `install-skill` and `doctor` command-line cases |
| 2 | part 2 | plan and `resume`: downloads, archives and locks against the fake server |
| 3 | part 3 | checking and the POSIX lifecycle |
| 4 | part 4 | the Windows .NET selection only; no Windows rows or plants (B01, B24-B28 Windows stay open) |

## The wipe

Commit `d79cb3790` deleted the 16 test files the ticket lists, from `DynaDocs.Tests/Statechart/`.
The trap pass reads them from its parent, `51d4bdaa8`. The helper files beside them
(`StatechartStandIns.cs`, `StatechartTestBinary.cs`, `StatechartTestDirectory.cs`,
`StatechartOfflineProcess.cs`, `StatechartLeftovers.cs`) were not on the list and stayed until
[the 4.0.1 merge](./dyd-1741-statechart-target.md), which deleted the unused ones.

Part 4 (DYD-3334, reduced scope) dropped the six deleted tests from the Windows selection in
`DynaDocs.Tests/coverage/dotnet-platforms.json`: no rebuilt row runs on Windows. Balázs needs no Windows proof (relayed by the coordinator, 17 Dec).

## Behaviour list

From `dydo/reference/dydo-commands-utilities.md` (the four statechart sections and Exit Codes) and
[DR 062](../decisions/062-statechart-invocation-manages-prerequisites.md). Each behaviour gets a
boundary or end-to-end case in the part named. The case column is filled as cases land.

| # | Behaviour | Source | Part | Cases |
|---|---|---|---|---|
| B01 | Runs on Windows and Linux; other platforms are refused | utilities, statechart | 1 (Linux), 4 | `StatechartRuntimeTests.ARuntimeWithoutLockedComponents_*` (3 rows), [ported with the 4.0.1 merge](./dyd-1741-statechart-target.md) |
| B02 | Captures the caller and the original model inputs (`SPEC.tla`, `--config`, `--view`, `--out`, `--skill`) | utilities, statechart | 2 || `StatechartPlanTests.MissingPrerequisites_*` (caller, spec, config, view and output in the plan) |
| B03 | Missing prerequisites produce a locked JSON plan, a structured event and a saved request, exit 3, naming `dydo statechart resume --request ABSOLUTE_REQUEST_JSON` | utilities, statechart; DR 062 §2 | 2 || `MissingPrerequisites_*`, `ThePlan_ListsOnlyWhatTheMachineLacks_*` (2 rows) |
| B04 | The initial invocation starts no installer: no download, no managed write | utilities, statechart | 2 || `MissingPrerequisites_*`, `ThePlan_ListsOnlyWhatTheMachineLacks_*`: no dependency root, no request to the fake server, no stand-in call past its probe |
| B05 | A verified ready invocation checks the model offline, without installing or asking again | utilities, statechart; DR 062 §1 | 3 | [part 3](./dyd-1741-statechart-part3.md) |
| B06 | An explicit invalid override (`JAVA`, `TLA2TOOLS`) is an error | DR 062 §1 | 2 || `AnInvalidExplicitOverride_*` (3 rows: missing `JAVA`, `JAVA` older than 11, `TLA2TOOLS` not the locked jar) |
| B07 | Only complete checker verdicts 0 and 1 publish output | utilities, statechart | 3 | part 3 |
| B08 | `--skill DIR` verifies the installed skill's release, protocol, payload and file identities before checking; an unchanged skill from an earlier release is refused with the `install-skill` command that updates it | utilities, install-skill | 3 | part 3 |
| B09 | `resume` takes the absolute saved request, and verifies its saved inputs and request, payload and lock identities | utilities, resume; DR 062 §4 | 2 || `StatechartResumeTests.ARequestPathThatIsNotTheSavedAbsoluteOne_*` (2 rows), `AnEditedSavedRequest_*` |
| B10 | `resume` installs missing locked prerequisites into the planned managed roots: downloads bounded and checked against the lock, archives extracted safely, under the dependency lock | utilities, resume; DR 062 §4 | 2 || `StatechartInstallTests` (in process, test-built lock entry served by the fake server): `AServedArchiveThatDiffersFromItsLock_*`, `ADownloadOverItsCompressedBound_*`, `ADownloadTheServerDoesNotHave_*`, `ALockedArchiveThatWouldWriteOutside_*` (4 rows), `AnInstall_WaitsForTheDependencyLock`; `StatechartResumeTests.AResumeWhoseDownloadFails_*` asks the fake for the locked host only |
| B11 | `resume` proves readiness, publishes its receipt atomically and continues the captured chart | utilities, resume; DR 062 §4 | 3 || part 3 |
| B12 | A local flag, token or receipt is never host approval | utilities, resume; DR 062 §3 | 2 || `ADamagedManagedComponent_*` (a local readiness receipt adopts nothing), `ACompletedRequestWhoseOutputChanged_*` (a completion receipt is no success) |
| B13 | Failure, denial and cancellation are non-success and preserve the pending request; no checker starts on an unverified plan | utilities, resume; DR 062 §5 | 2 || `AResumeWhoseDownloadFails_*`, `ChangedInputs_*`, `AnEditedSavedRequest_*`, `ACompletedRequestWhoseOutputChanged_*`; every `StatechartInstallTests` row places nothing |
| B14 | Changed inputs require a fresh plan | utilities, resume | 2 || `ChangedInputs_RefuseTheResume_*` (2 rows: spec, config) |
| B15 | A completed request returns its recorded verdict only while its output still matches | utilities, resume | 2 || `ACompletedRequest_ReturnsItsRecordedVerdict_*` (2 rows: 0, 1), `ACompletedRequestWhoseOutputChanged_*` |
| B16 | Managed dependencies live in a folder named for their lock; a changed lock installs into a new folder and keeps the old one | utilities, resume; DR 062 Consequences | 2 || `MissingPrerequisites_*` (each destination under the lock's folder), `AResumeWhoseDownloadFails_*` (another lock's folder unchanged) |
| B17 | Extracted assets are kept per release and payload; assets failing verification are extracted again offline | utilities, resume; DR 062 Consequences | 2 || `ExtractedAssets_AreKeptPerReleaseAndPayload_*`, `AnAssetFolderWithoutItsReceipt_*` |
| B18 | An update that keeps the lock re-verifies the install and re-stamps it with no download or consent | DR 062 Consequences | 3 || part 3 |
| B19 | Managed content failing verification yields an approval-required repair plan; nothing managed is replaced without it | DR 062 Consequences | 2 || `ADamagedManagedComponent_*`, `AStoreWithForeignEntries_*` |
| B20 | `install-skill` installs the embedded skill into the explicitly named absolute project and projects it into both agent discovery roots | utilities, install-skill | 1 | `StatechartInstallSkillTests.IntoAFreshProject_*`, `WithoutAnAbsoluteProjectRoot_*` (2 rows). The projection's own output is the skill's Node installer's; the row proves dydo hands it the named project |
| B21 | The skill's receipt records its installed files; after an update, a skill whose files still match that record is replaced with this release's | utilities, install-skill; DR 062 Consequences | 1 | `AnUnchangedEarlierReleaseSkill_*` (recorded row), `ALocallyEditedSkill_*` (recorded row) |
| B22 | A receipt without that record is replaced only when its files are already this release's | utilities, install-skill | 1 | `AnUnchangedEarlierReleaseSkill_*`, `ALocallyEditedSkill_*` (unrecorded rows) |
| B23 | Foreign skills, local edits and any project setup script stay untouched; the refusal names the changed files and the remedy | utilities, install-skill | 1 | `ALocallyEditedSkill_*` (2 rows), `AForeignSkill_*`; the setup script has no row yet, see below |
| B24 | On Windows, `doctor` verifies and extracts the installed payload, then inspects local Node and Java candidates and an explicit TLC jar, without downloads, probing hidden under registered native ownership | utilities, doctor | 4 | |
| B25 | `doctor`'s diagnostic JSON tells candidate compatibility from verified checking readiness | utilities, doctor | 4 | |
| B26 | `doctor` exit 2 means checking readiness is not established; it is never a chart verdict or installation approval | utilities, doctor | 1 (Linux), 4 | `StatechartDoctorTests.Doctor_*` (2 rows: no runtimes, compatible stand-ins on PATH) |
| B27 | `doctor` changes no PATH, home settings or managed prerequisites | utilities, doctor | 1 (Linux), 4 | `StatechartDoctorTests.Doctor_*`: the sandbox is unchanged, no stand-in ran, the fake server saw no request |
| B28 | Checking runs under native ownership with registered scratch and startup gates; only authoritative drain authorizes cleanup; uncertainty retains scratch and a durable reason | DR 062 §6 | 3 (POSIX), 4 (Windows) | part 3 (POSIX) |
| B29 | On Linux, TLC through the loopback bootstrap listens only on `127.0.0.1` | DR 062 Clarification | 3 | part 3 |
| B30 | Exit codes: `0` success, `1` failure, `2` tool error; plus the statechart-specific `3` (plan saved) | utilities, Exit Codes and statechart | every part | part 1: `0` and `2` in every install-skill and doctor row |

Open in part 1:
- B01's refusal cannot run on Linux or Windows, the two platforms CI has. Its proof is a plant on
  the platform check; part 2 decides where it sits.
- B23's "project setup script": the spec does not say where such a script lives. No row yet.

Part 2 (DYD-3332):
- B11 (readiness, atomic receipt, continue) and B18 (re-stamp) move to part 3. Both need stand-in
  Node and Java that pass the native ready/go gate and the TLC readiness model, the stand-ins part 3
  needs for B05 and B28. The old `StatechartStandIns.cs` already holds such scripts. The release's
  lock names HTTPS hosts, so the CLI can never install from the fake server. In-process, the flow's
  resolver reads the test host's `PATH`, which is not hermetic. So part 2's install rows drive
  `StatechartManaged` directly and fail before readiness; a ready install can go the same way, with
  private relaunches through the built dydo.
- B01's refusal: still only a plant (P14 below). Part 4 decides whether hosted CI can show it.
- `AnInstall_WaitsForTheDependencyLock` observes a two-second window to show that no download
  happens while the lock is held. It is the one timed row in the area: a should for review.
- No part 2 file uses the five old helper files; they reference only each other.

## Shared fixtures

All under `DynaDocs.Tests/Statechart/`, Linux only:

- `StatechartSandbox`: one row's machine under `FixtureRoot` (the guard-hook fixture root, step 14).
  It spawns the built `dydo statechart` with scratch `HOME`, XDG cache, data, state and config
  homes, `TMPDIR`, and a `PATH` that is only its own `bin`. It clears every `DYDO_*`, `GIT_*`,
  `XDG_*`, `NODE_*`, `NPM_*`, `JAVA_*`, `_JAVA_*` and `JDK_*` variable, `JAVA`, `TLA2TOOLS`,
  `NO_PROXY`, `GH_REPO`, `CLAUDE_CONFIG_DIR` and `CODEX_HOME`, and points every proxy variable at
  its fake server. `Snapshot()` lists every file with its length and SHA-256.
- `FakeDownloadServer`: a TCP listener on `127.0.0.1`, port 0. It serves registered bytes by path,
  serves absolute-form proxy requests the same way, refuses `CONNECT`, and logs every request line.
- `StatechartStandInRuntimes`: POSIX `node` and `java` scripts of shell builtins. Each answers its
  version probe with the row's version and logs every other call.
- `StatechartFixtureTests`: the fixture rows, one per fixture job.

### The hermeticity checklist

| Input | Read by | Fixture control | Proved by |
|---|---|---|---|
| `PATH` | Node and Java discovery, the projection installer | only the sandbox `bin`, holding stand-ins or nothing | fixture row, install-skill and doctor rows |
| `HOME`, `XDG_CACHE_HOME`, `XDG_DATA_HOME`, `XDG_STATE_HOME` | the managed asset, dependency and state roots | scratch folders | doctor rows (snapshot) |
| `XDG_CONFIG_HOME` | Reqnroll's telemetry id, Node tools | scratch folder | fixture row |
| `DYDO_STATECHART_*_ROOT` | the managed roots' overrides | cleared | fixture row |
| `JAVA`, `TLA2TOOLS`, `JAVA_*` | the explicit overrides | cleared | fixture row |
| `HTTP_PROXY`, `HTTPS_PROXY`, `ALL_PROXY`, `NO_PROXY` | .NET's default proxy | every proxy is the fake server; the bypass list is cleared, so a request to the network reaches the fake and is refused | fixture rows, doctor rows |
| `TMPDIR` | scratch, the runtime's diagnostic socket | sandbox `tmp`; `DOTNET_EnableDiagnostics=0` keeps the host's socket out of it | install-skill rows (snapshot) |
| A `dydo.json` above the temp folder, the filesystem root | the fixture allocation | `FixtureRoot` refuses both | the guard-hook fixture rows |

Part 3 ran the hostile-environment pass over the whole area; see its record.

## Out of area, and where each cut goes

Filled by the trap passes of parts 2 and 3.

| Deleted rows at `51d4bdaa8` | What they test | Goes to |
|---|---|---|

## Traps

Filled by the trap passes of parts 2 and 3.

| Trap | Old test | Ported as | Or dropped because |
|---|---|---|---|
| A framework-dependent dydo's continuation must start its own dotnet host and assembly | `StatechartPublicFlowTests.AFrameworkDependentLaunchContinuesThroughTheSameHostAndAssembly` | `MissingPrerequisites_*`, the continuation assert (P40) | |
| A JetBrains runtime in the caller's folder was taken for Java outside Windows | `StatechartPublicFlowTests.AnIdeJavaIsNeverLookedForOutsideWindows` | `AJetBrainsRuntimeInTheCallersFolder_*` (P39) | |
| A link through another link leaves the root although its lexical target stays inside | `StatechartArchiveTests.ComposedLinksThatLeaveTheRootRejectBeforeAnyLinkExists` | `ALockedArchiveThatWouldWriteOutside_*`, the composed-link row (P37) | |
| Archive entry and expanded-byte bounds | `StatechartArchiveTests.ExpandedBytesAndEntryCountAreStreamedBounds` | | no real bug carried; a row through the install needs a 20,001-entry or 1 GiB archive, and every archive is pinned by its lock's hash first |
| Duplicate and case-colliding entries | `StatechartArchiveTests.DuplicateCaseCollisionAndFileAncestorReject` | | no real bug carried; a lock-pinned archive cannot change between releases |
| Mac JRE layout and hard links | `StatechartArchiveTests.GzipTarRetainsMacJreLayoutAndMaterializesOnlyContainedHardlinkContent` | | macOS is not a supported platform (B01); hard links go with B11's ready install in part 3 |
| A waiting re-stamp finds the holder's re-stamp | `StatechartManagedTests.ARestampThatWaitedOnTheLock_FindsTheHoldersRestamp_AndDoesNothing` | part 3 | |
| A managed runtime that lost its execute bit is not ready | `StatechartManagedTests.AManagedRuntimeThatCannotExecute_IsNotReady_AndIsLeftInPlace` | part 3 | |
| Crash-left stages and receipt temp files are swept | `StatechartManagedTests.CrashLeftStagesAndReceiptTempFiles_*` | part 3 | |

Every other old row in `StatechartPublicFlowTests`, `StatechartPrerequisitesTests`,
`StatechartDownloadsTests`, `StatechartArchiveTests`, `StatechartLockTests` and
`StatechartManagedTests` stays deleted: a part 2 boundary row covers its behaviour, or it tested an
internal seam (the lock primitive's own bound, version parsing, archive staging) that no user meets
apart from the rows above. Publication rows (`OnlyACompleteVerdict*`, `AnIncompleteStage*`,
`PublicationReplaces*`) test the Windows publication: part 4's B07 (see part 3's record).

## Counts and times

Same runner, `gap_check.py test --stack dotnet -- --filter FullyQualifiedName~DynaDocs.Tests.Statechart`.

| | Cases (rows) | Test duration | Wall (facade) |
|---|---|---|---|
| Old area | about 225 rows in 16 classes | | |
| Part 1 | 10 methods, 14 rows (10 command rows, 4 fixture rows), 0 skipped | 2 s | |
| Part 2 | 29 methods, 42 rows (part 1's 14 plus 28: plan 11, resume 9, install 8), 0 skipped | 10 s | |
| Part 3 | 55 methods, 81 rows (part 2's 42 plus 39: ready run 16, owner 20, skill check 3), 0 skipped | 26 s | |

Part 1's green run: `run-1797491081369-2a30ab57`, 14 passed, exit 0, on `d79cb3790` plus part 1's
uncommitted files. Old-area times and wall times come with part 3's full run.

## Red-check record

Each plant is an exact source edit, run through the facade under the memory cap, then restored
with `git checkout`.

Part 1's driver (kept out of the repo, like DYD-1734's) applied each plant, ran
`python3.14 DynaDocs.Tests/coverage/gap_check.py test --stack dotnet -- --filter <selection>` in one
gate slot under the 8G cap, and wrote the original bytes back. Two first tries, P04 and F2, failed
to compile (IDE0060, IDE0052); their recorded plants keep the member referenced, as DYD-1734 step 6
says. Every red below is a test failure, not a compile error.

| Plant | Tests selected | Planted in | Red run | First failure |
|---|---|---|---|---|
| P01 install places no skill | `IntoAFreshProject_*` | `Services/Statechart/StatechartSkill.cs` | 1 failed of 1 | exit 0 (no `SKILL.md`) |
| P02 projection never runs | `IntoAFreshProject_*` | `StatechartSkill.cs` | 1 failed of 1 | `Assert.Single()`: no Node call |
| P03 a recorded local edit is ignored | `ALocallyEditedSkill_*` | `StatechartSkill.cs` | 1 failed of 2 (the recorded row) | exit 0 |
| P04 an unrecorded local edit is ignored | `ALocallyEditedSkill_*` | `StatechartSkill.cs` | 1 failed of 2 (the unrecorded row) | exit 0 |
| P05 an unchanged earlier release is refused | `AnUnchangedEarlierReleaseSkill_*` | `StatechartSkill.cs` | 2 failed of 2 | exit 2 |
| P06 a foreign skill without a receipt is replaced | `AForeignSkill_*` | `StatechartSkill.cs` | 1 failed of 1 | exit 0 |
| P07 a relative root is resolved | `WithoutAnAbsoluteProjectRoot_*` | `StatechartSkill.cs` | 1 failed of 2 (relative) | exit 0 |
| P08 a missing root defaults to the working directory | `WithoutAnAbsoluteProjectRoot_*` | `Commands/StatechartCommand.cs` | 1 failed of 2 (missing) | exit 0 |
| P09 doctor exits 0 | `StatechartDoctorTests` | `StatechartCommand.cs` | 2 failed of 2 | exit 0 |
| P10 doctor claims readiness | `StatechartDoctorTests` | `StatechartCommand.cs` | 2 failed of 2 | `Assert.DoesNotContain()`: `"ready":true` found |
| P11 doctor creates the managed dependency root | `StatechartDoctorTests` | `StatechartCommand.cs` | 2 failed of 2 | snapshot differs |
| P12 doctor downloads | `StatechartDoctorTests` | `StatechartCommand.cs` | 2 failed of 2 | `Assert.Empty()`: the fake server saw a request |
| P13 doctor probes Node on PATH | `StatechartDoctorTests` | `StatechartCommand.cs` | 1 failed of 2 (stand-ins on PATH) | `Assert.Empty()`: a Node call |
| F1 the sandbox keeps the machine PATH | `StatechartFixtureTests.Sandbox_*` | `StatechartSandbox.cs` | 1 failed of 1 | `KeyNotFoundException`: `PATH` |
| F2 the sandbox sets no proxy | `Sandbox_*`, `StatechartDoctorTests` | `StatechartSandbox.cs` | 1 failed of 3 (the fixture row) | `Assert.Equal()`: proxy differs |
| F3 the fake server logs nothing | `StatechartFixtureTests.FakeServer_*` | `FakeDownloadServer.cs` | 2 failed of 2 | `Assert.Equal()`: request log differs |
| F4 a stand-in logs no call | `StandIns_*`, `IntoAFreshProject_*` | `StatechartStandInRuntimes.cs` | 2 failed of 2 | `Assert.Single()`: no call logged |

F2 leaves the doctor rows green: doctor makes no request, so only the fixture row guards the
proxy. P12 shows the proxy fence end to end while it is in place.

Part 2's 29 plants (P14-P41, F5) are in [its own red-check record](./dyd-1741-statechart-plants-part2.md).

## Related

- [The guard-hook rebuild](./dyd-1734-guard-hook-rebuild.md)
- [Part 2's red-check record](./dyd-1741-statechart-plants-part2.md)
- [Part 3: cases, traps and plants](./dyd-1741-statechart-part3.md)
- [Round 1 fix: blockers, rows and plants](./dyd-1741-statechart-fix1.md)
- [Round 2 fix](./dyd-1741-statechart-fix2.md)
- [Round 3 fix](./dyd-1741-statechart-fix3.md)
- [Brought onto dydo 4.0.1: the target's changes, ported](./dyd-1741-statechart-target.md)

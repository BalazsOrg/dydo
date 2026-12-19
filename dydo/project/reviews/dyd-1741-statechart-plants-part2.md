---
area: project
type: reference
---

# DYD-3326 - Statechart red-check record, part 2

Part 2's ([DYD-3332](https://linear.app/bodnar-balazs/issue/DYD-3332)) plants for
[the statechart rebuild](./dyd-1741-statechart-rebuild.md), kept here so each record file stays
under the size limit. The behaviour list, traps and counts are in the main record.

### Part 2

The same kind of driver, kept out of the repo, ran each plant in one gate slot under the 8G cap,
with `FullyQualifiedName~` the selection named, then wrote the original bytes back. Every red is
a test failure. Plants in `Services/Statechart/` unless named.

| Plant | Tests selected | Planted in | Red run | First failure |
|---|---|---|---|---|
| P14 Linux is refused (B01's check on the path) | `MissingPrerequisites_*` | `StatechartFlow.cs` | 1 failed of 1 | exit 2 |
| P15 missing prerequisites exit 0 | `MissingPrerequisites_*` | `StatechartFlow.cs` | 1 failed of 1 | exit 0 |
| P16 planning creates the dependency root | `MissingPrerequisites_*`, `ThePlan_*` | `StatechartFlow.cs` | 1 failed of 3 | `Assert.False()`: dependency root exists |
| P17 planning starts the download | `MissingPrerequisites_*` | `StatechartFlow.cs` | 1 failed of 1 | `Assert.False()`: dependency root exists |
| P18 the plan lists every component | `ThePlan_*` | `StatechartFlow.cs` | 1 failed of 2 (compatible row) | `Assert.Equal()`: missing list differs |
| P19 a missing explicit `JAVA` falls back to `PATH` | `AnInvalidExplicitOverride_*` | `StatechartPrerequisites.cs` | 1 failed of 3 | exit 3 |
| P20 an old explicit `JAVA` is dropped, not refused | `AnInvalidExplicitOverride_*` | `StatechartResolver.cs` | 1 failed of 3 | exit 3 |
| P21 `TLA2TOOLS` is ignored | `AnInvalidExplicitOverride_*` | `StatechartPrerequisites.cs` | 1 failed of 3 | exit 3 |
| P22 damaged content is not planned for repair | `ADamagedManagedComponent_*` | `StatechartManaged.cs` | 1 failed of 1 | `Assert.Equal()`: repair list differs |
| P23 a store with foreign entries is accepted | `AStoreWithForeignEntries_*` | `StatechartManaged.cs` | 1 failed of 1 | exit 3 |
| P24 a changed extracted asset is kept | `ExtractedAssets_*`, `AnAssetFolder*` | `StatechartAssets.cs` | 1 failed of 2 | `Assert.Equal()`: file bytes differ |
| P25 an asset folder without its receipt is replaced | `ExtractedAssets_*`, `AnAssetFolder*` | `StatechartAssets.cs` | 1 failed of 2 | exit 3 |
| P26 resume skips the saved input check | `ChangedInputs_*` | `StatechartFlow.cs` | 2 failed of 2 | `Assert.Contains()`: no fresh-plan message |
| P27 resume skips the saved request identity | `AnEditedSavedRequest_*` | `StatechartRequests.cs` | 1 failed of 1 | `Assert.Empty()`: the fake server saw a request |
| P28 a relative request path is accepted | `ARequestPathThatIsNotTheSavedAbsoluteOne_*` | `StatechartRequests.cs` | 1 failed of 2 (relative) | `Assert.Empty()`: a request |
| P29 a request outside the store is accepted | `ARequestPathThatIsNotTheSavedAbsoluteOne_*` | `StatechartRequests.cs` | 1 failed of 2 (outside) | `Assert.Empty()`: a request |
| P30 a completed request ignores changed output | `ACompletedRequest*` | `StatechartRequests.cs` | 1 failed of 3 (changed output) | exit 0 |
| P31 a completed request is not replayed | `ACompletedRequest*` | `StatechartFlow.cs` | 2 failed of 3 (both verdicts) | exit 2 |
| P32 a failed resume deletes the request | `AResumeWhoseDownloadFails_*` | `StatechartFlow.cs` | 1 failed of 1 | `Assert.True()`: request missing |
| P33 an install removes other locks' folders | `AResumeWhoseDownloadFails_*` | `StatechartManaged.cs` | 1 failed of 1 | `DirectoryNotFoundException` from the row's snapshot of the removed folder |
| P34 a download is not checked against its lock | `AServedArchiveThatDiffersFromItsLock_*` | `StatechartDownloads.cs` | 1 failed of 1 | `Assert.Throws()`: not an `IOException` (the gzip reader's) |
| P35 the compressed bound is ignored while downloading | `ADownloadOverItsCompressedBound_*` | `StatechartDownloads.cs` (declared and streamed checks) | 1 failed of 1 | `Assert.Contains()`: "bound" not in the oversize message |
| P36 archive entry names are not validated | `ALockedArchiveThatWouldWriteOutside_*` | `StatechartArchive.cs` | 2 failed of 4 (path rows) | `Assert.Contains()`: "path" not in the message |
| P37 a link leaving the archive root is followed | `ALockedArchiveThatWouldWriteOutside_*` | `StatechartLinks.cs` | 2 failed of 4 (link rows) | `Assert.Contains()`: "link" not in the message |
| P38 an install takes another lock file | `AnInstall_WaitsForTheDependencyLock` | `StatechartManaged.cs` | 1 failed of 1 | `Assert.False()`: the install finished while the lock was held |
| P39 an IDE Java is looked for outside Windows | `AJetBrainsRuntimeInTheCallersFolder_*` | `StatechartResolver.cs` | 1 failed of 1 | `Assert.Contains()`: `java` not missing |
| P40 the continuation drops the dydo assembly | `MissingPrerequisites_*` | `StatechartFlow.cs` | 1 failed of 1 | `Assert.Equal()`: continuation differs |
| P41 dependencies are not in a folder named for their lock | `MissingPrerequisites_*` | `StatechartManaged.cs` | 1 failed of 1 | `Assert.Equal()`: destination differs |
| F5 the sandbox drops a row's extra variables | `AnInvalidExplicitOverride_*` | `DynaDocs.Tests/Statechart/StatechartSandbox.cs` | 3 failed of 3 | exit 3 |

Three first tries did not count. P35's first form left `limit` unused and failed to compile
(IDE0060); its recorded form keeps it referenced. P36's first form removed only the `..` and
leading-`/` tests, and the trailing-dot and empty-part tests still refused both names; its recorded
form skips the whole name check. P37's first form stayed green because the escaping target did not
exist and was refused as a broken link; the link rows now hold a decoy named like the target.
Several checks are layered on purpose, so each recorded plant names the one layer a row can still
see.


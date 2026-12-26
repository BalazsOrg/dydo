---
area: project
type: reference
---

# DYD-3326 - Statechart rebuild, brought onto dydo 4.0.1

The rebuilt suite was cut from `feature/dydo-4-0-0` at `107394cea`. This record says what happened to every
statechart test change made in the target between that commit and `29a786ee5`, the tip of
`feature/dydo-4-0-1` it was merged onto. It is the author's; it claims no independent review. Where it
disagrees with [the rebuild record](./dyd-1741-statechart-rebuild.md), this one is current.

## The merge

Merge `eacde0f2a`, parents `29a786ee5` (target) and `74b4921d1` (rebuild). Six files conflicted:

| File | Target's intent | Rebuild's intent | Resolution |
|---|---|---|---|
| `StatechartManagedTests`, `StatechartPosixLifecycleTests`, `StatechartPrerequisitesTests`, `StatechartPublicFlowTests`, `StatechartReadyTests` | follow two product changes, below | delete them with the old area | deleted; each change is accounted for below |
| `DynaDocs.Tests/coverage/dotnet-platforms.json` | drop five archive tests from the Windows selection, add eight others, pin the new `StatechartCommand.cs` | drop the six deleted statechart tests | both removals, all additions and the new hash |

`0c66b434b` then adds the [round 3 repair](./dyd-1741-statechart-fix3.md), byte for byte the blobs DYD-3583 names. After the port,
`f179f0d8e` merges the target again at `919896f2e`: the captain model and its docs, no conflict.

## Every statechart change in the target

| Change in the target | Covered by the rebuilt suite? | What was done |
|---|---|---|
| DYD-2237: `StatechartRuntimeTests`, an Ubuntu-built .NET plans the portable Linux components (3 rows) | No: no rebuilt row varied the runtime name | Ported: `StatechartRuntimeTests.ADotnetBuiltByUbuntu_*`, now in `StatechartSandbox` |
| DYD-2237: the same file, a runtime without locked components is refused (3 rows) | No | Ported: `StatechartRuntimeTests.ARuntimeWithoutLockedComponents_*`: a runtime the lock does not name. The refusal of another operating system (B01) still has only plant P14 |
| DYD-2237: four old test files and `StatechartStandIns` name the runtime through `StatechartRuntime.Identifier` | No: `StatechartRows` still asked .NET, so on Ubuntu's own .NET the rows would look for the wrong lock entry | `StatechartRows.Rid` uses `StatechartRuntime.Identifier`; `StatechartStandIns` merged with it |
| DYD-4236: `StatechartPrerequisitesTests` makes its Java executable, because the lookup now passes over a file this user cannot run | No. `InstalledProgramTests` shows the lookup for `git` and others, not that statechart uses it | Ported as a trap: `StatechartPlanTests.AProgramAheadOnPathThatDydoMustNotRun_*`, the `not executable` row |
| The same old test: a relative `PATH` entry is no candidate | No: the rebuild had dropped it as an internal seam | Ported: the same case, the `relative` row |
| The same old test: `JAVA=./java` and `JAVA=java` name a working Java | No, and missed here at first (DYD-4899) | Ported in [round 4](./dyd-1741-statechart-fix4.md): `ACompatibleExplicitJava_IsUsed` |
| DYD-2752 and DYD-2762 (product only): a skill refusal says to move the folder outside `skills/`, and prints the command on its own line with the root quoted | Seven rebuilt rows expected the old unquoted command and went red on the merge | The rows expect the exact command line, and the edited and foreign rows of `install-skill` the `outside skills/` advice. Round 4 adds the instruction to leave the new files unchanged |
| DYD-2768 (product only): a Windows drive root is printed as `D:/` | No | Not ported: Windows only, and Windows needs no new proof (DYD-3334) |

## The Windows selection

No rebuilt statechart row runs on Windows, and the archive tests left the selection in the target. So no
selected test reaches a named native member any more. The selection's `reason` and
[coverage-tools-platforms](../../reference/coverage-tools-platforms.md) said some did; both now say none does.

## Support removed

The port took the last caller of `StatechartTestDirectory`, `StatechartOfflineProcess` and
`StatechartTestBinary`; they are deleted, with the members of `StatechartStandIns` no test calls. That is the
helper half of DYD-3538. `RequireSocketFits` has its own summary back, the comment nit of DYD-3581.

## Red-check record

Linux, .NET 10, in scratch copies of the candidate. Each plant is one exact edit in `Services/Statechart/`,
followed by `dotnet test DynaDocs.sln --filter <selection>`; the original bytes were written back after it.

| Plant | Selection | Planted in | Red run | First failure |
|---|---|---|---|---|
| T1 the runtime name is taken as .NET reports it | `StatechartRuntimeTests` | `StatechartRuntime.cs` | 3 failed of 6: every Ubuntu row | exit 2, `Unsupported statechart runtime: ubuntu.30.10-x64` |
| T2 every runtime counts as portable Linux | `StatechartRuntimeTests` | `StatechartRuntime.cs` | 3 failed of 6: every refusal row | exit 3, a plan |
| T3 a relative `PATH` entry is searched | `StatechartPlanTests` | `StatechartPrerequisites.cs` | 1 failed of 14: `relative` | Node and Java planned as missing |
| T4 a file that cannot run is taken, the lookup before DYD-4236 | `StatechartPlanTests` | `StatechartPrerequisites.cs` | 1 failed of 14: `not executable` | exit 2, the probe cannot start the file |
| T5 the recovery command does not quote the root | `StatechartInstallSkillTests`, `StatechartSkillCheckTests` | `StatechartSkill.cs` | 8 failed of 15: every refusal row | the exact command line is missing |
| T6 the refusal says only "Move it aside" | the same | `StatechartSkill.cs` | 3 failed of 15: the edited and foreign `install-skill` rows | `outside skills/` is missing |

T2 is the twin of T1: a fix for Ubuntu that goes too far. The earlier plants were not repeated; no row
they guard changed, apart from the expected text in T5 and T6.

## Runs

- The area on the merge and the repair, before any port: 104 passed, 7 failed, the rows T5 names.
- The area with the ports: 113 passed, 0 failed, 0 skipped, in two halves of 52 and 61.
- The full suite ran on the final head; its result is on DYD-3326.

## Related

- [The rebuild record](./dyd-1741-statechart-rebuild.md)
- [Round 3 fix](./dyd-1741-statechart-fix3.md)
- [Round 4 fix](./dyd-1741-statechart-fix4.md)

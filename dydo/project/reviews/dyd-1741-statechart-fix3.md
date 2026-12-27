---
area: project
type: reference
---

# DYD-3326 - Statechart rebuild, round 3 fix

[DYD-3583](https://linear.app/bodnar-balazs/issue/DYD-3583) addresses the one remaining
[round 3 blocker](https://linear.app/bodnar-balazs/issue/DYD-3581#comment-9bec5350-d540-4210-8c77-84b25d15a314)
on [PR #498](https://github.com/BalazsOrg/dydo/pull/498) at `573d4b2ab`. The
[round 2](./dyd-1741-statechart-fix2.md) resume and skill identity cases stand unchanged.

## Why the fixture refuses the path

On Linux, `StatechartPrerequisites.Find` splits PATH at each colon. With a row under
`E/tools:tmp`, the first search directory would be `E/tools`. The rest of the entry
is relative and ignored. Skill projection could select a sibling Node which logs
to `E/tools/node.calls`. The review traced that write in source. The reviewer did not
execute that write. The possibility is a blocker under [DYD-1781](https://linear.app/bodnar-balazs/issue/DYD-1781).

`StatechartSandbox` checks the current temp path before allocating the row. It also
checks the actual `Bin` derived from the cached fixture root before creating the
server. Both checks reject a separator in the supplied or resolved path.
`FixtureRoot.RealPath` follows a link before interpreting the next `..`.
The existing Linux and socket guards and cleanup still apply. The spawned CLI's
environment and the in-process ready rig both use this same bin.

## What ran

The private Linux enclosure was `/tmp/scmjg14` (mode 700), with plain temp
`/tmp/scmjg14/p`, private homes and package caches. Each constructor case made
`tools:tmp` and a sibling Node decoy in `tools` inside an ordinary outer sandbox.
Only the inner construction saw the changed TMPDIR. Both the direct and linked
cases required the PATH error naming the colon path, restored TMPDIR in a `finally`
block, and checked an empty target and no logged Node calls. The helper case
accepted a plain path and rejected direct, linked-child and `linked/../bin` paths.

The outer sandbox had already initialized the cached clean root. Even with the
faults below, a successful inner constructor could only create a normal row there
and its loopback fake. No focused case invoked discovery or launched a runtime.
The ordering before the listener was checked in source. After the runs, no Statechart row remained under the private temp
and the outer `tools` directory was empty. The two earlier builds with colon or linked ambient temp failed at
MSB4019 before tests and were left stopped. All results below use plain temp.

The native .NET commands ran under the gate lock, an 8G scope and zero swap.
The focused filter was `FullyQualifiedName~AFolderWhosePathHoldsAColon|FullyQualifiedName~ASandboxOverAColonTempFolder`.
Discovery listed all three. The first run used the discovery build, then
`dotnet test DynaDocs.sln --no-restore --filter <filter>` rebuilt each change.

| Sandbox source | Result |
|---|---|
| `74b4921d1` with the strengthened cases | 2 passed. The helper missed `linked/../bin` at line 80 because it collapsed the parent component before following the link. |
| Shared resolver, actual bin check | 3 passed. |
| F11 use `Path.GetFullPath` alone for resolution | 2 failed. The linked constructor and the helper's linked child threw no exception. The direct constructor passed. |
| F12 check the cached fixture root in place of current temp | 2 failed. Neither constructor threw. The helper passed. |
| Restored, `--filter FullyQualifiedName~DynaDocs.Tests.Statechart.` | 105 passed, 0 failed, 0 skipped in 32 s. The three focused cases and both identity groups passed. |
| Restored, `dotnet test DynaDocs.sln --no-build` | 4,627 passed, 0 failed, 12 skipped in 4 m 54 s. All 105 Statechart cases passed. The skips were two Docs and ten Workflow cases. |

The restored source blobs match the focused green, `621bdfcd36e04ba147bf641047cbe12f539a439c`
for the sandbox and `596b66cbd48069b182c32d3af93dbb75ada4f611` for the handoff cases.
Both fresh faults failed assertions on their first run. No previous fault was repeated.

## Limits

These are native Linux runs in the ticket checkout. The facade's worktree adapter
includes repository-wide worktree pruning, so these runs used the solution directly.
No hosted or Windows proof, base merge, product changes or selection changes.
B28 group-drain uncertainty remains unproved. The earlier shared-folder times remain
unattributed. The quoted-temp failures in [DYD-3582](https://linear.app/bodnar-balazs/issue/DYD-3582)
and the existing shoulds remain separate.

---
area: project
type: reference
---

# DYD-3326 - Statechart rebuild, round 2 fix

[DYD-3576](https://linear.app/bodnar-balazs/issue/DYD-3576) closes the three blockers of the
[DYD-3573 round 2 verdict](https://linear.app/bodnar-balazs/issue/DYD-3573) on PR #498 at
`d93315525`. Test and record changes only. Where this record and the
[round 1 record](./dyd-1741-statechart-fix1.md) disagree, this one is current.

## Blockers and the rows that close them

| # | Finding, checked against source | Fix |
|---|---|---|
| 1 | Confirmed. `StatechartReadyRig` wrapped the Node and Java log paths, the TLC output path and the mid-install edit's path in plain single quotes, so a temp folder named with an apostrophe split the word and sent the append to a sibling path. Confirmed too: on Windows dydo takes all three managed roots from LocalApplicationData (`StatechartHome.cs`), which the sandbox cannot redirect | Every path in a stand-in script is one quoted shell word (`'` becomes `'\''`, as in `StatechartStandInRuntimes`); the mid-install edit names the model through a quoted `{spec}`. `StatechartSandbox.RequireLinux` refuses any other platform before anything is allocated |
| 2 | Confirmed: no row varied the request's LockDigest or the permitted dependency destination | `ARequestAnEarlierReleaseSaved_*` gains a lock row; `ACompletedRequestOfAnotherPayloadOrLock_ReplaysNoVerdict` (payload, lock) keeps request and completion receipt; `ARequestPlannedForAnotherDependencyRoot_IsRefused_BeforeAnyDownload` resumes with another `DYDO_STATECHART_DEPENDENCY_ROOT` and the same state root, and neither root gains a folder |
| 3 | Confirmed: the release and lock rows had no red check of their own | Q27 and Q28 below |

The old `StatechartStandIns.Node` and `Java` also quote paths whole, but no row calls them; their removal
is DYD-3538's.

Not changed: B28's undrainable-group retention still has no row (round 1 record, part 3 record). The
shoulds DYD-3536, DYD-3537, DYD-3538, DYD-3540 and DYD-3575 stay separate. `RequireLinux` has no red
check: it can only refuse on a platform these rows do not run on.

## Confinement, inside an owned enclosure

Every run below but one full suite, named there, set `TMPDIR` to `/tmp/q-cSR8Od/Jo's t'p`, a temp folder named
with two apostrophes and a space, inside `/tmp/q-cSR8Od`, made fresh by `mktemp -d` (mode 700, this user). Beside it stood the
decoy file `/tmp/q-cSR8Od/Jos`, holding `decoy`: the path an unquoted log would append to. The facade
put its own test worktree under that temp folder too.

- The area on `eaf7c7bf3`: 102 passed, 0 failed, 0 skipped, aggregate 0 (`run-1797711358920-8474817a`).
  Afterwards the enclosure held only `Jo's t'p` and `Jos`, and `Jos` still read `decoy`.
- After the plants, the restored greens on `c1fbb059a`, all inside the enclosure: the area, 102 passed,
  0 failed, 0 skipped (`run-1797711683456-776a8eb3`); the full suite with a plain-named temp folder
  `/tmp/q-cSR8Od/plain`, 4624 passed, 0 failed, 12 skipped, none statechart (`run-1797712154308-30339f0a`).
- The full suite under the apostrophe temp folder failed 14 rows, all in `GuardHook*`, `GuardPrReady*`
  and `GuardMergeRoute*`, none in this area (`run-1797711742655-bcbbb519`): those areas' fixtures break
  on such a temp path. That is outside this ticket; it is reported on DYD-3576, not fixed here.
- No run in this round looked at, wrote to or listened on `/tmp/dydo-statechart-UID`.

## Red-check record

The driver (out of the repo) applied each plant, ran its selection with the enclosure's `TMPDIR`
through `/var/tmp/dydo-gate-lock.sh` and the facade under the 8G cap, and wrote the original bytes
back. F plants are in the fixture, the rest in `Services/Statechart/`.

| Plant | Tests selected | Planted in | Red run | First failure |
|---|---|---|---|---|
| F9 the Java log path is quoted whole, not as one word | `AnApprovedResume_*` | `StatechartReadyRig.cs` | 1 failed of 1 | `Assert.Contains()`: no SANY call logged. The appends went to the decoy `Jos`, inside the enclosure, as the verdict predicted |
| F10 the mid-install edit's path is quoted whole, not as one word | `InputsChangedWhileTheResumeInstalls_*` | `StatechartReadyRig.cs` | 1 failed of 1 | `Assert.Throws()`: the spec never changed |
| Q25 the permitted destination is not compared | `ARequestPlannedForAnotherDependencyRoot_*` | `StatechartRequests.cs` | 1 failed of 1 | `Assert.Contains()`: not refused for its destination |
| Q26 the saved lock is not compared | `ARequestAnEarlierReleaseSaved_*`, `ACompletedRequestOfAnotherPayloadOrLock_*` | `StatechartRequest.cs` | 2 failed of 5: both `LockDigest` rows | `Assert.Contains()`: not refused as stale |
| Q27 the skill's release is not compared | `AnInstalledSkillThatIsNot*` | `StatechartSkill.cs` | 1 failed of 5: the `release` row | exit 3 |
| Q28 the skill's lock is not compared | `AnInstalledSkillThatIsNot*` | `StatechartSkill.cs` | 1 failed of 5: the `lock` row | exit 3 |

6 plants. Each first form went red; none was replaced. Q26-Q28 ran a second time, unchanged, only so
the driver could name the failing theory row in full. After every plant the enclosure held only
`Jo's t'p` and `Jos`; F9 appended to `Jos`, and it was reset to `decoy` before the reruns.
F10's edit would split at the same space; nobody looked for its append separately, so only the missed model edit is shown.

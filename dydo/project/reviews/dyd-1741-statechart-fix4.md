---
area: project
type: reference
---

# DYD-3326 - Statechart rebuild, round 4 fix

Closes [DYD-4896](https://linear.app/bodnar-balazs/issue/DYD-4896)'s blocker
([DYD-4898](https://linear.app/bodnar-balazs/issue/DYD-4898)) and its shoulds
([DYD-4899](https://linear.app/bodnar-balazs/issue/DYD-4899),
[DYD-4900](https://linear.app/bodnar-balazs/issue/DYD-4900)), with the open record corrections of
[DYD-3537](https://linear.app/bodnar-balazs/issue/DYD-3537). Tests and records only. Where the earlier
records disagree with this one, this one is current. It is the author's; it claims no independent review.

## The blocker, and its kind

The machine's runtime name was the last part of the store path. `Path.Combine` drops everything before
an absolute part, so `DOTNET_RUNTIME_ID=/somewhere` moved a row's writes there. Three rules now cover the
kind, not the value:

1. **One helper builds the paths.** `StatechartSandbox.Inside` joins its parts to the row's folder and
   refuses a result outside it, both as written and with every link followed. It only compares; nothing
   is created first.
2. **A name is checked where it enters.** `StatechartRows.Rid` is a runtime the release's lock names, or a
   refusal. dydo's own classes build paths from it too, where no helper of the tests can stand. The
   sandbox's constructor asks for it before it allocates anything.
3. **Nothing of the machine's environment is handed on.** The sandbox used to clear the variables known
   to matter. `Variables` now builds a started dydo's environment from nothing, and
   `StatechartProcessEnvironment` gives this process the same one while dydo's code runs in it.

## Every value of the machine, once through the fixtures

| Value | Where it reached | Found | Now |
|---|---|---|---|
| The runtime name (`DOTNET_RUNTIME_ID`) | store, install lock, crash-left names, fake lock, dydo's store classes | the blocker | rules 1 and 2; a started dydo gets it only as a row's own literal |
| `TMPDIR` | the row's folder, scratch, control sockets | refused already when below a `dydo.json`, a root, too long or holding a colon | unchanged |
| `DYDO_STATECHART_*_ROOT`, `XDG_*`, `HOME` | the managed roots of a dydo started from this process | the in-process rows left some of them the machine's; no row wrote there | rule 3 |
| `PATH`, `JAVA`, `TLA2TOOLS` | program lookup | the owner rows kept the machine's `PATH` | rule 3; the one bare `cat` is `/bin/cat` |
| `DYDO_STATECHART_NPM_LIFETIME` | an owner's lifetime | reached the in-process rows (part of DYD-3540) | rule 3 |
| .NET's own file variables, such as `COREHOST_TRACEFILE` and `DOTNET_DbgMiniDumpName`; any other variable | files the started dydo's runtime writes | **handed on: a second way out of the row** | rule 3 |
| `HTTP_PROXY` and its kin | this process's downloads | the in-process rows would have asked the machine's proxy | rule 3. .NET keeps the first proxy it reads, so one read earlier in the same test run stays |
| `DOTNET_HOST_PATH`, this process's path | the program that runs dydo | any program the variable named would have run | the `dotnet` beside the runtime this process has loaded |
| `DOTNET_ROLL_FORWARD`, `DOTNET_ROLL_FORWARD_TO_PRERELEASE`, `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT` | how .NET starts | words, never paths | handed on |
| The working directory | the hand-off that must fail | the runtime it names does not exist, so nothing runs there | unchanged |
| The processor architecture | an expected folder name | a fixed .NET name, compared only | unchanged |
| The user's id | dydo's shared socket folder | reached only by a temp folder that is too long, which is refused | unchanged |
| The build's folder | the dydo that runs | read and started, never written by these rows | unchanged |

Paths dydo returns (a saved request, a chart's folder, an owner's scratch, an installed runtime) are no
values of the machine, but a broken dydo could name anything there. The rows that write to one take it
through `Inside` first. Every write in the area was then listed and traced to a literal below the row's
folder or to `Inside`.

## Also changed

- `StatechartPlanTests.ACompatibleExplicitJava_IsUsed` (2 rows) carries over `JAVA=./java` and `JAVA=java`.
- The edited-skill rows of `install-skill` and `--skill` hold "leave the newly installed files unchanged".
- `ASandboxOverAColonTempFolder_*` is now named for what it sees: refused, and nothing left there. It cannot
  tell an early refusal from a late one that cleaned up; the order is read in the constructor.
- `ARuntimeWithoutLockedComponents_*` shows a Linux whose runtime the lock does not name. It does not show
  the refusal of another operating system: that still has only plant P14.

## Red-check record

Linux, .NET 10, scratch copies, one exact edit each, original bytes written back. F plants are in the
fixtures, J plants in `Services/Statechart/`. The path rows compare paths only.

| Plant | Selection | Red run |
|---|---|---|
| F13 `Inside` lets any path through | `StatechartFixtureTests` | 5 of 11: every path row |
| F14 `Inside` follows no link | the same | 1 of 11: the link row |
| F15 `Inside` compares without the separator | the same | 2 of 11: the sibling and the folder itself |
| F16 any runtime name is taken | the same | 4 of 11: every runtime row |
| F17 a started dydo inherits the environment | the same | 1 of 11: the environment row |
| F18 this process keeps its environment | the same | 1 of 11: the environment row |
| J1 every explicit Java is refused | `StatechartPlanTests` | 2 of 16: both new rows |
| J2 an explicit Java is looked up on `PATH` only | the same | 3 of 16: `./java`, and two invalid overrides |
| J3 a bare Java is taken from the caller's folder | the same | 1 of 16: `java` |
| J4 the refusal says to put the edits back | the skill rows | 3 of 15: the edited rows |

## Runs

- The area: 124 passed, 0 failed, 0 skipped, in halves of 52 and 72.
- The area under a hostile machine: decoy `node` and `java` first on `PATH`; `JAVA`, `TLA2TOOLS`, the three
  root overrides, four XDG homes, `JAVA_TOOL_OPTIONS`, `NODE_OPTIONS` and `DOTNET_DbgMiniDumpName` all naming
  one private folder; the npm lifetime set. 124 passed. No decoy ran and no file appeared in the folder.
- The five path rows with an absolute `DOTNET_RUNTIME_ID` on the test host, round 4's setup: refused by the
  constructor; neither the named path nor a row's folder was created.
- The full suite is hosted CI's; its result is on DYD-3326.

## Related

- [The rebuild record](./dyd-1741-statechart-rebuild.md)
- [Brought onto dydo 4.0.1](./dyd-1741-statechart-target.md)

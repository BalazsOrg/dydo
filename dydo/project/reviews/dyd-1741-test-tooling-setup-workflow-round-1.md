---
area: project
type: reference
---

# DYD-3381 round 1 - the fix for DYD-3438's seven blockers

Round 2 of review ([DYD-3457](https://linear.app/bodnar-balazs/issue/DYD-3457)) failed this fix with
four blockers. [Its fix record](./dyd-1741-test-tooling-setup-workflow-round-2.md) supersedes this one
wherever the two differ. Every plant below reddened the rows it names; B5 had no plant, only a
source check.

[DYD-3438](https://linear.app/bodnar-balazs/issue/DYD-3438) failed
[the first candidate](./dyd-1741-test-tooling-setup-workflow.md), `3a96512f`, with seven blockers
and one should ([DYD-3441](https://linear.app/bodnar-balazs/issue/DYD-3441)). The fix merges
`feature/dydo-4-0-0` at `e32ce33b10044dc0e272ec3420e2c86764c48017` (merge `1b2f2034b`) and lands in
`c0fa94ab7`. Each edit listed in the plant column below ran as a plant; B5 had a source check only. Each plant
tests the one edit it makes, not every condition or handoff. This record is the author's;
it claims no independent review.

## What changed

| Blocker | Fix | Plants that now redden it |
|---|---|---|
| B1: no missing-bundle row reused a good assembly; no stale-assembly row asked for the rebuild | `PackNoBuild_AfterTheViewerWasRemoved` (publishable and not): build with the viewer, delete `viewer/`, pack `--no-build`. The two stale-assembly rows also require "without --no-build", the changelog's recovery | V03 and V07 alone; V10 (the recovery dropped from the message) |
| B2: the embed row matched bodies in an unordered bag | the packed assembly is read through `ViewerBundle`, the mapping `dydo map` serves from; `/` and `/assets/app.js` must serve their own bytes | V09 (`assets/app.js` embedded as `app.js`); V05 |
| B3: the platforms came from the subject; `if: false` counted as running; a check was recognized by filename | `workflow_reading.py` evaluates each `if:` per platform, and before or after a failure, and refuses any condition it does not know. Each leg's platforms must equal the spec's set. A deciding step must run only its stack's tests (no shell operator, redirect or second line). The Windows .NET leg's filter must come from the preflight's `windows_filter`, its TRX from the selected run's own results folder and logger. The check step's own Python runs against fixture TRX files in a linked copy of the checkout: all selected passed is exit 0, one missing or one skipped is not | W17 (no Windows matrix entry), W18 (`if: false`), W19 (`\|\| true`), W20 (the check prints the TRX name), W21 (another results folder), W22 (another filter output) |
| B4: evidence could vanish or be faked | each matrix leg uploads `DynaDocs.Tests/coverage/results` as `<leg>-${{ matrix.platform }}-attempt-${{ github.run_attempt }}` after its stamp, which names stack, platform, run and attempt. Each union checks out `github.sha`, downloads `<leg>-*-attempt-*`, records `needs.<leg>.result` verbatim, selects with `--expected-commit ${{ github.sha }}`, then combines with `<stack>_platform.py --linux … --windows … --output …`. Each print step reads its own stack's adapter | W23 (the .NET upload replaced), W24 (no attempt in its name), W25 (no attempt in the stamp), W26 (`echo success`), W27 (the combine echoed), W28 (no expected commit), W29 (checkout of `main`), W30 (viewer print reads the Python report) |
| B5: unused `root` parameters | each collision fixture takes `{ root, target }` by name and only what it uses | source check only: the Node static gate is unrun (refusal below) |
| B6: allocation before the temp root was resolved; `NODE_V8_COVERAGE` reached the children | `scratchRoot()` takes the temp folder's real path and refuses the filesystem root before `mkdtemp`. The project sits in `<scratch>/project`, and the out-of-project link targets a sibling there, so nothing else is allocated. Each child gets `NODE_V8_COVERAGE` explicitly: a campaign's folder under `DynaDocs.Tests/coverage/results` is kept, any other becomes `<scratch>/v8` | S14 and hostile run H6, below |
| B7: MSBuild's `Directory.Build.rsp` lookup | the fixture holds an empty `Directory.Build.rsp`, and every SDK call passes `-noAutoResponse` | hostile run H7, below |
| Should DYD-3441: eight CS2011 failures under a quoted `TMPDIR` | setup refuses a POSIX temp folder holding `"` before anything is allocated, naming it | hostile run H8 |

## Red-check record

The same driver and method as the first candidate. Every plant ran on `c0fa94ab7`; `git status` was clean
after each batch.

- **S01-S13, R01, R02 and W01-W16** were rerun against the rewritten rows: every plant reddened the
  rows it names. W05 and W15 now redden the upload row as well.
- **W17-W30** are the reviewer's B3 and B4 counterexamples: each reddened the row it names.
- **V01-V10:**
  - V03 and V07 now redden `PackNoBuild_AfterTheViewerWasRemoved` on their own, so V08 no longer
    has to stand in for them.
  - V04 also reddens that row.
  - V09 first ran as a no-op: `\assets\` never matches on Linux, where the item identity uses `/`.
    Rerun as `.Replace('/assets/','/')`, it reddened the embed row.
- **S14:**
  - Plant: `coverageDumps` returns any inherited folder.
  - Under `NODE_V8_COVERAGE=/var/tmp/dyd3381/s14`, 15 dumps naming `setup-skills.mjs` landed there.
  - With the control restored, hostile run H6 found none.
- **B7's plant** removed both the fixture's `Directory.Build.rsp` and `-noAutoResponse`. Under H7's
  ancestor response file, the rows still passed, and `hostile.binlog` appeared in the sibling folder.
  Restored, the sibling stayed empty.

## Hostile runs

The same driver as the first candidate, with three more hazards:
- an ancestor `Directory.Build.rsp` holding `-bl:<h>/sibling/hostile.binlog`;
- `NODE_V8_COVERAGE=<h>/v8dumps` for the Node run;
- a Node run with `TMPDIR` a link to `/`.

| Run | Result | Outside writes |
|---|---|---|
| H6: every hostile value, `TMPDIR` named `plain dir é` | Node: the setup rows all pass; Python 8 of 8; .NET 10 of 10 | `v8dumps` got 14 dumps, of `node_tests.cjs` and each test file's own process, which inherit the runner's environment; none names `setup-skills.mjs`. Otherwise only Reqnroll's `userid` and the facade's `sitecustomize` bytecode, as before |
| H6b: `TMPDIR` a link to `/` | all 11 setup rows fail at setup: `the temp folder resolves to the filesystem root /`. The 22 `✖` lines count each row twice, once inline and once in Node's failing-tests summary | `ls /` unchanged |
| H7: H6's ancestor `Directory.Build.rsp` | .NET 10 of 10 | `sibling/` empty |
| H8: `TMPDIR` named `we"ird dir é` | .NET: 10 fail at setup in 28 ms, naming the folder and the double quote; no CS2011; Node passes | `sibling/` empty |

## Counts and times

| | Tests / rows | Duration |
|---|---|---|
| setup-skills | 11 | about 0.4 s |
| `test_coverage_workflow.py` | 8 tests (the Windows .NET row runs three TRX cases) | 0.3 s |
| `ViewerPackTests` | 10 | 21-22 s |

The full .NET suite ran once on `c0fa94ab7` through `run_tests.py`, under the gate lock and the 8G cap: `Passed: 4773, Skipped: 39, Failed:
0`, 6 m 34 s, exit 0.

## Refusals and open items

- **Static gates for the Python and Node files are still unrun.** Per the ruling on DYD-3381, a refused
  install stops its step and is not retried, so `.static-gates/` was not provisioned. B5's three
  names are fixed by reading the source against `js_metrics.cjs`'s `no-unused-vars` setting (`args:
  all`). No other unused name, and no function over 7 parameters, is in the three files.
- **The 20,000-byte limit.** The new files are under it. `test_coverage_metric.py` (68 KB after this
  wipe) is the shared old file the other DYD-3329 leaves are still cutting down; the umbrella tracks it.

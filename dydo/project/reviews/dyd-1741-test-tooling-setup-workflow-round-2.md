---
area: project
type: reference
---

# DYD-3381 round 2 - the fix for DYD-3457's four blockers

Round 3 of review ([DYD-3459](https://linear.app/bodnar-balazs/issue/DYD-3459)) failed this fix with
three blockers. [Its fix record](./dyd-1741-test-tooling-setup-workflow-round-3.md) supersedes this one
wherever the two differ.

[DYD-3457](https://linear.app/bodnar-balazs/issue/DYD-3457) failed
[the round-1 fix](./dyd-1741-test-tooling-setup-workflow-round-1.md), `e33fd5d8`, with four blockers
and one should ([DYD-3458](https://linear.app/bodnar-balazs/issue/DYD-3458)). This fix merges
`feature/dydo-4-0-0` at `f37633eef77451bd9bfe1c94c29219762c3117eb` (merge `42c5cb783`). It lands in
`762100b0a` and `4b03c2a6a`. Each edit listed in the plant column below ran as a plant, and each tests only
the edit it makes; round 3 found three more. This record is
the author's; it claims no independent review.

## What changed

| Blocker | Fix | Plants that now redden it |
|---|---|---|
| B1 (B3 open): the selection handoff, the extra suite, the job condition, the runner | The Windows filter's producer and output key are read from the consumer's `WINDOWS_FILTER`. That step must write that key as `windows_filter(selection)`. Each leg's job condition must run it on each platform. Each platform's runner image must be of that platform. Each platform must have exactly one deciding step: the full suite, except the selected .NET tests and the by-name statechart tests on Windows | W31 (`filters=`), W32 (the full .NET suite also on Windows), W33 (job-level `if: false`), W34 (a Windows label on an Ubuntu runner) |
| B2 (B4 open): evidence on green runs; implicit `success()`; union outcomes and paths | `workflow_reading.runs` now applies GitHub's implicit `success() &&` to a condition that names no status function. Steps after the report, uploads and unions must run both after a failure and in an ordinary run. Every union step must run in an ordinary run. The combine must read `<selected leg folder>/adapters/<stack>-coverage.json` for each platform and write into the uploaded folder, and there must be exactly one upload | W35 (`failure()` upload), W36 (`if: true` upload), W37 (`failure()` union), W38 (`if: false` combine), W39 (the Windows input is the Linux report) |
| B3 (B6 open): a linked dump folder | the inherited `NODE_V8_COVERAGE` and the artifact root are both resolved to real paths. Only an existing folder whose real path lies inside the real `DynaDocs.Tests/coverage/results` is kept, and the child gets that real path. Anything else becomes `<scratch>/v8` | the B6 proof below |
| B4 (new): the Windows-check fixture could write into the checkout | the TRX path must lie inside `DynaDocs.Tests/coverage/results` with no `..`, checked before any folder is made. The private checkout now holds copies, never links: the coverage tools, `dotnet-platforms.json` and each pinned native source. The check runs with `-B -E -s`, so it writes no bytecode beside its imports. With no links, the row runs on Windows too | W40 (results under `viewer/new-test-results`): the row fails before any write; `viewer/new-test-results` was absent before and after |

**Should DYD-3458.** The round-1 record now says what its "22 rows" were: the 11 setup rows, each
counted twice by Node's output. It also says that B5 had a source check, not a plant.

## A plant that reddened by chance

On this candidate, S06 (every correct link recreated on a rerun) first left the rerun row green.
- The rerun row compared each link's text and inode. A link deleted and made again at once can get
  the same inode number back, so earlier rounds' S06 reds were luck.
- The snapshot now also records each link's change time in nanoseconds (`4b03c2a6a`).
- S06 then reddened the row on three runs in a row.

## Red-check record

The same driver and method as before.
- **S01-S13** ran on `4b03c2a6a`.
- **R01, R02 and W01-W40** ran on `762100b0a`. The workflow files did not change after it.
- **V01-V10** are unchanged since round 1. `ViewerPackTests.cs` and its subjects did not change in this round.

Every listed plant reddened the rows it names. `git status` was clean after each batch.

**B6 proof** (`b6.sh`, kept out of the repository). It ran the Node stack twice, with
`NODE_V8_COVERAGE` pointing at two folders:
- a link under `DynaDocs.Tests/coverage/results` to a sentinel folder outside it;
- an ordinary campaign folder there.

It counts the dumps that name `setup-skills.mjs` (a child of a row) and `node_tests.cjs` (the runner,
which inherits the caller's variable by design):

| Candidate | Linked folder → sentinel | Ordinary campaign folder |
|---|---|---|
| fixed | child 0, runner 1 | child 15, runner 1 |
| planted: the lexical prefix check of round 1 | child 15, runner 1 | child 15, runner 1 |

The campaign keeps its child coverage, and a link out of the artifact root no longer receives it.

## Counts and times

Rows are unchanged: setup-skills 11, `test_coverage_workflow.py` 8 tests, `ViewerPackTests` 10.
On this candidate the Windows .NET row's three TRX cases run on every platform.

The full .NET suite ran once on `4b03c2a6a` through `run_tests.py`, under the gate lock and the 8G cap:
`Passed: 4773, Skipped: 39, Failed: 0`, 7 m 47 s, exit 0.
- The S01-S13 rerun overlapped that run's start, so a planted `setup-skills.mjs` could have entered
  its snapshot.
- It did not: that file is part of the statechart payload, whose build-time hash check
  (`ValidateStatechartPayload`) reported no drift.

## Refusals and open items

No step was refused in this round. As in round 1:
- The Python and Node static gates are unrun, because no install is retried.
- `test_coverage_metric.py` stays over 20,000 bytes as the shared old file the umbrella tracks.

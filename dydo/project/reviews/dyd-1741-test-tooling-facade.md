---
area: project
type: reference
---

# DYD-3376 - The testing facade and runner tests, rebuilt from the spec

[DYD-3376](https://linear.app/bodnar-balazs/issue/DYD-3376) is part 1 of
[DYD-3329](https://linear.app/bodnar-balazs/issue/DYD-3329), one area of
[DYD-1741](https://linear.app/bodnar-balazs/issue/DYD-1741). Its base is
`107394cea9eddfb8512ce22e068798328633ece4` (`origin/feature/dydo-4-0-0`). It copies the method in
[DYD-1734's record](./dyd-1734-guard-hook-rebuild.md). This record is the author's and claims no
independent review. The plant table is in [the companion record](./dyd-1741-test-tooling-facade-plants.md).

## Scope

The split comment on DYD-3329 gave part 1 four old files. The owner map on DYD-3377 then gave it six
tests from the shared `test_coverage_metric.py` and the adapter summary. The map holder confirmed
that scope on 17 Dec:

- `test_runner.py`, `test_control_dydo.py` and `test_row_deadlines.py` were wiped in `29f7cc63`.
- `ReportCoverageVerbTests` (3), `SuiteVerdictFirstTests.test_the_derived_test_row_*` (2) and
  `UnrecordedFailureTests.test_a_campaign_without_a_report_does_not_say_its_tests_failed` (1) were
  removed from `test_coverage_metric.py` in `730ff2e7`, with its now-unused `RUNNERS`. No other test
  in that file was touched; the rest belong to parts 2a, 2b, 2c, 3, 4 and 6.

## Spec → behaviour list

Sources:
- `testing-facade.md`;
- `coverage-tools-running.md` (Operations, Memory cap, Declared rows);
- `coverage-tools-results.md` (Row states, exits and evidence; The adapter summary);
- `dydo gap-check` in `dydo-commands-utilities.md`;
- `run_tests.py`'s usage docstring;
- verify-dydo `SKILL.md` (launch, Doctor, Cleanup).

Expected values come from that text, never from the code. Each case drives its tool at its command
line, except where noted.

- **Grammar** (`test_facade_grammar.py`):
  - bare invocation exits 2 and `--help` exits 0, neither writing a result;
  - `all` runs test rows and `gate` or `report` runs exactly its capability, in manifest order;
  - `test --stack NAME -- ARGS` forwards literal argv, and a shell string stays text;
  - eleven refused requests start nothing (forwarding after `gate` or `report` among them);
  - `gate coverage` prints the alias notice and records `report coverage`;
  - mutation's one `{base}` item takes `--since`;
  - `--force-run` runs test, static and coverage, never mutation;
  - `capabilities` runs nothing, writes nothing and exits 2 on a malformed peer;
  - the result path, candidate (committed and dirty), operation, stacks, rows and aggregate are
    recorded;
  - a manifest or destination error starts nothing.
- **Rows** (`test_facade_rows.py`):
  - the state and exit follow the child per capability;
  - an unavailable row exits 2 with its reason;
  - a required artifact, files and folders alike, must be created or refreshed, and old evidence
    stays;
  - the aggregate's priority holds;
  - a row-local defect (seven kinds) skips only its row;
  - isolation evidence is checked;
  - an argv executable resolves from the stack's working directory, or by search;
  - `PYTHON`, `DYDO_ROW_DEADLINE` and the three build-server defaults are set, and a caller's own
    value, empty strings included, is kept;
  - each row's deadline is fresh, 1800 s plus 30;
  - a hung row is stopped and nothing after it starts;
  - an interrupt reaches the adapter's group, keeps the raw exit and stops later rows with 130;
  - an adapter that ignores the interrupt is ended after the cleanup window.
- **Memory cap** (`test_facade_memory_cap.py`, Linux):
  - `DYDO_MEMORY_MAX` may only lower the cap;
  - with no `systemd-run` the cap is unavailable, with one warning;
  - otherwise the facade probes, then reruns once with the exact scope properties, at the lower
    limit, in the caller's slice; `app.slice` and callers outside a user manager get no `--slice`;
  - a failed probe or an uncapped rerun is unavailable;
  - the cap is inherited only on all three conditions;
  - `--help` and `capabilities` take no cap;
  - an `oom_kill` rise fails the row with the finding, and a derived test row fails the same way.
- **Suite verdict and the derived copy** (`test_facade_suite_verdict.py`):
  - a derived row launches nothing and passes or fails on the report;
  - eight unestablished reports are invalid;
  - an interrupt before coverage leaves the derived row interrupted;
  - only `--force-run` derives;
  - `suiteVerdict` is valid only on a coverage row with its one report;
  - `sync_testing_example.py --check` exits 2 until the bytes match;
  - the repository's example is the canonical runner.
- **Isolated runner** (`test_isolated_runner.py`, Linux):
  - the exit code is the suite's;
  - dirty, untracked and deleted files reach a snapshot under the temp folder;
  - the marker is written before anything runs;
  - both skill folders are materialized, whether the checkout has them or not;
  - the snapshot is removed after a pass, a failure, an exception and an interrupt, and the
    interrupt also ends the suite's own child;
  - startup prunes only a marked, old `dydo-test-*` snapshot, at the configured age;
  - no build server starts;
  - a raised cap is refused before the suite;
  - a direct run's cap hit fails it.
- **Adapter summary** (`test_adapter_summary.py`, at `publish` and `gate_tools`):
  - the summary path and identical run evidence;
  - every field;
  - exit codes 0, 1 and 2;
  - coverage's failed-test rule and notes;
  - the status shape rules;
  - a surviving lock;
  - each pin's lock, hash and map, and a missing or malformed one;
  - both interpreter identities.
- **verify-dydo driver** (`test_verify_dydo_driver.py`, Linux):
  - cleanup deletes only scratch, records it and repeats;
  - four foreign or linked runs are refused untouched;
  - a busy run is left to its driver;
  - unconfirmed process cleanup keeps scratch;
  - doctor refuses a changed candidate (commit, edit, untracked) before running it, while an
    unchanged one goes on to run it.
- **`dydo gap-check`** (`EndToEnd/GapCheckProcessTests.cs`, the built CLI):
  - the runner starts in the configuration's folder with its fixed arguments, then the caller's
    verbatim;
  - the exit code is the runner's;
  - a bare or absolute runner resolves;
  - eleven configuration or start failures exit 2 and start nothing;
  - a cancel exits 2 and ends the runner and its child.

## Traps

Ported as boundary rows, each tagged `trap:`:
- **DYD-101.** Completion setup must not write the caller's shell profile. The row now also covers
  a `DYDO_` variable leaking into the suite.
- **DYD-1157.** A hung adapter is stopped at its deadline and halts dispatch. The old rows also
  pinned Windows Python coverage's 2700 s budget. That branch is Windows-only, and Windows is not
  tested (Balázs, 16 Dec), so the extension itself has no row.
- **verify-dydo cleanup ownership.** Covers a linked scratch, a foreign owner, a run outside the
  driver's runs, and, new here, a run name that is not a run id.
- **DYD-2499.** A C# campaign with no report exits 2 and never says its tests failed. The row
  drives `run_tests.py --assurance-output` with a stand-in campaign script.

Covered by contract rows instead:
- the derived row's recorded failure despite exit 0, and its missing or malformed findings (suite
  verdict rows);
- `report coverage` selection and the alias (grammar rows).

Dropped:
- the help-text wording row: the spec promises `--help`, not its text;
- the old runs of every row against both the runner and its example copy, since one row now pins
  their bytes as equal.

## Out of area

| Behaviour | Goes to |
|---|---|
| `gate_adapter.main`: collector orchestration, `APPDATA` and `NUGET_PACKAGES` set before collecting | gates, DYD-3380 |
| Each collector's coverage exits (`collect_*`) | 2a DYD-3389, 2b DYD-3390, the C# part DYD-3378 |
| `run_tests.py`'s C# campaign, its 1800 s limit and publication, apart from the DYD-2499 message | C# campaign, DYD-3378 |
| Windows job objects, `CTRL_BREAK`, the 2700 s Windows Python budget | not tested (16 Dec ruling) |
| `node_tests.cjs` and its test | [PR #468](https://github.com/BalazsOrg/dydo/pull/468), out of scope |

## Findings for the docs and DYD-1742

None is filed as a Bug: no plant exposed a broken promise.

1. `coverage-tools-running.md` calls the stale-snapshot age "configurable" but does not name
   `DYDO_TEST_WORKTREE_STALE_SECONDS`. The row uses that variable.
2. The facade keeps a caller's build-server values. `run_tests.py` overrides them for its suite. The
   spec says the runner "uses the same defaults", which reads either way, so no row pins it.
3. `dydo-commands-utilities.md` promises exit 2 for a cancel, not what happens to the runner. The
   row also requires the runner and its child to end. Plant G5 (no tree kill) first survived because
   the row waited on a pipe the child held; since round 1 it is red (see the companion).
4. With no commit yet, the result's candidate commit is `unknown`. The spec does not say so.

## Hermeticity

`tests/facade_fixture.py` holds the controls. Each case gets its own scratch folder under the temp
folder's real path. Setup refuses, by name, a temp folder that holds the path separator or that
resolves to the filesystem root. Every tool runs with an environment built from nothing:
- a scratch `HOME` and `TMPDIR`;
- a `PATH` holding only the case's bin folder, which has `git` and any stand-ins;
- `GIT_CONFIG_NOSYSTEM=1` and `SHELL=dydo-test-no-shell`.

So no `BASH_ENV`, XDG, `GIT_*`, proxy, `DYDO_*` or `GH_REPO` value is inherited. The facade's cgroup
files are the kernel's only inputs. The bootstrap points them at fixture files, which are absent by
default, so no host cgroup decides a row. Stand-in children, `systemd-run`, `systemctl`, `dotnet`
and the C# campaign script record what they saw. The stand-in `systemd-run` refuses any scope
outside the fixture's cgroup root. A timed-out facade is killed. The C# rows reuse the setup area's
`FixtureRoot` and `HostIsolation`.

Hostile runs (driver `/tmp/dyd3376-plants/hostile.py`, through the facade, the area's Python
tests). Hostile folders were listed before and after each run:

| Run | Environment | Area | Hostile folders after |
|---|---|---|---|
| Ha | hostile `HOME` and XDG git config (hooks that leave a marker, gpgsign, default branch), `GIT_DIR` and `GIT_WORK_TREE` on a foreign checkout, `BASH_ENV`, `ENV`, `SHELL=/bin/bash`, proxies, `GH_REPO`, a `PATH` entry `a:b` with a marker `git` | 66 OK; 83 OK on the final head | unchanged, no marker |
| Hb | `TMPDIR` holds `"`, a space and `é` | 66 OK; 83 OK on the final head | unchanged |
| Hc | `TMPDIR` holds `:` | 66, then 83, fail at setup, naming the folder | unchanged |
| Hd | `TMPDIR` inside a git checkout below a foreign `dydo.json` | 66 OK; 83 OK on the final head, the outside-Git row skipped by name | unchanged |
| He | `TMPDIR` is a link | 66 OK; 83 OK on the final head | unchanged |
| Hf | Ha with `TMPDIR` inside the hostile folder | 66 OK; 83 OK on the final head | unchanged |

## Refusals

The hook stopped four commands on their form. Each message prescribed a route, and each route was
used once for the identical task:
- a chained `cd` → literal paths;
- a Python edit on stdin → the file tool;
- variable expansion in a `ln` → a literal path;
- a heredoc write → the file tool plus `cat` of literal paths.

No other refusal.

## Round 1 fix, Hop A

[DYD-3413](https://linear.app/bodnar-balazs/issue/DYD-3413) failed `bc682825` with ten blockers.
The map holder split the fix into three serial hops on this branch. Hop A merged `f0ba2c46` (`cc63dd95`)
and closed B1–B4, B7, B8 and the shoulds DYD-3417 and DYD-3418 in `5d1d81e6`:
- **B1.** Stand-in file actions are JSON, and each refuses a path outside the case's scratch
  folder. New rows: scratch folders named with `=` and a newline keep their sibling sentinels, and
  a write outside is refused (plant H1).
- **B2.** The C# runner script names only fixed relative files. The project folder is `it's a b`,
  beside sentinels, and one row checks they are untouched.
- **B3.** The cancel row detaches the `sleep`'s streams and reads liveness before any drain. It
  bounds the stderr read and cleans up on readiness failure. G5 (a plain kill) is now red, apart
  from G5b. The runner's interrupt row reads liveness before its own cleanup kill (H9).
- **B4.** New rows for a null executable and a null argument. Every malformed row has a working
  runner beside it. G7 (`LoadConfig`) is now red.
- **B7.** Interrupt and escalation rows give the adapter a second process-group member (H2, H3).
  The stale-evidence row checks the old bytes and inode before any refresh (H4). New rows cover new
  content under unchanged times (H5), a touch alone (H6) and a missing second artifact (H7).
- **B8.** The DYD-2499 row requires a message naming a failed measurement or collection and no
  report (H8, separate from I16).
- **DYD-3417.** The facade runs in its own session. Teardown kills every owned pid, checked by its
  command line, and reaps with a bound.
- **DYD-3418.** Each row's deadline is checked against the interval from the previous child's end,
  or the facade's launch, to its own child's start. H10–H12 replant the shortened, cleanup-less and
  shared deadlines.

Plants on `5d1d81e6`: H1–H12 red; C# G1–G7 and G5b all red. Area: 70 Python tests and 18 C# rows,
all green. Hop B (B5, B6, B9) and Hop C (B10, the plant table re-record and full reruns) follow.

## Round 1 fix, Hop B

Hop B closed B5, B6 and B9 in `e5bd0b7a` and the commit after it.
- **B5** (`test_shipped_manifest.py`). The real facade and the real `gap_check.json` are copied to
  their own place in a scratch repository. Every executable they name is a logging stand-in:
  `run_tests.py`, `gate_adapter.py`, `node`, `pnpm`, and one unittest file. The rows check, against
  the spec's Declared rows table:
  - each stack's test command and isolation;
  - each static and coverage row's adapter command and required summary;
  - each derived test verdict, at the table's selectors, passing and failing;
  - the unavailable mutation rows.

  A further row runs a facade outside any repository: its root is its own folder, and an empty
  `.git` folder above it names no repository. That row skips by name when a repository sits above
  the temp folder. Plants B5a–B5f are red.
- **B6** (`test_adapter_main.py`). The seam is the one recorded on DYD-3376: the adapter imports its
  collectors by name from its own folder. A scratch copy of `gate_adapter.py` with the real modules
  its publication uses, beside stand-in collector modules, runs as a process with a sentinel
  variable in its environment. The rows check:
  - the summary name, and identical bytes at `assurance/run-<32 hex>/report.json`;
  - the inventory reference;
  - ordered native commands with run-relative streams and their hashes, carrying only the supplied
    environment, and no sentinel anywhere in the summary;
  - `APPDATA`, and `NUGET_PACKAGES` defaulted unless the caller set it;
  - collector status, artifacts and exits 0, 1 and 2;
  - the installed interpreter's hash;
  - a lock collision: exit 2, no summary, and the run report kept;
  - the inherited-stream wrapper row of a coverage run.

  Plants B6a–B6j are red.
- **B9** (`test_verify_dydo_driver.py`). A ready run is valid in every check: the candidate as
  committed, a built `dydo.dll` its state records, the mock Git folder, the hook, the generated
  hashes, and a stand-in `dotnet` that prints a version. Its twin exits 0 after running the
  candidate's `--version`. Each changed input is refused before the candidate runs: three candidate
  changes, a rebuilt and an added artifact, no Git folder, no hook, a changed generated file. A
  failing `--version` fails Doctor after it ran. Plants D1–D6 are red. D3 first stayed green: the
  hook row's settings edit also changed a generated hash, so the fixture check refused first. That
  row now records the hookless settings as generated.

Area after Hop B: 83 Python tests and 18 C# rows, all green.

## Round 1 fix, Hop C

- **B10.** The plant record was re-recorded from fresh runs of every plant on the final head. It
  covers 143 Python plants and 9 C# plants, and each row names its edit (the changed span only, with
  spaces shown), its failing tests and its first failing assertion. A per-test index shows that every
  one of the 83 Python test methods and every C# method is reddened by at least one plant. New
  plants closed the paths round 1 listed: C10 (clean HEAD), C11 (unavailable reason), C14 (exit
  propagation), C15 (build-server defaults), C16 (a test row deferred without `--force-run`), C17
  (the Doctor twin refused), C18 (a direct run without the cap), C12 and C13 (the example copy and
  the B1 parsing bug). Also G8 (B2's interpolated runner path).
- **The hosted Windows job** (`python-tests (windows-latest)`, run 50059570216 on `10740bf6`) failed
  for two reasons, both in test code:
  - the fixture-safety rows name folders with a newline, which Windows forbids, and failed in
    `mkdir`. They now skip off Linux by name (16 Dec ruling);
  - two adapter-summary rows wrote fixtures in text mode, so Windows wrote CRLF and the hashes
    differed. They now write bytes and hold on every platform.

  Fixed in `844d63ea`.
- **Static gate.** The canonical Python static gate (`gap_check.py gate static --stack python`,
  with `.static-gates/python` provisioned from the lock) passes on the final tree with every area
  file in its inventory. C# analyzers run in the build, with warnings as errors.

## Round 2 fix

[DYD-3430](https://linear.app/bodnar-balazs/issue/DYD-3430) failed `b638dea4` with three blockers.
`2eed03e9` merged `ae39b3cc`, and `bf2c9166` and `3fa67cd6` close the blockers:
- **B3.** The runner's interrupt row waits for the runner, with its output going to a file instead
  of a pipe, and reads liveness before any cleanup. Readiness and signalling sit inside the cleanup
  scope. Both the suite's grandchild and the adapter group's second member have their streams
  detached, so no survivor holds a pipe. I8 and H9 now fail on the liveness assertion. H2 fails on
  the member's missing cleanup marker, and H3 on the member's liveness.
- **B7.** The content-only row writes equal-length bytes, then checks that size, inode and times
  are unchanged. H5b, a digest dropped for a standalone file only, reddens it.
- **B10.** Each plant row now carries its first failing test's own exception line, and each edit
  shows the context after it. G9 (a bare runner resolved under the configuration folder) reddens
  `GapCheck_ResolvesABareOrAbsoluteRunner`, so every C# method has a plant.
- **DYD-3417.** Teardown recognises its processes by the `CHILD_SCRATCH` marker in their
  environment. A row proves a bounded teardown with no survivor, red-checked by H13.
- **DYD-3431.** The viewer and statechart mutation rows must give their own reason.

On `3fa67cd6`:
- all 145 Python and 10 C# plants are red;
- the area's 84 Python tests and 18 C# rows are green;
- the six hostile runs behave as recorded;
- the Python static gate passes;
- the full .NET suite, through `run_tests.py` under the gate lock and the cap, reports
  `Passed: 4787, Skipped: 39, Failed: 0`, 6 m 17 s.

## Counts and times

| | Tests | Time |
|---|---|---|
| Old area at `107394ce` | 11 Python (3 files); the 6 moved metric tests not timed apart | 1.6 s |
| New Python area, round 0 | 66 in 7 files and 11 classes | 25.6 s |
| New Python area, final head | 83 in 10 files and 15 classes | about 28 s |
| New C# area, round 0 → final | 5 methods, 15 rows → 6 methods, 18 rows | 1 s |
| Python test row, whole | 83 → 132, with 9 failures on both, identical at base and head | 3.7 s → 28.8 s |

The full .NET suite ran once, on `4d5b6a8a`, through `run_tests.py` under the gate lock and the cap:
`Passed: 4735, Skipped: 39, Failed: 0`, 5 m 4 s.

On the final head `844d63ea`, the full .NET suite ran the same way: `Passed: 4759, Skipped: 39,
Failed: 0`, 5 m 36 s. The whole Python test row, run with the pinned `.static-gates/python`
provisioned from the lock, ran 149 tests. Four failed, all c8 rows of parts 2b and 3 (`test_c8_campaign_dumps.py`
and three in `test_coverage_metric.py`). Each fails with "c8 coverage tool unavailable", because this
host has no coverage pnpm store; none is in this area.

The nine inherited failures are in `test_coverage_metric.py` and the c8 tests (parts 2a, 2b and 3).
They need the pinned `.static-gates/python` and the coverage pnpm store, which this host lacks.

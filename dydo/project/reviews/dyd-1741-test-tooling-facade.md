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
independent review. The plants are in [the plant record](./dyd-1741-test-tooling-facade-plants.md),
and what each failed review round found and how it was closed is in
[the rounds record](./dyd-1741-test-tooling-facade-rounds.md).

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
| Ha | hostile `HOME` and XDG git config (hooks that leave a marker, gpgsign, default branch), `GIT_DIR` and `GIT_WORK_TREE` on a foreign checkout, `BASH_ENV`, `ENV`, `SHELL=/bin/bash`, proxies, `GH_REPO`, a `PATH` entry `a:b` with a marker `git` | 66 OK on `bc682825`; 83 OK on `844d63ea`; 84 OK on `3fa67cd6` | unchanged, no marker |
| Hb | `TMPDIR` holds `"`, a space and `é` | 66 OK on `bc682825`; 83 OK on `844d63ea`; 84 OK on `3fa67cd6` | unchanged |
| Hc | `TMPDIR` holds `:` | all fail at setup, naming the folder, on each revision (66, 83, 84) | unchanged |
| Hd | `TMPDIR` inside a git checkout below a foreign `dydo.json` | 66 OK on `bc682825`; 83 OK on `844d63ea`; 84 OK on `3fa67cd6`, the outside-Git row skipped by name | unchanged |
| He | `TMPDIR` is a link | 66 OK on `bc682825`; 83 OK on `844d63ea`; 84 OK on `3fa67cd6` | unchanged |
| Hf | Ha with `TMPDIR` inside the hostile folder | 66 OK on `bc682825`; 83 OK on `844d63ea`; 84 OK on `3fa67cd6` | unchanged |

## Refusals

The hook stopped four commands on their form. Each message prescribed a route, and each route was
used once for the identical task:
- a chained `cd` → literal paths;
- a Python edit on stdin → the file tool;
- variable expansion in a `ln` → a literal path;
- a heredoc write → the file tool plus `cat` of literal paths.

No other refusal.

## Counts and times

| | Tests | Time |
|---|---|---|
| Old area at `107394ce` | 11 Python (3 files); the 6 moved metric tests not timed apart | 1.6 s |
| New Python area at `bc682825` (round 0) | 66 in 7 files and 11 classes | 25.6 s |
| New Python area at `844d63ea` (round 1) | 83 in 10 files and 15 classes | about 28 s |
| New Python area at `3fa67cd6` (round 2) | 84 in 10 files and 15 classes | about 28 s |
| New C# area, `bc682825` → `3fa67cd6` | 5 methods, 15 rows → 6 methods, 18 rows | 1 s |
| Python test row, whole, `107394ce` → `bc682825` | 83 → 132, with 9 failures on both, identical at base and head | 3.7 s → 28.8 s |

The full .NET suite ran through `run_tests.py` under the gate lock and the cap, on each revision:
- `4d5b6a8a`: `Passed: 4735, Skipped: 39, Failed: 0`, 5 m 4 s;
- `844d63ea`: `Passed: 4759, Skipped: 39, Failed: 0`, 5 m 36 s;
- `3fa67cd6`: `Passed: 4787, Skipped: 39, Failed: 0`, 6 m 17 s.

On `844d63ea`, the whole Python test row, run with the pinned `.static-gates/python`
provisioned from the lock, ran 149 tests. Four failed, all c8 rows of parts 2b and 3 (`test_c8_campaign_dumps.py`
and three in `test_coverage_metric.py`). Each fails with "c8 coverage tool unavailable", because this
host has no coverage pnpm store; none is in this area.

The nine inherited failures at `bc682825` are in `test_coverage_metric.py` and the c8 tests (parts
2a, 2b and 3). They need the pinned `.static-gates/python` and the coverage pnpm store, which this
host lacked then.

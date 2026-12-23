---
explains: ["DynaDocs.Tests/coverage/python_coverage.py", "DynaDocs.Tests/coverage/javascript_coverage.cjs", "DynaDocs.Tests/coverage/csharp_coverage.py", "DynaDocs.Tests/coverage/typescript_join.py"]
area: reference
type: reference
---

# Coverage Tools: Coverage Collectors

[Coverage and Assurance Tools](./coverage-tools.md)

## Coverage collectors

| Stack | Collector | Mechanism |
|---|---|---|
| `python` | `python-coverage` | coverage.py 7.16.0 with branch coverage, plus a flat per-process callable witness. `python_coverage.collect` writes `config.json`, the callable inventory of every target computed once (`inventory.pickle`, sealed with the SHA-256 of its pickled body and written only when it reads back through a process's own path as exactly the inventory computed, which a process reuses only for a source whose SHA-256 and compile state - interpreter build, `-O` level and debug ranges - match and whose entry is internally consistent, recomputing the rest; a missing, unreadable, damaged or malformed cache is a miss, never a startup failure; a cache deliberately rewritten and resealed is a forgery and out of scope, since whoever can write it can rewrite `sitecustomize.py`) and puts a generated `startup/sitecustomize.py` onto `PYTHONPATH`. `config.json` also names the collecting interpreter's own `purelib` and `platlib` as `packages`. A measured process searches them after its own path, and only while it imports coverage.py, so a process of the same build started outside its venv (`sys._base_executable`) imports the collector's coverage.py and is measured, then restores search-path precedence so unrelated packages resolve as they would unmeasured; instrumentation dependencies remain in `sys.modules`; a process that still cannot measure fails the campaign. It runs the ordinary unittest suite through `python -m python_suite`, which records the suite's own verdict in `suite.json` before the process's measurement finishes: a recorded failure is failed tests, exit 1, while a nonzero exit after a recorded pass, such as exit 70 below, or no recorded verdict at all, produces no report, exit 2, never failed tests. A suite whose tests failed and whose verdict cannot be written exits 3 instead, which the Python, c8 and .NET campaigns take as failed tests, exit 1 (DYD-2498). It then combines the `.coverage` data with every `counter-*.json` receipt. Each measured process opens one reporting connection at startup to the loopback port `collect` listens on, found in `DYDO_PYTHON_COVERAGE_FAILURES` or, without that variable, in the `port` of `config.json`, names itself on it and holds it until exit. An `Exception` during measurement startup, or any `BaseException` during its exit `finish`, goes on that connection, naming the pid, phase and command line, so it takes no new descriptor and does not depend on the output or on any parent passing the exit on; a clean exit closes the connection with nothing more, and a killed process's close counts as such. `collect` fails instead of combining the rest on any failure, on an unreadable or incomplete record, or on a connection still open 5 s after its command returned. Opening the connection is part of startup: a connect refused, reset, timed out after 0.1 s or short of an ephemeral port is retried three times within 0.47 s, and a process still without a connection, including one that cannot create its socket, find its port or import `python_coverage`, exits 70 at startup before its program runs, so no measured program runs without one; a gone reporting peer (for example `EPIPE`, `ECONNRESET`, `ECONNABORTED`, `EBADF` or `ENOTCONN`) also ends the report with exit 70. Recoverable zero-byte send errors (`ENOBUFS`, `EAGAIN`/`EWOULDBLOCK`, `ENOMEM` and `EINTR`, including their Windows socket equivalents) retry the full framed record for 0.25 s with 0.01 s backoff: these mean temporary buffer/memory pressure, would-block or interruption, not a gone peer. After that budget, or on an unclassified socket error, the sender tries a compact, named failure record. If even that cannot be sent, it stops sending and keeps the connection open until the collector closes it, so a command that returns fails after the settle; a parent still waiting for that child also waits for the collector to close. It never silently closes a healthy connection on retry exhaustion. Every other `BaseException` interrupting a failure send retries the full framed record for as long as interruptions recur, keeping the connection open: a partial record followed by a full one is unreadable and also fails the campaign; a process still reporting at command end fails the campaign after the settle. Once a full frame is sent, the connection closes and the first reporting interruption is re-raised, or the caller re-raises the original measurement failure if sending was uninterrupted. An interruption while opening or naming the reporting connection exits 70 before the program runs. A `BaseException` outside `Exception` (such as `KeyboardInterrupt` or `SystemExit`) during measurement startup propagates without a failure record: it aborts interpreter startup before the program runs, so it does not fail the campaign under a parent that ignores that exit. Three cases are the honest limit of what `collect` can observe: a killed child; a process that never ran its program whose parent ignores both its exit code and its missing output; and an asynchronous signal delivered while a failure report is in flight, which is in the same class as a killed child. A process without `DYDO_PYTHON_COVERAGE_CONFIG` stays unmeasured and silent: the generated `sitecustomize.py` then imports nothing |
| `node` | `javascript-coverage` | `node javascript_coverage.cjs` over `node_tests.cjs`, reported by `c8 report` 12.0.0 with `--all --exclude-after-remap=false`; Istanbul function and branch counters are joined to the ESLint callable inventory. The campaign runs the test command itself with `NODE_V8_COVERAGE` and waits for it before c8 reads the V8 dumps, so the join reads only whole dumps of the test command's own processes; c8's own runner would also start a watchdog that writes a dump nobody waits for, which the join could read cut (DYD-3258). The campaign's `--suite-run` wrapper runs the test command and records its own exit in `suite.json`, so that exit is the suite verdict: a failing test command exits 1, and a nonzero `c8 report` exit after a passing one, such as a report c8 could not write, produces no report, exit 2 (DYD-2368) |
| `dotnet` | `csharp-coverage` | `run_tests.py --assurance-output <dir>`: one isolated Git worktree copy of the working candidate, one AltCover campaign inside a Windows Job object, evidence published back outside the snapshot. The suite under the AltCover runner records its own exit in `subject.json`, and that record, not the runner's exit, which also covers AltCover's collection, is the suite verdict: a recorded failure is failed tests, exit 1, while a failed runner after a recorded pass, or no record at all, produces no report, exit 2 (DYD-2495), unless the suite exited 3 because it failed and could not write its record, which is failed tests, exit 1 (DYD-2498) |
| `viewer` | `typescript-coverage` | `pnpm -C viewer run coverage` with `--coverage.reporter=lcov`, `--coverage.reportsDirectory=<raw>/coverage` and a vitest JSON report added; `typescript_join.py` joins the Istanbul LCOV to the `typescript-source` walker's callables |
| `statechart` | `typescript-coverage` | `javascript_coverage.cjs --typescript-run` runs the package test script with source-stable Istanbul counters after Node strips TypeScript types without moving positions. A preload hook instruments only inventory targets and follows spawned Node processes through `NODE_OPTIONS`. Per-process JSON reports live in `<raw>/istanbul`; TAP records the suite verdict. Each process opens its `.pending` report at startup and never throws at exit, whatever write fails, so a lost report never fails a test; a report written but never published stays a nonempty `.pending` file, and a campaign whose tests passed beside any such file produces no report, exit 2. An empty `.pending` file is a process killed before its exit (DYD-2495, DYD-2498). `typescript_join.py` joins statements, branches and callable bodies to the existing walker, then `statechart_platform.py` partitions them. Native Node LCOV is retained as diagnostic evidence, not the policy denominator |

A maintained JavaScript file with no filename extension is recorded as an `unmeasurable` note naming
DYD-105, so the report says what it did not measure and the row still exits 0.

The Python, JavaScript and TypeScript rows take their targets from the source inventory through
`gate_adapter._target_paths`: the stack's non-test rows. The external-host drivers of DR 048's
Amendment 2026-09-17 were deleted in the 4.0.0 purge; their conditional exemption is retired.

The viewer TypeScript join reads Istanbul LCOV per module: `DA` lines for line coverage, `BRDA` branches
for branch coverage, and `FN`/`FNDA` function counters. Node's reporter can give two functions the
same name; their `FNDA` counters follow their `FN` lines in order, so each pairs with its own line
rather than the last counter of that name. Each `DA` line belongs to the innermost
callable spanning it, so a component is charged neither the complexity nor the coverage of its
callbacks. A callable whose own Istanbul counter is zero covers none of its lines, even on a line
other code hit, and a callable with no line of its own is measured by that counter alone; with no
single counter on its line it has no points and is a `no-points` note. Top-level statements form a `<module>` callable scored by
the walker's module metrics, as Python's module entry is. A target absent from the LCOV is
declarative only when the walker finds no runtime statement in it. The viewer's `vite.config.ts`
keeps `src/api/types.ts` out of the report, so that file passes this way. Any other absent target
is an `absent-from-campaign` note. A record for a source outside the repository, such as the managed Pele a statechart
test loads, is no target and is not read. The suite verdict is `suite_exit`,
taken from vitest's JSON report rather than the process exit; `viewer/vite.config.ts` sets no
coverage thresholds. The statechart row takes it from the TAP
summary: a failed or cancelled test, or no test at all, fails the suite, and the row records the
skipped count beside it. A nonzero process exit while the recorded suite passed is a gap. Only the
runner's own record decides failed tests: without a readable record the row produces no report,
exit 2, whatever the runner exited, since vitest also exits 1 when its JSON reporter cannot write
after passing tests (DYD-2501).

Each row above is the stack's single suite execution under `--force-run`: the declaring stack's test
row is derived from it and launches nothing of its own. The C# campaign is Windows-only, so a Linux
host derives no verdict for `dotnet` and keeps that stack's separate test execution. The Python and
JavaScript collectors need `DynaDocs.Tests/coverage/requirements.lock` and
`DynaDocs.Tests/coverage`'s pnpm lock installed, or they cannot launch a suite at all. The TypeScript
collectors also need `viewer/node_modules` from `pnpm -C viewer install --frozen-lockfile` and the
statechart package's from `pnpm -C skills/engineering/statechart/scripts install --frozen-lockfile`;
the statechart static row needs both, since its typecheck compiles with the viewer's TypeScript.

Coverage is a metric, never a gate: [DR 068](../project/decisions/068-gate-set-mutation-over-coverage-changed-files-only.md) retired the line and branch floors and HCRAP, and its
2026-12-09 amendment leaves a coverage row failing only on its own failed tests.
`gate_policy.coverage_notes` validates the joined modules of every stack the same way and returns
notes, never findings: a module the tool measured no method or point in, or a callable with no
measured point, is a `no-points` note. A malformed measurement still raises, because it is no
report. A module that claims to be non-executable may carry no lines or branches; one that carries
callables but no measured point is executable and unmeasured, a `no-points` note. The
cognitive and parameter limits are no longer applied here; `gate static` applies them. Extensionless
JavaScript, which the native analyzer cannot identify (DYD-105), is an `unmeasurable` note. A target
the tool left out of its output is an `absent-from-campaign` note: a .NET inventory source absent
from the campaign, or a module absent from coverage.py's, c8's or Istanbul's data; a callable V8 or
Istanbul left out is a `no-points` note. A duplicate identity, a malformed report or a disagreeing
hit count still raises. Each note is in
the summary's `notes` and is printed as a `note:` line in the report.

---

## Related

- [Coverage and Assurance Tools](./coverage-tools.md)

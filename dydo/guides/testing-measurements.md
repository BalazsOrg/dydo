---
area: guides
type: guide
explains:
- DynaDocs.sln
- "**/*.csproj"
- Directory.Build.props
- DynaDocs.Tests/coverage/gap_check.*
- DynaDocs.Tests/coverage/run_tests.py
- DynaDocs.Tests/coverage/gate_*.py
- DynaDocs.Tests/coverage/inventory.py
- DynaDocs.Tests/coverage/*_metrics.*
- DynaDocs.Tests/coverage/metrics/*.cs
- DynaDocs.Tests/coverage/*_coverage.*
- DynaDocs.Tests/coverage/*_join.py
- DynaDocs.Tests/coverage/*platform*.*
- DynaDocs.Tests/coverage/coverage_union.py
- DynaDocs.Tests/coverage/windows_job.py
- DynaDocs.Tests/coverage/release?proof*
- viewer/*.json
- viewer/*.config.ts
- viewer/pnpm-lock.yaml
- viewer/src/testSetup.ts
- viewer/src/api/types.ts
- viewer/fixtures/fixtures.test.ts
- viewer/e2e/**/*.ts
- .gitignore
- skills/engineering/statechart/PROVENANCE.md
- skills/engineering/statechart/scripts/*.json
- skills/engineering/statechart/scripts/test/tlc.ts
- skills/engineering/statechart/scripts/test/java.ts
- skills/productivity/animatic/PROVENANCE.md
- .github/workflows/ci.yml
- .github/workflows/coverage.yml
- .github/workflows/guard-performance-proofs.yml
---

# Testing Measurements

What this repository's [testing facade](./testing-facade.md) measures, per stack and platform, and
the gate corrections on record under the [Testing Strategy](./testing-strategy.md).

## What this repository measures

Fifteen rows are configured: a test, a static and a coverage adapter for each of `dotnet`, `python`,
`node`, `viewer` and `statechart`. Mutation is unavailable on every stack: on the first three with
the reason `Pending DYD-103`, and on `viewer` and `statechart` because no TypeScript mutation
mechanism is adopted. An
unavailable capability is a failed-closed 2, never a passing gate. Each stack's coverage row
declares its suite verdict, so under `--force-run` a declaring stack's test verdict comes from its
coverage row's single instrumented execution. The `dotnet` stack runs inside
an isolated Git worktree copy of the working candidate; the other four run in place.
[Coverage Tools](../reference/coverage-tools.md) holds the exact commands, artifacts, exit meanings
and summary schema.

The `viewer` stack is the map viewer's TypeScript under `viewer/src/`. Its rows call the viewer's
own pnpm scripts: `test` runs `pnpm -C viewer run test`, the static row runs `typecheck` and `lint`
and reads each compiler and ESLint diagnostic as a finding, and the coverage row runs `coverage`
with an LCOV reporter and a vitest JSON report added on the command line. Every other gate comes from
the tools the other stacks use, pointed at the viewer's sources: the same ESLint and SonarJS walker
for cyclomatic complexity, cognitive complexity and parameters, dependency-cruiser for cycles (type-only
imports count as edges), knip for unused files and exports, and jscpd for clones. Coverage is
read per module from Istanbul LCOV and joined to the walker's callables. The build
command is not a gate row: the typecheck carries the strict-types invariant, and building would write
the `viewer/dist` that the .NET build embeds.

The `statechart` stack is the statechart runtime's TypeScript under
`skills/engineering/statechart/scripts/` that dydo wrote or adapted. Its `PROVENANCE.md` pins the
upstream pstack commit and lists the Git blob hash of every upstream TypeScript file there. A file is
measured exactly when its bytes hash differently from its line, or it has no line, so editing an
upstream file makes it a target with no list to update. Its test row runs the package's own
`pnpm` test script after `pnpm install --frozen-lockfile`. The managed prerequisites reach it through
the caller's environment, as `TLA2TOOLS`, `JAVA` and `STATECHART_PELE`; a test without one skips
by name and leaves its code uncovered. The coverage row runs the full package suite on Linux;
Windows runs only the files and exact test names in `statechart-platforms.json`, requiring every
selected case to appear once and pass without a skip. Source-stable Istanbul JSON counters follow
the CLI, worker and native-entry processes the tests spawn and include zero-hit points in unloaded
target modules. Joined to the walker's callables, they provide the report's denominator,
partitioned by the map's native callable ownership: Windows measures its declared callables and
Linux measures the remainder. Native Node LCOV is diagnostic output only. The row excludes test
files, while a helper beside them remains measured. The static row typechecks the
package's own tsconfig, strict with `noUnusedLocals` and `noUnusedParameters`, using the viewer's
locked TypeScript, since the package declares no compiler, and reads each diagnostic as a finding.
It also runs the walker, dependency-cruiser, jscpd and knip in the package's own workspace. Knip and
the typecheck keep the byte-identical upstream files in their programs, since what those files
import and declare decides whether a measured export is used or a measured call type-checks. A type
error in one is still a finding, but neither judges its own dead code. The compiler's unused checks
stand in for the viewer's lint, as no lint row runs here.

Static measurement covers all maintained source of a stack, test files included: complexity,
parameters, dead code, nested ternaries, dependency cycles, unused exports, clones and the native
analyzers all read test code as well as product code.

Coverage measures only target modules. The role comes from the build, not from a naming
convention: for C# from each project's evaluated `IsTestProject`, for Python, JavaScript and
TypeScript from native test discovery. A viewer test is a `viewer/src/**/*.test.ts(x)` file that
imports `vitest` and calls `test` or `it`. Any other viewer module that imports `vitest`, such as
the `testSetup.ts` vitest loads before every file, can only run under the runner, so it is test
harness: role `test` with `nativeTest: false`. A statechart test is a `test/*.test.ts` file that imports `node:test` and calls `test`;
any other statechart module that imports `node:test` is harness in the same way. A folder makes no
module harness: `test/tlc.ts` and the stand-in `test/java.ts` import no runner, so they are targets
like any other module. Test bodies, fixtures and assertion helpers supply the evidence; they are
not coverage targets and are never required to cover themselves. A maintained gate producer or
runner is a target even under a test directory - `GateMetrics` and the `DynaDocs.Tests/coverage`
runners are measured, while the `DynaDocs.Tests` assembly is instrumented for identity only.
[DR 067 T5](../project/decisions/067-what-tests-are-for.md#decision) defines the test-to-code rule:
every suite test carries a job tag naming a trap, traced contract or edge. Its job-tag lint replaces
module-to-test-file associations. The executable lint is not implemented here yet; reviewers check
the tags until it lands. Test selection belongs to DYTEST (DYD-1192).
The two external-host drivers named in DR 048's Amendment 2026-09-17 were deleted
in the 4.0.0 purge, so their conditional coverage exemption is retired.

Three gaps are recorded rather than dropped or weakened. The first is mutation: on `dotnet`, `python`
and `node` it is DYD-103; on `viewer` no TypeScript mutation mechanism is adopted, and no ticket
currently tracks that gap. The
JavaScript coverage row carries a second rule that currently reports nothing: a maintained
JavaScript file with no filename extension, which the native analyzer cannot identify, would be an
`unmeasurable` note naming DYD-105, never a failure, and no maintained JavaScript file here lacks an
extension.

The second gap is the viewer's TypeScript outside `viewer/src/`, which is DYD-276. That means the
Playwright specs and helpers under `viewer/e2e/`, `viewer/fixtures/fixtures.test.ts`, and the root
configs `vite.config.ts`, `eslint.config.ts` and `playwright.config.ts`. The source inventory lists
each in `excluded` with the reason `typescript-outside-viewer-src`. They stay under the typecheck,
whose tsconfig includes them, and under the lint, whose `eslint .` enforces cognitive complexity,
nested ternaries and parameters. knip's viewer graph judges them too, since its plugins load the
whole package and an unused verdict needs that graph. What they lack is the gap_check walker, the
clone and cycle gates. TypeScript under `viewer/dist`, `viewer/coverage`
or `viewer/node_modules` would fall outside `viewer/src/` the same way, and Git ignores all three.

The third gap is the statechart runtime's TypeScript that is still byte-identical to its pinned
upstream file, which DYD-590 decides. The same rule records it: the inventory lists each such file in
`excluded` with the reason `typescript-outside-viewer-src`, and its `origin` carries the upstream
commit, path and blob hash it matches. The package's tests still run it,
and the statechart knip graph holds it, listed as `ignored`, so the exports it uses count. It stays
under the strict typecheck, but its own unused bindings are listed rather than judged. What it
lacks is the walker, the clone and cycle gates, the unused-binding gate, and coverage measurement.
The moment its bytes change, it leaves this gap and becomes a measured target.

The `animatic` skill's JavaScript under `skills/productivity/animatic/scripts/` is vendored upstream
code, which DR 048 excludes; it is not a gap. The same rule decides it: the skill's `PROVENANCE.md`
pins the upstream commit and lists each script's Git blob hash, and the inventory lists a script
still byte-identical to its line in `excluded` with the reason `vendored-upstream`, its `origin`
carrying the record, commit, upstream path and blob. No node static or coverage row reads it, knip's
graph included. The moment its bytes change, or a script with no line appears, it is a measured
JavaScript target.

A viewer module absent from the LCOV report counts as declarative only if the walker proves it so, with
every top-level statement a type, an interface or a type-only import or export, as
`viewer/src/api/types.ts` is. Any other absent module is an `absent-from-campaign` note.

## Python platform coverage

Python coverage has explicit platform ownership under
[DR 048's platform measurement amendment](../project/decisions/048-one-level-static-gates-certainly-wrong-no-escape-hatch.md).
`DynaDocs.Tests/coverage/python-platforms.json` assigns native
callables to Windows; Linux measures every other target and every mixed module's neutral
remainder. Source pins make selection drift a measurement error. The manual `Coverage` workflow's
two `python-coverage` jobs run the whole Python suite, partition its points by platform and
publish the unfiltered native measurements; coverage is a metric, so no threshold applies to
either portion. The dependent union combines the reports of one clean candidate and accounts for
every line, branch and callable body. It refuses only reports of different or dirty commits; failed
tests and a missing, partial or gapped report are notes, because each leg's own uninstrumented test
step decides its job ([Platform Measurement](../reference/coverage-tools-platforms.md)).

## .NET platform coverage

.NET coverage applies the same ownership to the statechart's Windows-native code.
`DynaDocs.Tests/coverage/dotnet-platforms.json` names Windows-owned members per source and pins
each source. A point belongs to the member whose emitted body owns it, so a lambda or field
initializer goes with its member. A branch belongs to its origin line. Linux runs the full suite
and measures every other point, including the neutral remainder of mixed files. Windows runs only
the selection's named tests, which reach the named members, and judges them by per-test results.
A declared test without an executed result, a result that is not Passed, or a result outside the
selection fails the Windows run; theory rows count under their method. No threshold applies to
either portion. The manual `Coverage` workflow's `dotnet-coverage` job runs
both legs on the dispatched commit, `github.sha`, Linux on `ubuntu-24.04` and Windows on
`windows-latest`. Push and pull-request CI's `dotnet-tests` job runs the same Linux suite and
Windows selection uninstrumented, on the run's own commit: the merge ref on a pull request and the
pushed commit on a push. Every `ci.yml` job checks out that same commit, so each helper and lock the
workflow names comes from the tree it runs on, and the preflight receipt still records both
`pr_head_sha` and `merge_ref_sha`. The dependent `dotnet-coverage-union` job combines the reports
of one clean commit. It rebuilds that commit's complete zero-hit Linux denominator and compares each
report with its own platform's points and owners. It refuses only reports of different or dirty
commits; failed tests and a missing, partial or mismatched report are notes.

The Windows .NET legs run only the statechart's selected tests, so the guard's tests run on
Windows in a separate job. The hosted `guard-windows` job builds the candidate commit on
`windows-latest`, the merge ref on a pull request and the pushed commit on a push, and runs the
classes in that job's `GUARD_CLASSES` in `.github/workflows/ci.yml`, the one list of selected
classes, without instrumentation. It fails when `dotnet test` fails, when the selection yields no results, when a
class yields none, or when any result is not Passed, so a skip fails it. It adds no points to
either coverage report.

Native error codes are read in the native call's own statement, as in
`Check(Native(...), Marshal.GetLastPInvokeError())`. The coverage row instruments with AltCover `--eager`,
and each visit flushes its trace through a P/Invoke that replaces the thread's last error. Visits
fall at statement and branch boundaries, so a read in a later statement sees the visit's error,
not the native call's.

## Dormant guard performance proofs

The guard's repeated numerical performance proofs, the `PerformanceProof=Release` tests in
`BashCommandAnalyzerTests`, are a dormant suite (DYD-859). They show that reading a command stays
linear and within its time and memory budget on inputs up to 100,000 characters. Repeating that
measurement on every run costs far more than it tells, so no ordinary run includes them:

- `DynaDocs.Tests/DynaDocs.Tests.runsettings` filters them out of every `dotnet test` of the test
  project, and VSTest joins that filter to any `--filter`, so a filtered run leaves them out too.
  The `guard-windows` filter also names the exclusion.
- No `ci.yml` job, required check or `dydo merge` expectation runs or needs them.
- Instrumented coverage runs each one's cheap coverage witness, as `release-proofs.json` maps it,
  and the `Shared` proofs, which measure once and are their own witnesses. The coverage selection
  and denominator are unchanged.

Run the suite when a fundamental change to how the guard reads commands, a suspected performance
regression or a new reader architecture calls for it. Run it under the full-gate lock and 8G cap:
`.static-gates/python/bin/python DynaDocs.Tests/coverage/release_proof.py run`. It opts in with
`-p:PerformanceProofs=true`, builds Release in the isolated worktree, runs
`PerformanceProof=Release|PerformanceProof=Shared` uninstrumented, and judges the TRX against the
map: all 120 mapped results present once and passed, from the Release build, the lane check
included. Its receipt is `DynaDocs.Tests/coverage/results/release-proof/receipt.json`. On hosted
Linux, dispatch `.github/workflows/guard-performance-proofs.yml`; `workflow_dispatch` is its only
trigger, and GitHub offers it once the file is on the default branch.

A failure there is a real regression signal: diagnose it. Don't rerun it until it passes, and
don't relax a bound. DYD-723's passing runs on `3b08adaf` and on feature push `30c2884c` remain the suite's
recorded evidence.

## Recorded gate correction: three dynamic Vulture uses

DR 048 admits a gate only where a violation is certainly wrong at a threshold where no exception
would be accepted, with no per-file suppression, and it makes the transition the validation: when
the gates first run on existing code, a failure over code that is right as it stands means the gate
is wrong and is corrected, and the triage is recorded. Dead code is such a gate, run for Python as
`ruff check --isolated --select F` plus Vulture. Vulture is a heuristic - it reports a name with no
static reader - and three of its reports here name symbols that a real caller reads at run time
through a mechanism no static analysis can see.

`DynaDocs.Tests/coverage/gate_collect.py` holds those three as exact `(path, message)` pairs in
`_DYNAMIC_VULTURE_USES`. `classify_vulture` moves a matching row out of the findings and into the
collector's `semantic_uses`, tagged with its witness.

| Path | Vulture message | Witness | Why the finding is wrong |
|---|---|---|---|
| `DynaDocs.Tests/coverage/python_coverage.py` | `unused function 'startup_from_environment'` | `python-coverage-startup` | `python_coverage.collect` generates `startup/sitecustomize.py`, whose two lines import and call the function, and puts that directory on the child's `PYTHONPATH`. CPython runs it at interpreter startup in every process of the campaign, so the only caller is a file written at run time and no static caller can exist. |
| `DynaDocs.Tests/coverage/windows_job.py` | `unused attribute 'cb'` | `windows-native-abi` | `Startup.cb` is a `_fields_` member of the ctypes mirror of Win32 `STARTUPINFOW`. `native_run` sets it to `sizeof(StartupEx)`, and the kernel reads it when `CreateProcessW` receives `byref(startup)`. |
| `DynaDocs.Tests/coverage/windows_job.py` | `unused attribute 'flags'` | `windows-native-abi` | The same ABI: `Startup.flags` carries `STARTF_USESTDHANDLES` for `CreateProcessW`, and `BasicLimits.flags` carries `KILL_ON_JOB_CLOSE` for `SetInformationJobObject`. Python writes them; only the kernel reads them. |

This is a correction, not a waiver:

- Nothing in the measured source changes: there is no pragma, no ignore file, no inline suppression
  comment and no per-file exemption in the code being measured. The correction lives entirely in the
  collector, as the exact three-row `(path, message)` table in `gate_collect.py`, and no other module
  can inherit its pairs. It is the only thing that moves a Vulture row out of the findings, and it
  cannot hide one: what it takes out it republishes in the collector's `facts.semantic_uses`. Adding
  a fourth pair is another DR 048 §5 triage to record, not a routine edit; reach for it as somewhere
  to put an inconvenient finding and it becomes the escape hatch §1 refuses.
- The pairs are exact, so drift re-raises the finding. Rename the function, rename an attribute, or
  let a Vulture upgrade reword its message, and the row no longer matches and becomes an ordinary
  dead-code finding again. Because Vulture's message does not name the owning structure, the
  `flags` pair covers every `unused attribute 'flags'` row in `windows_job.py` - the
  `STARTUPINFOEX` one and the two job-limit ones - and would cover a new one added to that file;
  any other name or file is outside it.
- The measurement keeps emitting the evidence beside the record. Every reclassified row is
  published in the `python-dead-code` collector's `facts.semantic_uses` in
  `DynaDocs.Tests/coverage/results/adapters/python-static.json` with its path, line, message,
  confidence and witness, so a reader of the artifact sees the raw Vulture output and the triage
  together.

## Related

- [Testing Strategy](./testing-strategy.md) - the portable policy
- [Testing Facade](./testing-facade.md) - the facade, its grammar and manifest
- [Coverage Tools](../reference/coverage-tools.md) - adapter commands, schemas and provenance
- [DR 048](../project/decisions/048-one-level-static-gates-certainly-wrong-no-escape-hatch.md) -
  one-level static gates, no escape hatch

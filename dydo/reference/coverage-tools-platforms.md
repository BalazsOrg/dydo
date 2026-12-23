---
explains: ["DynaDocs.Tests/coverage/python_platform.py", "DynaDocs.Tests/coverage/dotnet_platform.py", "DynaDocs.Tests/coverage/python-platforms.json", "DynaDocs.Tests/coverage/dotnet-platforms.json"]
area: reference
type: reference
---

# Coverage Tools: Platform Measurement

[Coverage and Assurance Tools](./coverage-tools.md)

Python platform measurement is configured in `DynaDocs.Tests/coverage/python-platforms.json`.
Its explicit neutral rule assigns all ordinary inventory targets to Linux. Its three mixed-source
entries name Windows-native callables and pin the normalized source bytes; every unnamed point
in those modules stays Linux-owned. Review those entries whenever their source changes. Coverage
is a metric, never a gate ([DR 068](../project/decisions/068-gate-set-mutation-over-coverage-changed-files-only.md) and its 2026-12-09 amendment): platform ownership places each
point in one platform's report, and no policy is applied to either portion. The cognitive and
parameter limits belong to `gate static`. See
[DR 048's platform measurement amendment](../project/decisions/048-one-level-static-gates-certainly-wrong-no-escape-hatch.md)
for the measurement rules and its 2026-12-09 amendment for what they now decide.

Run the ordinary `gap_check.py report coverage --stack python` on Linux and Windows against the
same candidate. Each invocation still runs the entire native unittest suite. The collector keeps
the full coverage.py report and counters, then `python_platform.py` partitions the denominator
and emits `platform_selection` beside the measured modules in `adapters/python-coverage.json`.
The receipt includes all source hashes, the reviewed selection hash and ownership of every
line, branch, callable and callable body point. Missing selection, unsupported platforms and
source/callable drift fail before the suite starts.

The manual `Coverage` workflow (`.github/workflows/coverage.yml`, `workflow_dispatch` only) always
runs the union job, whatever the native jobs concluded, and records their result in
`native-job-result.txt`. `coverage_artifacts.py select` takes each leg's latest-execution artifact;
a leg that left no execution, artifact or readable report is a note in the selection receipt, not a
refusal. The job then combines the reports from the same clean checkout, using the pinned Python
runtime and requirements.lock closure:

```sh
python DynaDocs.Tests/coverage/python_platform.py --linux DynaDocs.Tests/coverage/results/coverage-platforms/python-coverage-linux/adapters/python-coverage.json --windows DynaDocs.Tests/coverage/results/coverage-platforms/python-coverage-windows/adapters/python-coverage.json --output DynaDocs.Tests/coverage/results/coverage-platforms/union.json
```

Every platform union, Python, .NET and statechart alike, follows `coverage_union.py`. It refuses,
with exit 2 and no `union.json`, reports that name no candidate, measured a dirty commit or
different commits, or a checkout that is not that commit's clean root. Whether tests passed is each
leg's own question: a leg first runs its stack's tests uninstrumented through `gap_check.py test`, as
`ci.yml` does, and that step alone decides the leg's job, while its `report coverage` step continues
on error. Everything else is a note in `union.json`'s `notes` and leaves the union at 0: failed tests
a report records, a missing or unreadable report, the gaps and notes
a report carries, a report that is not usable as a measurement, and a portion that does not match
the partition rebuilt from the candidate's sources and selection (source or selection differences,
missing module, branch, line or callable-body points). Both jobs use the declared
Python 3.14.4 and Node 26.13.0 pins. The existing cancellation matrix and other CI suites remain
in place; release and publishing workflows are independent.

.NET platform measurement is configured in `DynaDocs.Tests/coverage/dotnet-platforms.json`. Its
`native` entries name Windows-native members by their Roslyn member name (`.ctor`, `get_Stage`,
`RunWindowsAsync`) and pin each source's SHA-256 with line endings normalized to LF. Windows
measures only those statechart and safe-delete members. Linux measures every other point.

`windows_tests` lists the fully qualified names of the selected Windows tests and records why
they run. Some tests reach the named native members. Others exercise Windows-specific .NET
behavior through shared dydo code. These include the tests for paths that differ only in case
and for overlong link targets.

`dotnet_platform.py` partitions the native join by emitted-body owner and
writes `platform_selection` beside the measured modules in `adapters/dotnet-coverage.json`. That
receipt holds the source and selection hashes, the owner of every line, branch and callable, and
on Windows the selected suite's pass count. A missing or drifted selection or an unsupported
platform fails before the campaign starts. So does, on Windows only, a selected test that is not
declared exactly once in its class (`discover_windows_tests`). A named member missing from the
compiled source inventory fails after the campaign, when the join is scoped (`_members` in
`scope`). A skipped selected test fails the Windows run. The raw `joined.json` keeps every native
point.

The `Coverage` workflow's `dotnet-coverage` job runs `report coverage` on `ubuntu-24.04` (the full
suite) and on `windows-latest` (the selected tests), each on the dispatched commit `github.sha`, and
uploads
`dotnet-coverage-linux-attempt-<run_attempt>` and `dotnet-coverage-windows-attempt-<run_attempt>`.
The dependent `dotnet-coverage-union` job runs whatever the legs concluded. It reads the run's job
record for its own attempt, and `coverage_artifacts.py select` takes the artifact of the attempt in
which each leg last ran, noting a leg that left none. The identity and the report of a taken
artifact must name that commit. Then the job runs:

```sh
python DynaDocs.Tests/coverage/dotnet_platform.py --linux DynaDocs.Tests/coverage/results/coverage-platforms/linux/adapters/dotnet-coverage.json --windows DynaDocs.Tests/coverage/results/coverage-platforms/windows/adapters/dotnet-coverage.json --output DynaDocs.Tests/coverage/results/coverage-platforms
```

The union refuses and fails as every platform union does, above. When at least one report is
usable, it rebuilds the clean candidate's zero-hit denominator on Linux, using the campaign's own
builds and AltCover instrumentation without running a suite, and compares each report with it: a
report should hold exactly its platform's lines, branches and callables of that denominator, under
the same source and selection hashes and owners, with a selected-test count on Windows only. A
report that does not, a missing report and a denominator that cannot be rebuilt are notes. It
writes `union.json` in the output directory. Run it
from a clean checkout with no earlier in-place AltCover output (`__Saved`) in `bin/`.

`DynaDocs.Tests/coverage/gap_check.py` is the canonical project testing facade. Its adjacent
`gap_check.json` is the schema 1 manifest that declares each stack's test, static, coverage and
mutation adapters. `dydo/reference/gap-check.example.py` is a mechanically derived byte copy of that
runner for other projects; the [Testing Strategy](../guides/testing-strategy.md) holds the copy rule
and the adopted policy.

---

## Related

- [Coverage and Assurance Tools](./coverage-tools.md)

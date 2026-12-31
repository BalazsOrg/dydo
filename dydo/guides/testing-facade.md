---
area: guides
type: guide
explains:
  - DynaDocs.Tests/coverage/code_check.py
  - DynaDocs.Tests/coverage/code_check_*.py
  - DynaDocs.Tests/coverage/code_check.json
  - DynaDocs.Tests/coverage/gap_check.py
  - DynaDocs.Tests/coverage/run_tests.py
  - DynaDocs.Tests/coverage/gate_versions.py
  - DynaDocs.Tests/coverage/requirements.lock
  - DynaDocs.Tests/coverage/.python-version
  - DynaDocs.Tests/coverage/sync_testing_example.py
  - DynaDocs.Tests/coverage/gate_inventory.py
  - DynaDocs.Tests/coverage/release_static.py
  - DynaDocs.csproj
  - dydo/reference/code-check-example/*
---

# Testing Facade

How this repository runs the [Testing Strategy](./testing-strategy.md): its testing facade, the
facade's command grammar, and its manifest. What the configured rows measure is in
[Testing Measurements](./testing-measurements.md).

## Current project facade

This repository exposes a project-local testing facade. It is a small Python runner beside a schema
1 JSON manifest. The facade selects declared adapters and executes their argv arrays directly: it
does not construct a shell command, infer an omitted gate, or turn missing assurance into success.

Run this repository's facade with the pinned local interpreter, because the `dotnet` static row
measures the caller's own package identities. The assurance environment uses CPython 3.14.4,
Node 26.13.0 and .NET SDK 10.0.303. The tests of dydo's network commands
also require shared runtime Microsoft.NETCore.App 10.0.16 or later: on an older one
these commands refuse to run. Package restore alone does not
provision that shared runtime. The pinned interpreter lives in the repo-root, gitignored
`.static-gates/python`, which an agent provisions without user action: on Linux,
`python3.14 -m venv .static-gates/python` then
`.static-gates/python/bin/python -m pip install -r DynaDocs.Tests/coverage/requirements.lock`;
on Windows, `python -m venv .static-gates/python` then
`& .static-gates/python/Scripts/python.exe -m pip install -r DynaDocs.Tests/coverage/requirements.lock`.
[Provisioning](../reference/coverage-tools.md#provisioning) lists the other toolchains and the
prepared-environment link. On Linux, use `py=.static-gates/python/bin/python` and invoke `"$py"`
instead of PowerShell's `& $py` below:

```powershell
$py = ".static-gates/python/Scripts/python.exe"
& $py DynaDocs.Tests/coverage/code_check.py all
& $py DynaDocs.Tests/coverage/code_check.py gate static
& $py DynaDocs.Tests/coverage/code_check.py report coverage
& $py DynaDocs.Tests/coverage/code_check.py --force-run
& $py DynaDocs.Tests/coverage/code_check.py gate mutation --since BASE
```

## Stable grammar

`test --stack NAME -- ARGS` runs only one selected test adapter and forwards the arguments
after `--` as literal argv items. `all` runs every declared test adapter by default, or the
selected stacks in manifest order. `gate static`, `report coverage`, and `gate mutation --since
BASE` run only that capability. `gate coverage` is a deprecated alias of `report coverage` through
4.0.0: it runs the same rows, writes the same result with operation `report coverage`, and prints a
deprecation notice to stderr. `capabilities` checks the same stack, isolation, command and path
contracts without running children or creating result artifacts. Valid configuration, including
declared unavailable capabilities, returns 0; malformed entries are reported as invalid alongside
valid peers and return 2. Mutation's argv structure is checked without requiring `--since` for inspection.
`--force-run` selects every test, static, and coverage row; it never runs mutation. When a stack's
coverage row declares its suite verdict, that row's single instrumented run is the stack's one test
execution and the test row is derived from it instead of launching the suite a second time.

`gate static` measures the whole tree and exits 1 on any finding. Whether a change passes is
`release_static.py`'s verdict on that run, by
[DR 068 rule 5](../project/decisions/068-gate-set-mutation-over-coverage-changed-files-only.md#decision).
It fails on a finding in a changed file, a type error in any file and a finding that names no tracked file,
and reports the rest. It exits 2 on a stack that was not completely measured at this commit. The release
runs it with `--released` for every stack, so by the files changed since the last published release.
`.github/workflows/static-gate.yml` runs the same two commands on every pull request and push. To judge
only your own change, run it with `--since <base>`, and with `--stack <name>` for one stack.

Bare invocation prints help, creates no result, and exits 2. A recognized operation writes one
`result.json` under the manifest's repository-contained `artifactRoot`. It records schema,
candidate commit and dirty state, operation, selected stacks, ordered rows, and aggregate exit.
If `git status` fails, `candidate.dirty` is `"unknown"`. The recorded commit still names HEAD when Git can read it.
Each row records its stack, capability, state, argv, working directory, isolation requirement and
evidence, raw child exit, result exit, artifacts, and any reason.
The result destination is prepared before dispatch. An unusable destination starts no adapter;
filesystem failures are reported as exit 2, while an already interrupted operation retains exit 130.

Exit 0 means every selected configured row passed. Exit 1 means a measurement failed. Exit 2 means
invalid, missing, malformed, unsupported, or unavailable work. Exit 130 means an interrupted
adapter completed cleanup. The aggregate preserves that priority: interruption, then unavailable or
invalid work, then measured failure, then pass. A coverage row is a metric: it exits 1 only when its
own tests fail and 2 only when it produces no report. Unreached code, files the tool cannot measure,
inventory gaps and modules without measured points are notes in its report and leave it at 0.

## Manifest and adaptation

The manifest has schema `1`, a repository-relative artifact root, and an ordered array of uniquely
named stacks. A stack declares `name`, `kind`, `cwd`, `isolation`, and all four capabilities:
`test`, `static`, `coverage`, and `mutation`. A configured capability owns an `argv` or
`current-python` command and artifact declarations; `current-python` prefixes argv with the
running interpreter. An unavailable capability has a reason and is a failed-closed result, not a
passing gate.

An `argv` executable path is resolved from the stack's declared working directory while the argv
record stays unchanged. Bare executable names use the platform search rules.

Manifest cwd, adapter and artifact paths are repository-relative and contained. A configured non-test
row must declare required artifacts and create or observably refresh each one during its successful
child invocation. The facade compares file metadata and content, recursively for directory artifacts;
an unchanged old report cannot pass. It never deletes or modifies old evidence to manufacture freshness.
This comparison establishes an observable change inside the child-operation interval; the isolation
adapter remains responsible for preventing another process from writing the same evidence path.
Mutation has exactly one argv item equal to `{base}`; the
facade replaces that one item with `--since`'s value. Isolation is a project adapter claim:
in-place work has direct evidence, while worktree and per-run requirements name a verified adapter.
The facade does not invent isolation.

DR 048 has one policy for every maintained module: warnings as errors and strict types, no dead code,
all tests passing and suite tests carrying job tags under
[DR 067 T5](../project/decisions/067-what-tests-are-for.md#decision),
cognitive complexity at most 20, at most seven parameters outside constructors, no supported nested
ternary, no clone meeting both 15 lines and 100 tokens, and no namespace or module dependency cycles.
[DR 068](../project/decisions/068-gate-set-mutation-over-coverage-changed-files-only.md) retired
DR 048's line and branch coverage floors and HCRAP: coverage is a report, run on demand, never a gate.
Only code not maintained here (generated, vendored, or minified) is excluded, plus the two named
external-host drivers that DR 048's Amendment 2026-09-17 exempted from the retired coverage
thresholds alone and from nothing else. There are no tiers,
classic CRAP thresholds, registry, annotations, or nesting-depth gate, and there are no
suppressions: a suppressed C# analyzer diagnostic on maintained source, an `istanbul`, `c8` or
`v8 ignore` comment, and an inline ESLint disable are a finding or ignored input, never an escape.
What DR 048 permits instead is correcting a gate that is wrong, with the triage recorded; this
repository has two recorded triages, that coverage exemption and the Vulture correction in
[Testing Measurements](./testing-measurements.md#recorded-gate-correction-three-dynamic-vulture-uses).
Mutation testing is separate. It is a tool, never a gate, and you run it by hand as
[Mutation Testing](./testing-mutation.md) says. `gate mutation` reports a stack without a reviewed
mechanism as unavailable.

The canonical runner is `DynaDocs.Tests/coverage/code_check.py` with the `code_check_*.py` modules
beside it. **To adopt it, copy every file of `dydo/reference/code-check-example/` into one folder of
your project, names unchanged,** then name that folder's `code_check.py` in
[`testing.runner`](../reference/configuration.md#fields). `code_check.json` there is the manifest to
adapt; the four Python files run as they are. A project that already has a `code_check.json` keeps its own.
The `.gitignore` keeps the bytecode Python writes there out of the tree the runner records. If the folder
already has a `.gitignore`, keep it and add the line `__pycache__/` instead of copying the example's.

**Ignore the results before the first run.** The runner writes them to the manifest's `artifactRoot`, counted from the
repository root. For the example that is `results`, so add the line `/results/` to the `.gitignore` in the repository root.
Without it, the next run finds the old results as untracked files and records `candidate.dirty` as true although no source
changed. With another `artifactRoot`, ignore that folder instead, and choose one that holds nothing you keep in Git.

The runner discovers the enclosing Git root; paths in the manifest resolve from that root. Outside
Git, they resolve from the runner's folder.

The example's Python files are derived copies, not a second maintained source:
`DynaDocs.Tests/coverage/sync_testing_example.py` writes them from the canonical bytes, and
`sync_testing_example.py --check` exits 2 when any differs. Regenerate them if they diverge. The
static gate excludes each copy only if its canonical file and the copy script both appear in the
source inventory, both exist on disk and the copy matches byte for byte.

`DynaDocs.Tests/coverage/gap_check.py` is the runner's old name, kept through 4.0.0. It runs
`code_check.py` in the same process, so arguments, output, exit status and interrupts are the same.
`run_tests.py` and the `Coverage` workflow still use it, until
[DYD-4146](https://linear.app/bodnar-balazs/issue/DYD-4146) moves them over and removes it.

Replace each project's cwd and artifact placeholders, supply the real isolation adapter, then enable
its capability with faithful argv. The ASP.NET example shows `dotnet test` but leaves execution
unavailable until a worktree adapter copies working changes. The React/Vite example shows Node
running `node_modules/vitest/vitest.mjs run`; its adapter must arrange per-run artifacts. The Python
example uses `uv run --locked --extra dev -m pytest` from the adapted Python project directory.
A fully adapted targeted test can run while other stacks remain unfinished. Default `all` still
reports every declared test row and returns 2 until all selected tests are available and valid.

Global JSON/schema/request errors start nothing. Row-local defects skip only that row; valid peers
run before aggregate failure is reported. Configured rows require command and artifacts and forbid a
reason. Unavailable rows require a reason, forbid executable commands/artifacts, and may carry
non-executable `exampleArgv` for adoption. A configured coverage row may additionally declare
`suiteVerdict` - an `exit` path and a `failure` match into its required report - so that under
`--force-run` its test row derives the verdict from that one instrumented execution rather than
running the suite again. Do not relabel an unwired available mechanism as a pass.
The example's own static and coverage rows stay unavailable until DYD-91's adoption pass gives each
applicable row a faithful command and evidence contract; mutation adoption is DYD-103.

An interrupt goes to the active adapter process group. The facade grants up to 30 seconds for adapter
cleanup before escalation, preserves raw child exit when observed, stops all remaining rows, and
records exit 130. Adapters
own cleanup; the router does not invent worktree or artifact isolation. DynaDocs' real cancellation
probe uses a safe filtered test and verifies its newly observed worktree directory and Git
registration have disappeared before the result is reported.

This holds when you start the runner with Python yourself. Through `dydo code-check`, Ctrl+C ends the runner and everything
it started at once and exits 2. The adapter then gets no time to clean up, and the result of that run may be missing.

## Related

- [Testing Strategy](./testing-strategy.md) - the portable policy this facade runs
- [Testing Measurements](./testing-measurements.md) - what the configured rows measure
- [Coverage Tools](../reference/coverage-tools.md) - adapter commands, schemas and provenance

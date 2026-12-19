---
area: project
type: reference
---

# DYD-3380 - The gate inventory and static collector tests, rebuilt from the spec

[DYD-3380](https://linear.app/bodnar-balazs/issue/DYD-3380) is part 5 of
[DYD-3329](https://linear.app/bodnar-balazs/issue/DYD-3329), one area of
[DYD-1741](https://linear.app/bodnar-balazs/issue/DYD-1741). Its base is `1fed74fae`
(`origin/feature/dydo-4-0-0`). It copies the method in [DYD-1734's record](./dyd-1734-guard-hook-rebuild.md).
This record is the author's and claims no independent review.

## Round 1

[DYD-3502](https://linear.app/bodnar-balazs/issue/DYD-3502) failed `214e30f55` with 6 blockers, 1 should and
1 nit. All are fixed in test code and this record. The branch merged `feature/dydo-4-0-0` at `8085bb792` first.
1. **Derived copy.** The baseline now holds the producer's test, so fixing DYD-3477 either way leaves the
   success row true. The refusal row breaks one prerequisite at a time: diverged bytes, no runner, no
   producer. Plant I17 drops the runner from the check.
2. **TypeScript dependencies.** The cruiser stand-in returns each stack's type-only cycle only under
   `--ts-pre-compilation-deps`. The row asserts each stack's module-cycle and exit 1. Plant TS1 drops the
   flag, and TS2 drops type-only edges.
3. **Lint exit 2.** It now comes beside a readable report holding messages. T12 plants the exit check alone.
4. **Versions.** The fixture adds a minimal JavaScript manifest, lock and empty store, so a matching
   toolchain exits 0. Each failing row names one stack. The clean row asserts the Python evidence from the
   provenance spec: the declared pin and its hash, the CPython implementation, the observed patch and the
   lock hash. A new row covers a declared JavaScript dependency the lock does not pin. Plants V09-V14.
5. **Documented requests.** The `projects` stand-in answers only the documented items and properties. The
   analyzer stand-in writes SARIF only when RunAnalyzers and RunAnalyzersDuringBuild are on, and the row
   asserts both passes. Plants P05, P06, A06 and A07.
6. **Prose.** The unresolved-import row asserts that the row does not pass and names `lib/a.mjs` and its
   import, whichever classification wins. The pin rows assert the failing stack and the offending value,
   not the sentence. The caller row keeps only the package name the spec's sentence carries.

- **Should:** the namespace rows use `gatemetrics_fixtures.PRODUCER_ROWS`, so a host missing a cached
  package skips by name.
- **Nit:** the round-0 count was 47 methods, not 49. The before time is now measured. N02-N05 are relabelled
  by what each drops, and N08 adds the property plant.

## Scope

The split comment on DYD-3329 gave part 5:
- the static-collectors section of `coverage-tools-statics.md`;
- `coverage-tools-provisioning.md`;
- the gate inventory;
- one old file, `test_gate_inventory.py`.

Two other records also hand rows here:
- part 1's record: `gate_adapter.main`'s collector orchestration;
- DYD-3403's record: the namespace-edge rows and `CSharpCollectorTests`, deleted in `6225915e4` and read
  there for traps.

The control-dydo and row-deadline tests the brief names were part 1's. DYD-3376 wiped and rebuilt them
(`test_verify_dydo_driver.py`, `test_facade_rows.py`), so this part adds no rows for them.
`gate_adapter.main`'s APPDATA and NUGET_PACKAGES row is also already in part 1's `test_adapter_main.py`.

## What ran

1. **Wipe.** `5cf3a1d66` deletes `test_gate_inventory.py`. The trap pass read it at `1fed74fae`, and read
   `test_csharp_metrics.py` at `6225915e4^`.
2. **Boundary cases.** Seven test files and one fixture module are added under `DynaDocs.Tests/coverage/tests/`.
   `gates_fixtures.py` drives each collector the way a static row does: in a child Python process over a
   scratch Git repository, through the adapter's own collector table (`gate_adapter._stack_methods`).
   Discovery and the source inventory run first. The named collectors are judged by `gate_run.collect_all`,
   so a gap is the row the adapter publishes and the exit is the row's (0, 1, 2). `release_proof.py verify`
   runs at its command line. Expected values come from the spec text.
3. **Tags.** Each method's docstring carries one `Job:`: `contract:` cites the spec source, `trap:` names
   the bug.
4. **Red check.** Round 0 ran 86 plants over 94 plant-test runs. Round 1 ran 100 plants over 108 runs, all
   red on the final tests, and every test goes red. See Plants.

## Behaviours and where they are tested

| Spec source | Behaviour | Rows |
|---|---|---|
| testing-measurements.md | a byte-identical animatic script is `vendored-upstream`, origin = record, commit, upstream path, blob; changed or unlisted, it is measured | `VendoredUpstreamTests` (2) |
| testing-measurements.md | viewer TypeScript outside `viewer/src` is `typescript-outside-viewer-src` | `TypeScriptScopeTests` (1) |
| testing-measurements.md | byte-identical statechart TypeScript is excluded with its upstream origin; changed, measured | `TypeScriptScopeTests` (1) |
| coverage-tools-statics.md | the `viewer`/`statechart` TypeScript split; `--ts-pre-compilation-deps` keeps a type-only cycle | `test_each_typescript_row_judges_its_own_half_and_finds_its_type_only_cycle` |
| testing-facade.md | the derived copy is excluded with runner, producer, producer's test and matching bytes; diverged bytes, no runner or no producer is refused, as a gap | `DerivedCopyTests` (2) |
| coverage-tools-statics.md | `projects`: Compile, PackageReference, IsTestProject, TargetPath; roles from the compiling project; failed restore, repeated Compile, test SDK without the role, no project, an uncompiled C# file are gaps | `ProjectEvaluationTests` (4) |
| coverage-tools-statics.md | `dependency_cycles`: each SCC of more than one member and each self-edge is one finding with sorted members; no depth bound; acyclic passes | `PythonModuleCycleTests` (3) |
| coverage-tools-statics.md | a dynamic import is a gap, not a finding | `test_a_dynamic_import_is_a_gap_not_a_finding` |
| coverage-tools-statics.md | dotnet edges pooled across projects; a producer build failure is a gap | `CSharpSourceTests` (2) |
| testing-facade.md | cognitive at most 20; at most seven parameters outside constructors | `test_cognitive_complexity_over_20_and_…` |
| coverage-tools-statics.md | JS: resolved edges between maintained files form cycles; third-party edges do not; an unresolved import does not pass and is named with its module | `JavaScriptModuleCycleTests` (2) |
| coverage-tools-statics.md | GateMetrics edges: each of type, method, property, field and event links namespaces; using directives do not; both ends must declare a type in the project | `NamespaceEdgeTests` (3) |
| coverage-tools-statics.md | statechart typecheck command; the seven unused-binding codes in an upstream file are listed, every other diagnostic is a finding; unattributable or diagnostic-less failure is a gap | `StatechartTypecheckTests` (3) |
| coverage-tools-statics.md | viewer typecheck: each `TSnnnn` line a finding; nonzero exit with none a gap | `ViewerTypecheckTests` (2) |
| coverage-tools-statics.md | viewer lint: `--no-inline-config`, every message (warnings too) a finding; exit 2 (even with messages) or no message a gap | `ViewerLintTests` (2) |
| coverage-tools-statics.md | ruff F rules (`--isolated`) and Vulture over every maintained source; tool failure or unreadable output a gap | `PythonDeadCodeTests` (2) |
| testing-measurements.md | the three recorded dynamic Vulture uses move to `semantic_uses` by exact (path, message) | `test_the_three_recorded_dynamic_uses_…` |
| coverage-tools-statics.md | two build passes, the second with analyzers on and an ErrorLog; a suppressed analyzer diagnostic on maintained source is `maintained-diagnostic-suppression`; notes are none; an incomplete analyzer pass is a gap | `CSharpAnalyzerTests` (2) |
| coverage-tools-statics.md, -measurement.md | `versions`: a matching toolchain exits 0 with Python evidence (declared pin and hash, CPython, observed patch, lock hash), .NET closure, node and SDK; each of a missing package, a pin other than 3.14.4, an inexact or unmet lock pin, a declared JS dependency the lock lacks, another node or SDK, a drifted NuGet closure fails the row on its own stack | `VersionsTests` (7) |
| testing-measurements.md | release proof: 120 results incl. the lane check, each once, passed, from the Release build; otherwise fail, with receipt | `ReleaseProofVerifyTests` (3) |

## Traps

Ported, tagged `trap:`:
- **statechart JavaScript**: generalising the upstream rule dropped the package's own JavaScript (old `test_gate_inventory.py`).
- **the committed animatic record**: a record whose lines name no checked-out script excludes nothing (old `test_gate_inventory.py`).
- **producer rejection**: one rejected project hid every other project's measurement (old `CSharpCollectorTests`).
- **declaring namespace**: a base-type reference was attributed to the wrong namespace (old `test_csharp_metrics.py`).

Dropped:
- the unreadable-record edge row (no spec promise);
- the old analyzer rows that built real projects (now stand-in SARIF);
- `test_associations` (the collector no longer exists).

## Not run here (held)

| Collector | Why | Owner |
|---|---|---|
| `python-source` (complexipy, radon) | needs the static-gate venv from `requirements.lock` | DYD-3389 |
| `javascript-source`, `typescript-source` (ESLint walker), `javascript-unused-exports`, `typescript-unused-exports` (knip), `clones` (jscpd and its eligibility proof), the JavaScript pins in `versions` | need the pnpm install; a stand-in would encode the code's reading of the real report rather than the spec | DYD-3390 |
| `release_proof.py run` | builds and runs the real Release suite | out of scope by DYD-3329's hermetic limit |
| Provisioning steps themselves (venv, pnpm, tool restore) | each is an install | held for Balázs |
| Windows branches (`Scripts/python.exe`, Windows tar) | 16 Dec ruling | none |

Each `versions` row names the JavaScript gap rather than provisioning it.

## Findings

1. **Bug [DYD-3477](https://linear.app/bodnar-balazs/issue/DYD-3477):** testing-facade.md requires the
   producer's test for the derived-copy exclusion. The code checks only runner and producer, and the test
   was deleted in DYD-1199. The rows hold the producer's test present, and no row pins its absence.
2. The observed Python patch is recorded apart from the declared one. This host runs 3.14.4, so the two
   cannot differ here. The row asserts the observed patch against the running interpreter, and plant V12
   drops it.
3. `coverage-tools-statics.md` lists dependency-cruiser's "unresolved imports" beside cycles. The collector
   reports them as a gap, not a finding. The row asserts only "named, not passed", which both readings meet.
4. A check the spec does not name: a repeated release-proof result is caught four ways. A subcase swaps
   one case for a repeat, so only the identity check sees it (plant R09). Plant R04 deduplicated the
   results while reading. It was dropped because it cannot go red: the length and identity checks still see
   the gap it leaves.

## Hermeticity

Every case gets its own scratch folder from `platform_fixtures.Scratch`. Setup refuses a temp folder that is
the filesystem root, or one that holds the path separator. Each child gets an environment built from nothing:
- the runner's PATH behind the case's stand-in folder;
- a scratch HOME and TMPDIR, and `LANG=C.UTF-8`;
- an empty global git config, with the system config off.

Children run with `-E -s`, and stand-ins with `-I`. Collector output and command logs go to the scratch
folder. `dotnet`, `node`, `pnpm` and the static-gate interpreter are stand-ins written per case, except in
`test_gates_namespace_edges.py`. That file reuses DYD-3403's `gatemetrics_fixtures`, read-only: the producer
builds into a private artifacts folder from the runner's NuGet cache, with an empty source; each fixture has a
cleared NuGet config and empty Directory.Build files.

Rows that read live repository files, read-only:
- the animatic PROVENANCE and its scripts (copied into scratch);
- `release-proofs.json`.

No row runs the full suite, downloads anything, takes the gate lock or creates a container network.

**Windows.** 24 rows skip off POSIX under `gates_fixtures.SHELL_STAND_INS`, part 4's
`skipUnless(os.name == 'posix')` (16 Dec ruling): the ones that start a `/bin/sh` stand-in.
- The classes `CSharpSourceTests`, `JavaScriptModuleCycleTests`, `PythonDeadCodeTests`, `CSharpAnalyzerTests`,
  `ProjectEvaluationTests`, `StatechartTypecheckTests`, `ViewerTypecheckTests` and `ViewerLintTests`.
- The type-only-cycle row, and the node/SDK pin row.
- Windows CI on `3873b3015` failed 21 of these methods (26 tracebacks). The other 3 start a stand-in too, and
  passed only because a tool that never starts yields the same gap.
- Every other row runs on Windows. Those `VersionsTests` rows pass there against the runner's real node
  and SDK, which match the pins. The namespace rows keep `PRODUCER_ROWS`.

## Plants

The driver is kept outside the repository, at `/tmp/dyd3380-plants/plants.py`. Each plant goes into a fresh
copy of `DynaDocs.Tests/coverage`, the animatic skill, `Directory.Build.props`, `stylecop.json` and `lint/`.
The driver then runs each named test alone, and every run must fail. Run 2, on the final tests, has every
plant RED with an assertion or the KeyError the change causes. Code is shortened.

| ID | File | Break | Red rows |
|---|---|---|---|
| I01 | gate_inventory | upstream match ignores the bytes | changed animatic, statechart upstream |
| I02 | gate_inventory | origin path loses the upstream prefix | animatic byte-identical, statechart upstream |
| I03 | gate_inventory | reason `vendored` | animatic byte-identical, committed record |
| I04 | gate_inventory | record keys lose `scripts/` | committed record |
| I05 | gate_inventory | TypeScript root `viewer/` | viewer outside src |
| I06, I07 | gate_inventory | statechart upstream never matched; origin drops `upstream` | statechart upstream |
| I08 | gate_inventory | `.mjs` treated as statechart TypeScript | statechart JavaScript |
| I09 | gate_inventory | every TypeScript path is the viewer's | split |
| I10, I11 | gate_inventory | no byte compare; producer not required | derived refused |
| I12 | gate_inventory | derived copy never recognised | derived excluded, derived refused |
| I13, I16, P04 | gate_inventory, gate_collect | role always target; assembly is its name; test role dropped | evaluation |
| I14 | gate_inventory | uncompiled C# is a target | uncompiled file |
| I15, P01, P02 | gate_inventory, gate_collect | no test-SDK check; restore failure ignored; repeats ignored | evaluation gaps (P01 also no project) |
| P03 | gate_collect | no "No evaluated C# projects" | no project |
| C01 | gate_inventory | self-edge dropped | SCC |
| C02 | gate_inventory | component truncated to two | SCC, long |
| C03 | gate_inventory | component walk bounded at 100 | long |
| C04 | gate_inventory | every component a cycle | acyclic |
| D01, D02, D03 | gate_collect | one dynamic call; one edge per file; no module cycles | dynamic; acyclic; SCC, long |
| S01, S08 | gate_collect | edges not pooled; no namespace-cycle finding | pooled |
| S02-S05 | gate_collect | limits 21 and 8; `>=`; constructors judged | limits |
| S06 | gate_collect | first rejection returns | producer rejects |
| S07 | gate_collect | build failure ignored | producer build |
| J01-J03 | gate_collect | third-party edges kept; unresolved ignored; no cycles | JS cycles, unresolved |
| N01 | NamespaceDependencies.cs | using directives counted | using |
| N02, N03, N08, N04, N05 | NamespaceDependencies.cs | drops event, field, property, method, type symbols respectively | qualified |
| N06 | NamespaceDependencies.cs | both-ends-declared filter dropped | framework |
| N07 | NamespaceDependencies.cs | enclosing namespace taken from its container | base type |
| T01-T06 | gate_collect | no `--pretty false`; upstream errors unjudged; TS6205 dropped; unused codes unjudged everywhere; accounting off; exit ignored | statechart command, listed, gap |
| T07, T08 | gate_collect | no `viewer/` prefix; nonzero exit passes | viewer typecheck |
| T09, T10 | gate_collect | no `--no-inline-config`; warnings dropped | lint messages |
| T11, T12 | gate_collect | no-message guard off; exit 2 accepted | lint gaps |
| TS1, TS2 | gate_collect | no `--ts-pre-compilation-deps`; type-only edges dropped | TypeScript split and cycle |
| I17 | gate_inventory | runner not required | derived refused |
| P05, P06 | gate_collect | PackageReference or TargetPath not evaluated | evaluation |
| A06, A07 | gate_collect | second pass without RunAnalyzers, or without RunAnalyzersDuringBuild | suppression |
| X01, X02, X08 | gate_collect | no `--isolated`; Vulture over one file; ruff findings dropped | dead-code run |
| X03-X05 | gate_collect | ruff exit 2, Vulture exit 1, unreadable output accepted | dead-code gaps |
| X06, X07 | gate_collect | no correction; correction by message alone | semantic uses |
| A01, A02 | gate_diagnostics | suppression not reported; notes judged | suppression |
| A03-A05 | gate_collect | prepare failure, missing SARIF, failed build without diagnostics ignored | analyzer gaps |
| V01, V02 | gate_versions | node pin v26.12.0; version not compared | toolchain, pin |
| V03 | gate_versions | PackageNotFoundError escapes | caller |
| V04-V06 | gate_versions | any 3.14 patch; `>=` pins; installed version unchecked | Python pin |
| V07 | gate_versions | closure unchecked | closure |
| V08 | gate_versions | package versions dropped | toolchain |
| V09-V12 | gate_versions | pin hash, implementation, lock hash or observed patch dropped | toolchain |
| V13 | gate_versions | JS declaration-lock disagreement ignored | JS dependency |
| V14 | gate_versions | .NET closure not recorded | .NET and runtimes |
| R01-R03, R05, R06, R09 | release_proof | failures pass; counts, assembly, identity unchecked; no TRX passes; verdict always pass | evidence fails |
| R07 | release_proof | always exit 1 | complete lane |
| R08 | release-proofs.json | first proof 12 cases | 120 |

## Counts and times

| | Files | Rows | Run time |
|---|---|---|---|
| Before (base `1fed74fae`) | 1 | 6 | 0.010 s |
| Round 0 (`214e30f55`) | 7, plus 1 fixture | 47 | about 19 s, the GateMetrics producer build included |
| Round 1 | 7, plus 1 fixture | 49 | about 27 s, the GateMetrics producer build included |

Runner: the facade's Python test row, `gap_check.py test --stack python`. `run_tests.py` runs only
`dotnet test`, and this part changes no C#, so it was not the runner for these rows. All commands ran under
`systemd-run --user --scope -p MemoryMax=8G -p MemorySwapMax=0`.

The whole Python row ran 273 tests in 79 s in round 0, and 275 in 97 s in round 1 after the merge. Each time
it exited 1 on the same 9 tests (7 failures, 2 errors), all in
`test_coverage_metric.py` and `test_c8_campaign_dumps.py`, on `No module named 'coverage'` and the missing
c8 (DYD-3389, DYD-3390). The same 9 fail at the base `1fed74fae`, so they are inherited. Every row of this
part passes.

## Refusals

The host refused the removal of the base worktree used for that comparison (`git worktree remove
/tmp/dyd3380-base`, a deletion). It was not retried. The detached worktree remains at `/tmp/dyd3380-base`
for its owner to archive.

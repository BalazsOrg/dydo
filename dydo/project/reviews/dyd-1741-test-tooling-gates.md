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
4. **Red check.** 86 plants over 94 plant-test runs, all red on the final tests. Every test goes red. See Plants.

## Behaviours and where they are tested

| Spec source | Behaviour | Rows |
|---|---|---|
| testing-measurements.md | a byte-identical animatic script is `vendored-upstream`, origin = record, commit, upstream path, blob; changed or unlisted, it is measured | `VendoredUpstreamTests` (2) |
| testing-measurements.md | viewer TypeScript outside `viewer/src` is `typescript-outside-viewer-src` | `TypeScriptScopeTests` (1) |
| testing-measurements.md | byte-identical statechart TypeScript is excluded with its upstream origin; changed, measured | `TypeScriptScopeTests` (1) |
| coverage-tools-statics.md | the `viewer`/`statechart` TypeScript split | `test_each_typescript_row_judges_only_its_own_half_of_the_inventory` |
| testing-facade.md | the derived copy is excluded only with runner, producer and matching bytes; refused otherwise, as a gap | `DerivedCopyTests` (2) |
| coverage-tools-statics.md | `projects`: Compile, PackageReference, IsTestProject, TargetPath; roles from the compiling project; failed restore, repeated Compile, test SDK without the role, no project, an uncompiled C# file are gaps | `ProjectEvaluationTests` (4) |
| coverage-tools-statics.md | `dependency_cycles`: each SCC of more than one member and each self-edge is one finding with sorted members; no depth bound; acyclic passes | `PythonModuleCycleTests` (3) |
| coverage-tools-statics.md | a dynamic import is a gap, not a finding | `test_a_dynamic_import_is_a_gap_not_a_finding` |
| coverage-tools-statics.md | dotnet edges pooled across projects; a producer build failure is a gap | `CSharpSourceTests` (2) |
| testing-facade.md | cognitive at most 20; at most seven parameters outside constructors | `test_cognitive_complexity_over_20_and_…` |
| coverage-tools-statics.md | JS: resolved edges between maintained files form cycles; third-party edges do not; unresolved imports are named | `JavaScriptModuleCycleTests` (2) |
| coverage-tools-statics.md | GateMetrics edges: each of type, method, property, field and event links namespaces; using directives do not; both ends must declare a type in the project | `NamespaceEdgeTests` (3) |
| coverage-tools-statics.md | statechart typecheck command; the seven unused-binding codes in an upstream file are listed, every other diagnostic is a finding; unattributable or diagnostic-less failure is a gap | `StatechartTypecheckTests` (3) |
| coverage-tools-statics.md | viewer typecheck: each `TSnnnn` line a finding; nonzero exit with none a gap | `ViewerTypecheckTests` (2) |
| coverage-tools-statics.md | viewer lint: `--no-inline-config`, every message (warnings too) a finding; exit 2 or no message a gap | `ViewerLintTests` (2) |
| coverage-tools-statics.md | ruff F rules (`--isolated`) and Vulture over every maintained source; tool failure or unreadable output a gap | `PythonDeadCodeTests` (2) |
| testing-measurements.md | the three recorded dynamic Vulture uses move to `semantic_uses` by exact (path, message) | `test_the_three_recorded_dynamic_uses_…` |
| coverage-tools-statics.md | a suppressed analyzer diagnostic on maintained source is `maintained-diagnostic-suppression`; notes are none; an incomplete analyzer pass is a gap | `CSharpAnalyzerTests` (2) |
| coverage-tools-statics.md, -provisioning.md | `versions`: Python and .NET pins, node v26.13.0, SDK 10.0.303, declared 3.14.4; a caller without the locked packages fails the row with exit 2 | `VersionsTests` (5) |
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
   was deleted in DYD-1199. No row pins the disputed condition.
2. The observed Python patch is recorded apart from the declared one. This host runs 3.14.4, so no plant can
   make the two differ. The row asserts both, and its tag claims only the declared runtime.
3. `coverage-tools-statics.md` lists dependency-cruiser's "unresolved imports" beside cycles. The collector
   reports them as a gap, not a finding. The row asserts "named, not passed", which both readings meet.
4. Checks the spec does not name. Some behaviours have more than one guard:
   - the lint's exit 2 also hits the no-message guard (plant T12 breaks both);
   - a repeated release-proof result is caught four ways. A subcase now swaps one case for a repeat, so
     only the identity check sees it (plant R09). Plant R04 deduplicated the results while reading. It was
     dropped because it cannot go red: the length and identity checks still see the gap it leaves.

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
| N02-N05 | NamespaceDependencies.cs | event, field, property, method or type symbols dropped | qualified |
| N06 | NamespaceDependencies.cs | both-ends-declared filter dropped | framework |
| N07 | NamespaceDependencies.cs | enclosing namespace taken from its container | base type |
| T01-T06 | gate_collect | no `--pretty false`; upstream errors unjudged; TS6205 dropped; unused codes unjudged everywhere; accounting off; exit ignored | statechart command, listed, gap |
| T07, T08 | gate_collect | no `viewer/` prefix; nonzero exit passes | viewer typecheck |
| T09, T10 | gate_collect | no `--no-inline-config`; warnings dropped | lint messages |
| T11, T12 | gate_collect | no-message guard off; exit 2 accepted by both guards | lint gaps |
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
| R01-R03, R05, R06, R09 | release_proof | failures pass; counts, assembly, identity unchecked; no TRX passes; verdict always pass | evidence fails |
| R07 | release_proof | always exit 1 | complete lane |
| R08 | release-proofs.json | first proof 12 cases | 120 |

## Counts and times

| | Files | Rows | Run time |
|---|---|---|---|
| Before (base `1fed74fae`) | 1 | 6 | - |
| After | 7, plus 1 fixture | 49 | about 19 s, the GateMetrics producer build included |

Runner: the facade's Python test row, `gap_check.py test --stack python`. `run_tests.py` runs only
`dotnet test`, and this part changes no C#, so it was not the runner for these rows. All commands ran under
`systemd-run --user --scope -p MemoryMax=8G -p MemorySwapMax=0`.

The whole Python row ran 273 tests in 79 s. It exited 1 on 9 tests (7 failures, 2 errors), all in
`test_coverage_metric.py` and `test_c8_campaign_dumps.py`, on `No module named 'coverage'` and the missing
c8 (DYD-3389, DYD-3390). The same 9 fail at the base `1fed74fae`, so they are inherited. Every row of this
part passes.

## Refusals

The host refused the removal of the base worktree used for that comparison (`git worktree remove
/tmp/dyd3380-base`, a deletion). It was not retried. The detached worktree remains at `/tmp/dyd3380-base`
for its owner to archive.

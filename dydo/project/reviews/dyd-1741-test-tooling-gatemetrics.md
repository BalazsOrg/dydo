---
area: project
type: reference
---

# DYD-3403 - The GateMetrics producer tests, rebuilt from the spec

[DYD-3403](https://linear.app/bodnar-balazs/issue/DYD-3403), part 3c of
[DYD-3329](https://linear.app/bodnar-balazs/issue/DYD-3329) under
[DYD-1741](https://linear.app/bodnar-balazs/issue/DYD-1741), on base `f0ba2c460`
(`origin/feature/dydo-4-0-0`). It copies the method in [DYD-1734's record](./dyd-1734-guard-hook-rebuild.md).
This record is the author's; it claims no independent review. The plant table is in
[the companion record](./dyd-1741-test-tooling-gatemetrics-plants.md).

## What ran

1. **No wipe.** The area had no current tests. The trap pass read `test_csharp_metrics.py` from before its
   deletion in `6225915e4` (DYD-1199).
2. **Install check.** The producer and every fixture restore from the existing locks and the local NuGet
   cache: `Microsoft.NET.Test.Sdk` 18.0.1 is there for the package fixture. Every restore names an empty
   folder as its only source, so a missing package fails instead of downloading. No new package is involved.
3. **Boundary cases.** Three test files drive the built producer at its command line, with two helpers
   (`gatemetrics_fixtures.py`, `gatemetrics_sources.py`) under `DynaDocs.Tests/coverage/tests/`:
   - `--syntax` takes C# on stdin and returns each member's policy CC and cognitive complexity.
   - `--project` returns a compiled fixture project's source facts and origins.
   - `--assembly` returns the fixture's emitted methods, points, documents and identity facts.

   The producer builds once per test process from the repository's sources into a private artifacts
   folder, never touching `metrics/bin` or `metrics/obj`. One fixture project carries every compiled case and
   also builds once.
4. **Tags.** Each method's docstring carries one `Job:`, true of every row.
5. **Red check.** 50 plants in the producer's C# on `c011d5f14`, all red; every one of the 20 methods is named
   by at least one. An earlier run of the first 49, on `59a02ad87` before the catch-clause row and its plant
   K18 existed, was also all red.

## Behaviours and where they are tested

| Spec source | Behaviour | Method |
|---|---|---|
| coverage-tools-measurement.md, Roslyn policy CC | 1 plus one per listed node kind, each of the 17 kinds planted on its own | `test_each_listed_node_kind_adds_one` |
| same | a construct the list omits (catch, its when filter, finally) adds nothing | `test_a_construct_the_list_omits_adds_nothing` |
| same | the count never enters a nested callable; local functions and lambdas are measured on their own | `test_a_nested_callable_is_measured_on_its_own_control_flow` |
| same | accessors, expression-bodied properties and indexers are each measured | `test_accessors_and_expression_bodied_members_are_each_measured` |
| same | top-level statements are one `Program::<Main>$` member | `test_top_level_statements_are_one_synthetic_main_member` |
| coverage-tools-measurement.md, origins | maintained, generated and package documents, each with its identity, by origin and never by name or folder prefix | `test_each_document_is_classified_by_its_origin_with_its_identity`, `test_only_maintained_documents_are_measured_sources` |
| same | anything else exits 2 ending `outside inventory root: <exact URL>` | `test_a_document_of_no_known_origin_exits_2_naming_its_url` |
| coverage-tools-measurement.md, the C# campaign | the identity facts: assembly and PDB SHA-256, root-relative path, unique tokens | `test_the_assembly_facts_name_the_exact_assembly_and_pdb` |

## Traps

Ported from the old `test_csharp_metrics.py` as rows tagged `trap:`:
- cognitive complexity follows SonarAnalyzer's rules (recursion, switch, boolean runs, nesting);
- overloads and same-named types keep distinct identities and parameter counts;
- malformed source and unknown modes exit 2 with no facts;
- an assembly without its portable PDB exits 2;
- a producer missing its C# workspace services exits 2 rather than falling back;
- field initializers are owned once by each constructor that runs them;
- a record's base arguments are a constructor clause;
- an auto accessor is structural, an explicit one is not;
- nested generic, dynamic and conversion-operator keys equal the emitted keys;
- an async method names its kickoff, and side-by-side lambdas keep their own points.

## Out of area

| Old rows | Goes to |
|---|---|
| `GateMetricsSetupTests` (the prebuilt-DLL switch in `csharp_coverage.py`) | 3a, DYD-3378 |
| The namespace-edge rows (`namespace_edges` and cycles) | part 5, DYD-3380 (the static collectors) |
| `CSharpCollectorTests` (`gate_collect`'s C# collectors over a throwaway repository) | part 5, DYD-3380 |

## Hermeticity

Every dotnet child gets an environment built from nothing but three runner inputs: `PATH`, `DOTNET_ROOT`
and the NuGet package folder (`NUGET_PACKAGES`, or the user's default). The rest is set:
- a scratch `HOME`, `DOTNET_CLI_HOME` and `TMPDIR`;
- no telemetry, no first-run, no reused build nodes, no MSBuild server and no shared compilation;
- every restore's only source is an empty folder.

Each fixture root carries empty `Directory.Build.props` and `Directory.Build.targets` files and a
`NuGet.Config` that clears every source, so nothing above the temp folder reaches its build.

A temp folder whose path holds whitespace or a quote is refused at setup, naming it. The C# compiler's
response file in the build's temp folder breaks on those (`CS2011`), as DYD-1734's record found for a quote.

**Hostile run** on the working tree committed as `59a02ad87`, with its 19 rows; the catch-clause row came
later, at `c011d5f14`, and was not part of it. The driver is kept out of the repository; its folder is
`/var/tmp/dyd3403-hostile`. The test process ran with:
- hostile `HOME` and `XDG_CONFIG_HOME`, holding git configs with marker hooks;
- `GIT_DIR`, `GIT_WORK_TREE` and `GIT_INDEX_FILE`, `BASH_ENV`, `ENV`, proxies;
- `MSBuildExtensionsPath` set to a hostile folder;
- a `Directory.Build.props` above the temp folder whose target fails every build;
- a `NuGet.Config` there naming an unreachable feed;
- `TMPDIR` set to `weird-tmp-é`.

The area passed 19 of 19, and a SHA-256 listing of the hostile folder before and after differed in nothing.

**Control**, on the same working tree. With the fixture roots' blocking build files planted off, the same run
failed 11 rows.

**Refusal**, on the same working tree. With `TMPDIR` set to `we"ird tmp é`, every row failed at setup with the
refusal message, and the hostile folder was unchanged. A clean `TMPDIR` is left empty after a run.

## Refusals

Two stops, both on the shell edit that pointed these records at the final plant run:
1. A `for` loop over the three record files was stopped as variable expansion. The prescribed route, literal
   paths, was run once.
2. That run was stopped as command substitution: its `sed` expressions held backtick-quoted commit IDs.

The step stopped there, and the records were committed describing the 49-plant run. The Chief's 17 Dec
correction of the refusal rule released this edit. It was then made with the guarded file editor, once per
record, from the receipts of the 50-plant run in `/tmp/dyd3403/results-r3`. Nothing was rerun.

## Counts and times

| | Files | Rows | Run time |
|---|---|---|---|
| Before (base `f0ba2c460`) | none | 0 | - |
| Deleted earlier, read for traps (`6225915e4^`) | 1 | 35, of which 9 are out of area | not run |
| New at `c011d5f14` | 3, plus 2 helpers | 20 | 9 to 15 s, the producer and fixture builds included |

Runner: `python3.14 -m unittest discover -s DynaDocs.Tests/coverage/tests -p 'test_gatemetrics_*.py'` under
`systemd-run --user --scope -p MemoryMax=8G -p MemorySwapMax=0`.

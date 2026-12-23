---
area: project
type: reference
---

# DYD-3403 - The GateMetrics producer tests, rebuilt from the spec

[DYD-3403](https://linear.app/bodnar-balazs/issue/DYD-3403), part 3c of
[DYD-3329](https://linear.app/bodnar-balazs/issue/DYD-3329) under
[DYD-1741](https://linear.app/bodnar-balazs/issue/DYD-1741), on base `f0ba2c460`, merged up to `e32ce33b1`
(`origin/feature/dydo-4-0-0`). It copies the method in [DYD-1734's record](./dyd-1734-guard-hook-rebuild.md).
This record is the author's; it claims no independent review. The plant table is in
[the companion record](./dyd-1741-test-tooling-gatemetrics-plants.md).

## What ran

1. **No wipe.** The area had no current tests. The trap pass read `test_csharp_metrics.py` from before its
   deletion in `6225915e4` (DYD-1199).
2. **Install check.** The producer restores its locked packages from the runner's NuGet cache, with an empty
   folder as its only source, so it never downloads. Fixture projects need no outside package:
   - their one package is a fixture package the fixtures pack into a scratch feed and restore into a scratch
     packages folder;
   - they target the running SDK's own framework, so no reference pack is fetched.

   No new package is involved.
3. **Boundary cases.** Four test files drive the built producer at its command line, with three helpers
   (`gatemetrics_fixtures.py`, `gatemetrics_sources.py`, `pe_metadata.py`) under `DynaDocs.Tests/coverage/tests/`:
   - `--syntax` takes C# on stdin and returns each member's policy CC and cognitive complexity.
   - `--project` returns a compiled fixture project's source facts and origins.
   - `--assembly` returns the fixture's emitted methods, points, documents and identity facts.

   The producer builds once per test process from the repository's sources into a private artifacts folder,
   never touching `metrics/bin` or `metrics/obj`. Each fixture project builds once.
4. **Tags.** Each method's docstring carries one `Job:`, true of every row.
5. **Red check.** 68 plants on `3052de341`, all red; every one of the 29 methods is named by at least one.

## Round 2

[DYD-3435](https://linear.app/bodnar-balazs/issue/DYD-3435) failed `95537456` with one blocker and one should.
The fix is `742bf67f9`:
1. **The blocker: an ancestor's response file reached fixture builds.** MSBuild reads `Directory.Build.rsp`
   from the project folder upwards, and the fixture roots did not stop it. Every producer and fixture restore
   and build now passes `-noAutoResponse`. The reviewer's counterexample is now a row: an ancestor
   `Directory.Build.rsp` redirects `OutputPath` and the binary log to a sentinel, and the sentinel stays
   empty after the restore and after the build. It is planted twice: F02 drops the switch everywhere, F03
   from builds only.
2. **The should: a skip hid which rows it covered.** The module-level `setUpModule` skips are now class
   decorators, so each skipped row is reported by name.

The merge `f196c62a7` brings in `e32ce33b1`. The `_reviews.md` conflict keeps every entry.

**The hosted failures at `9553745`.** Two steps failed in the Linux `python-tests` job:
- **Full Python suite.** That job restores no NuGet packages. The producer's offline locked restore failed
  with `NU1101` for every locked package (the Microsoft.CodeAnalysis packages, Mono.Cecil,
  NETStandard.Library, Roslynator.Analyzers, SonarAnalyzer.CSharp, StyleCop.Analyzers), and every producer
  row errored. `3052de341` skips the producer rows when a locked package is missing from the
  runner's cache, and the reason names the package. With an empty `NUGET_PACKAGES` the area reports 29
  skipped, naming Microsoft.CodeAnalysis.CSharp 5.9.0. Hosted CI runs these rows only if that job provides
  the packages, which is a workflow change outside this ticket.
- **Canonical Python static gate.** The log names no finding. The likely cause is the four `setUpModule`
  functions, which nothing calls by name: the vulture stand-in flagged them at `9553745` and finds nothing
  now. This is unconfirmed, because the static gate cannot run locally (see Refusals).

## Round 1

[DYD-3425](https://linear.app/bodnar-balazs/issue/DYD-3425) failed `0d413b58` with six blockers. The fix
`747923e5f` closes them, each with plants:
1. **Identity facts are checked against the assembly itself.** `pe_metadata` reads the module MVID and the
   MethodDef table with the standard library alone. Every token must be a MethodDef row whose name matches. The
   signatures and the expression-body and side-by-side lambda spans come from the sources (A04-A07).
2. **The legacy `--assembly` and full `--shadow` invocations run on the real assembly** (N14, N15).
3. **Nested callables keep their own identities and Sonar cognitive complexity** (N16, N17). A multi-statement
   top level is one member spanning its statements (N18, N19).
4. **Each initializer is owned exactly by the two non-delegating constructors.** Each constructor's score and
   fragments are pinned (I09, I10).
5. **Origin ignores disk existence and finds an `obj` segment anywhere**, and a lookalike package layout
   outside the locked package folders exits 2 (O09-O11).
6. **Each fixture root shadows `Directory.Packages.props`.** A containment row puts an ancestor that redirects
   `OutputPath` to a sentinel above a fixture; the build and the workspace evaluation stay inside (F01).

DYD-3427, a should (the external path XML-escaped), is folded in. DYD-3426, the record refresh, was done
before this round.

**The hosted failures at `24cb4ba`.** Two causes, closed by `600bd82d1`:
- **Linux.** The static gate passed; the suite failed. The runner's NuGet cache lacked
  `Microsoft.NET.Test.Sdk`, and fixture restores are offline. The fixture package and the SDK's own
  framework now make fixture builds independent of any cache.
- **Windows.** NuGet failed under the scrubbed environment (`Value cannot be null. (Parameter 'path1')`). The
  producer rows skip on Windows by name (16 Dec ruling).

A failed fixture setup is now raised again for later rows, instead of cascading as `File exists`.

## Behaviours and where they are tested

| Spec source | Behaviour | Method |
|---|---|---|
| coverage-tools-measurement.md, Roslyn policy CC | 1 plus one per listed node kind, each of the 17 kinds planted on its own | `test_each_listed_node_kind_adds_one` |
| same | a construct the list omits (catch, its when filter, finally) adds nothing | `test_a_construct_the_list_omits_adds_nothing` |
| same | the count never enters a nested callable | `test_a_nested_callable_is_measured_on_its_own_control_flow` |
| same | accessors, expression-bodied properties and indexers are each measured | `test_accessors_and_expression_bodied_members_are_each_measured` |
| same | top-level statements, one or several, are one `Program::<Main>$` member | `test_top_level_statements_are_one_synthetic_main_member` |
| coverage-tools-measurement.md, origins | maintained, generated and package documents, each with its identity, by origin and never by name or folder prefix | `test_each_document_is_classified_by_its_origin_with_its_identity`, `test_only_maintained_documents_are_measured_sources` |
| same | never by on-disk existence; an obj segment anywhere | `test_origin_ignores_disk_existence_and_finds_an_obj_segment_anywhere` |
| same | anything else exits 2 ending `outside inventory root: <exact URL>`, a package layout outside the locked folders included | `test_a_document_of_no_known_origin_exits_2_naming_its_url`, `test_a_package_layout_outside_the_locked_package_folders_is_no_package` |
| coverage-tools-measurement.md, the C# campaign | assembly and PDB SHA-256 and path; MVID and MethodDef tokens; signatures; point spans | `test_the_assembly_facts_name_the_exact_assembly_and_pdb`, `IdentityTests` (3) |
| DYD-1781's write boundary | an ancestor's central package file cannot move a fixture's output | `test_an_ancestors_central_package_file_cannot_move_a_fixtures_output` |
| same | an ancestor's response file cannot move a fixture's restore or build | `test_an_ancestors_response_file_cannot_move_a_fixtures_restore_or_build` |

## Traps

Ported from the old `test_csharp_metrics.py` as rows tagged `trap:`:
- cognitive complexity follows SonarAnalyzer's rules, nested callables included;
- overloads and same-named types keep distinct identities and parameter counts;
- malformed source and unknown modes exit 2 with no facts;
- the legacy `--assembly` and full `--shadow` invocations exit 2 against a real assembly;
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

Every dotnet child gets an environment built from nothing but the runner's `PATH` and `DOTNET_ROOT`. The rest is set:
- a scratch `HOME`, `DOTNET_CLI_HOME` and `TMPDIR`;
- no telemetry, no first-run, no reused build nodes, no MSBuild server and no shared compilation;
- for the producer, the runner's NuGet package folder, read only, with an empty folder as the only source;
- for fixtures, a scratch packages folder and a scratch feed.

Each fixture root carries empty `Directory.Build.props`, `Directory.Build.targets` and `Directory.Packages.props`
files and a `NuGet.Config` that clears every source. Every restore and build passes `-noAutoResponse`, so no
`Directory.Build.rsp` is read. Nothing above the temp folder reaches a build.

The producer rows skip, naming the package, when the runner's NuGet cache lacks one of the producer's locked
packages, and on Windows.

A temp folder whose path holds whitespace or a quote is refused at setup, naming it. The C# compiler's
response file in the build's temp folder breaks on those (`CS2011`), as DYD-1734's record found for a quote.

**Hostile run** on `3052de341`, with its 29 rows. The driver is kept out of the repository; its folder is
`/var/tmp/dyd3403-hostile-r4`. The test process ran with:
- hostile `HOME` and `XDG_CONFIG_HOME`, holding git configs with marker hooks;
- `GIT_DIR`, `GIT_WORK_TREE` and `GIT_INDEX_FILE`, `BASH_ENV`, `ENV`, proxies;
- `MSBuildExtensionsPath` set to a hostile folder;
- a `Directory.Build.props` above the temp folder whose target fails every build;
- a `NuGet.Config` there naming an unreachable feed;
- `TMPDIR` set to `weird-tmp-é`.

The area passed 29 of 29 in 22.5 s, and a SHA-256 listing of the hostile folder before and after differed in
nothing.

**Control**, on `3052de341`, folder `/var/tmp/dyd3403-control-r4`. With the fixture roots' blocking build
files planted off, the same run failed 19 rows (errors=19); the bytes were restored.

Round 1's hostile run on `600bd82d1` passed 28 of 28, and its control failed 18. Round 0's, on the 19-row
working tree committed as `59a02ad87`, passed 19 of 19, and its control failed 11. With `TMPDIR` set to
`we"ird tmp é`, every row failed at setup with the refusal message, and a clean `TMPDIR` was left empty after
a run.

## Refusals

1. **Round 0.** A shell edit pointing these records at the 50-plant run was stopped twice on its form. The
   Chief's 17 Dec correction released it, and it was made with the file editor.
2. **Round 1.** Provisioning the pinned static toolchain as the repository documents was stopped as an install
   needing the user's permission: `python3.14 -m venv .static-gates/python`, then installing
   `requirements.lock` with the venv's pip. The step stopped. The static gate has not been run locally since;
   rounds 1 and 2 were checked with AST stand-ins for unused imports and names, unread arguments, the
   7-parameter limit and nested ternaries.
3. **Round 2.** No new refusal.

## Counts and times

| | Files | Rows | Run time |
|---|---|---|---|
| Before (base `f0ba2c460`) | none | 0 | - |
| Deleted earlier, read for traps (`6225915e4^`) | 1 | 35, of which 9 are out of area | not run |
| Round 0 at `c011d5f14` | 3, plus 2 helpers | 20 | 9 to 15 s |
| Round 1 at `600bd82d1` | 4, plus 3 helpers | 28 | 21 to 26 s, the producer and fixture builds included |
| Round 2 at `3052de341` | 4, plus 3 helpers | 29 | 22.5 to 24.0 s, the producer and fixture builds included |

Runner: `python3.14 -m unittest discover -s DynaDocs.Tests/coverage/tests -p 'test_gatemetrics_*.py'` under
`systemd-run --user --scope -p MemoryMax=8G -p MemorySwapMax=0`.

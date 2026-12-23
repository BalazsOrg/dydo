---
area: project
type: reference
---

# DYD-3378 - The C# campaign, dotnet row and held-directory tests, rebuilt from the spec

[DYD-3378](https://linear.app/bodnar-balazs/issue/DYD-3378), part 3a of
[DYD-3329](https://linear.app/bodnar-balazs/issue/DYD-3329), one area of
[DYD-1741](https://linear.app/bodnar-balazs/issue/DYD-1741). The base was
`46f490ded5814d9ebedc41f8d8e53db3edefbec6`. The branch merged `f0ba2c460` (`eea577f95`), then
`ae39b3ccc` (`8ec723e8b`). It copies the method in
[DYD-1734's record](./dyd-1734-guard-hook-rebuild.md). This record is the author's; it claims no
independent review. The wipe is `68fa2529e`; the first rows were `b9db2b258`.
- Round 1, [DYD-3411](https://linear.app/bodnar-balazs/issue/DYD-3411), failed `eea577f95` with six
  blockers and two shoulds. The fix is `56cb33872`, then `adbf9d6c2`, which splits two of the fake's
  functions without changing its behaviour.
- Round 2, [DYD-3423](https://linear.app/bodnar-balazs/issue/DYD-3423), failed `085521dd8` with two
  blockers and one should. The fix is `4d851cc86`, then `e72a84ce9`, which splits three more of the
  fake's functions without changing its behaviour.
- After round 3's PASS: merge `4b9b338a9` (`f98d4d465`), static fix `24992232e`, and the split
  `437bd9e82` and `4c35bb3b5`.

The plant table is in
[the companion record](./dyd-1741-test-tooling-csharp-campaign-plants.md).

## Scope

Part 3 was split three ways on DYD-3378. This leaf owns `csharp_coverage.py`, the POSIX side of
`held_directory.py`, and `gate_adapter`'s dotnet collector with its row exits. The OpenCover join is
[DYD-3402](https://linear.app/bodnar-balazs/issue/DYD-3402), the GateMetrics producer
[DYD-3403](https://linear.app/bodnar-balazs/issue/DYD-3403), and toolchain provenance moved to
[DYD-3380](https://linear.app/bodnar-balazs/issue/DYD-3380). The old tests wiped are the ones the
test-to-owner map on [DYD-3377](https://linear.app/bodnar-balazs/issue/DYD-3377) gives part 3, plus the
dotnet row of the two per-stack `MeasurementCrashTests` loops.

## Spec → behaviour list

Sources:
- `coverage-tools-measurement.md`, "The C# campaign", and its "Portable-PDB document origins" rule
  that only maintained points create a denominator.
- The `dotnet` row and "Coverage is a metric, never a gate" in `coverage-tools-coverage.md`.
- The `notes` row of `coverage-tools-results.md`.
- The C# campaign paragraph of `coverage-tools-provisioning.md`.
- The denominator sentence of `testing-measurements.md`.
- DR 068 G1 as amended by DYD-2355.
- DYD-664's acceptance contract for the held directory, which no reference doc describes.

Expected values come from that text, never from the code. Two exceptions are ruled on the ticket
and cited below.

- **The campaign** (`tests/test_csharp_campaign.py`, 12 methods, 23 rows, and
  `tests/test_csharp_campaign_identity.py`, 13 methods, 30 rows). Each row runs
  `csharp_coverage.py --root --result-root --extra-json` as `run_tests.py` does: in a copy of the
  checkout (`tests/csharp_campaign_fixture.py`), with a copy of the fake `dotnet`
  (`tests/csharp_campaign_fake.py`) in a scratch folder that is alone on `PATH`. The fake stands in
  for the SDK's build and test, AltCover's prepare and runner, and the GateMetrics producer, over
  JSON stand-ins for assemblies and PDBs.
  - **The launcher:** its stub takes the interpreter and the fake's path as environment data, never
    as shell source. A temp path holding a quote and a command substitution still measures, and the
    substitution never runs. A stub that cannot run is exit 2, with no other `dotnet` reached; setup
    refuses such a stub, naming it.
  - **What the fake refuses:** anything the real tools would refuse. That covers:
    - a project that is not the fixture's own file;
    - a producer that is not the one the campaign built, at its exact path;
    - a producer call without `--assembly --root --project` naming the assembly's own project;
    - a runner without its subject;
    - a missing input directory.

    The fake escapes the XML it writes.
  - **Commands:** the three builds; the exact prepare and runner commands; and the subject's
    `dotnet test DynaDocs.sln -c Debug --no-build … -- RunConfiguration.TreatNoTestsAsError=true`.
  - **Measured:**
    - a maintained method's unvisited point is 0 of 1 under its source owner, and a visited one is
      1 of 1;
    - after instrumentation renumbers the token, the method is still 0 of 1 under the same owner;
    - the denominator mode joins the same zero-hit point with no suite.
  - **Flow:** a failed build is exit 2 before AltCover. Selected-test arguments are exit 2 before
    anything runs.
  - **Restored byte for byte:** every instrumented output is restored after the run, also when the
    run changed an instrumented PDB.
  - **Identity after instrumentation:** one method per input, each exit 2 before the suite runs:
    - the MVID;
    - the PDB bytes;
    - the document table;
    - a point;
    - the maintained source bytes;
    - two copies of one assembly that differ, which are refused before AltCover runs.

    A report module may name the original or its `__Saved` sibling, and nothing else.
  - **Template map:** each of these is exit 2 before the suite runs:
    - an unknown, renamed, duplicate or non-decimal token;
    - a wrong module hash;
    - a missing, ambiguous or unaccounted module;
    - a failed prepare, or one that wrote no template.

    A collected report that changes the map, or is missing, is exit 2.
  - **Restoration:**
    - a restored campaign reports the hash, PDB hash, MVID, document table, tokens, signatures and
      points it started with, and both published identities carry the fixture's maintained method
      by its known token, signature and point;
    - a changed source or staged assembly is exit 2 with no join;
    - so is an MVID, token, signature, document table or point that the producer alone reports
      differently.
  - **Verdict:**
    - a recorded failure is 1, whether the runner failed or passed;
    - a failed collection after a recorded pass, no record, or no collected report is 2;
    - a failure the suite could not record is 3;
    - none of them is joined;
    - the suite records its own exit.
- **The dotnet row** (`tests/test_dotnet_coverage_row.py`, 7 methods, 19 rows). Each row drives
  `gate_adapter.collected_coverage` for `dotnet` and publishes the report as the adapter does. The
  isolated campaign is faked at `run_coverage_command` (`FakeCampaign`). The fake checks it was asked
  for exactly `run_tests.py --assurance-output <new dir>` in the repository root, and it leaves the
  evidence a campaign leaves. Platform selection is `dotnet_platform`'s, part 4's
  ([DYD-3379](https://linear.app/bodnar-balazs/issue/DYD-3379)), and is held at Linux. The fake `scope`
  checks it receives the unpartitioned join for that platform.
  - **Exits:**
    - (runner, record) (0, 0) is 0, and only it publishes the join;
    - (1, 1) and (0, 1) are 1;
    - (1, 0), (1, none), (2, none) and (0, none) are 2;
    - (3, none) is 1;
    - a recorded failure stays exit 1 under unconfirmed cleanup.
  - **Exit 2 diagnosis:** `native campaign incomplete`, then one of:
    - `runner_cleanup_unconfirmed`, only for a complete, confirmed campaign whose subject status is
      not 2;
    - the recorded failure and its message;
    - an explicit "no diagnosis available", for the status-2 twin and for a missing manifest.
  - **A step that raises:** exit 2 with no finding after a passing suite, exit 1 after a failed one.
  - **Windows selection:** a skipped selected Windows test fails the row.
  - **Notes:** an absent target source or assembly is an `absent-from-campaign` note naming it,
    exit 0; a test project's sources never are.
- **The held directory** (`tests/test_held_directory.py`, 6 methods, 12 rows). Replacement is real:
  the path is renamed away and a link or a foreign directory put in its place.
  - A held directory receives its files and a copied tree, every level of it.
  - A tree copied after replacement lands, every level, in the held directory, and the run raises
    naming the path.
  - An existing output, as a directory or a link, is never adopted.
  - A replacement between creation and holding gets no write: a link, a link to an empty
    directory, or a foreign directory.
  - A replacement while held keeps its writes and fails naming the path.
  - A leaf is created exclusively and never through a link.

**From the code, by ruling** (DYD-3378; the doc fix is
[DYD-3404](https://linear.app/bodnar-balazs/issue/DYD-3404)):
- The subject's suite carries `--filter` with `release-proofs.json`'s `coverageFilter` (DYD-840).
  The row checks it against a fixture map, never the production value.
- The spec names `tests/test_csharp_coverage.py` as the file that pins the commands. That file is
  gone; `test_csharp_campaign.py` pins them now.
- The runner passes the subject `--verdict <results>/subject.json` (DYD-2495). The spec's command
  ends at `--root <root>`; recorded on DYD-3404.

## Traps

All ten old tests were on the owner map. Each real bug they carried is a boundary row here:

| Old test at `46f490ded` | Bug | Now |
|---|---|---|
| `RecordedTestVerdictTests.test_a_dotnet_runner_failure_is_a_test_failure_only_when_the_suite_recorded_one` | DYD-2495 | `DotnetRowExitTests.test_the_row_exit_follows_the_suite_record_not_the_runner` |
| `RecordedTestVerdictTests.test_the_dotnet_campaign_takes_its_test_verdict_from_the_suite_record` | DYD-2495, in the campaign | `CampaignVerdictTests.test_the_campaign_exit_follows_the_suite_record` |
| `RecordedTestVerdictTests.test_the_dotnet_subject_records_its_own_verdict` | DYD-2495: the subject's own record | `CampaignVerdictTests.test_the_suite_records_its_own_exit`, through the real subject |
| `UnrecordedFailureTests.test_the_dotnet_campaign_carries_a_failure_its_subject_cannot_record` | DYD-2498: exit 3 carried up | the `record unwritable` rows, through a real unwritable record |
| `UnrecordedFailureTests.test_python_and_dotnet_…`, dotnet half | DYD-2498 in the row | the `failure carried on the exit` row |
| `SuiteVerdictFirstTests.test_a_complete_dotnet_campaign_with_failed_tests_and_unconfirmed_cleanup_exits_1` | DYD-2355 | `test_a_recorded_failure_keeps_its_verdict_when_the_runner_reports_unconfirmed_cleanup` |
| `SuiteVerdictFirstTests.test_a_skipped_selected_windows_dotnet_test_fails_the_row` | DR 068 amendment 2026-11-18 | `test_a_skipped_selected_windows_test_fails_the_row` |
| `MeasurementCrashTests` loops, dotnet rows | DYD-2355: a raise hides failed tests | `test_a_step_that_raises_keeps_a_failed_suite_and_otherwise_leaves_no_report` |
| `CoverageRowExitTests.test_sources_absent_from_the_campaign_are_notes_and_exit_0` | DYD-2355 | `DotnetRowNotesTests`, with the assembly-absent variant and the test-project twin |

None was dropped. The old rows patched `_build`, `_instrument` and `_run_recorded` in-process. The
new campaign rows run the real campaign over the fake `dotnet`, so the build, staging, identity,
restore and join code the old rows skipped is now on the path.

## Round 1 (DYD-3411) and its fix

| Blocker | Fix | Plants that now go red |
|---|---|---|
| 1. The document and point red checks measured a PDB-hash failure | One method per changed input; the combined plants remove every masking check | C17 and C19 (comparison, PDB hash and bytes), each on its own row |
| 2. Identity and restoration coverage | Rows for conflicting copies, for drift in every field the producer alone reports after restoration, and for a PDB changed during the run; byte-for-byte and field-by-field restoration | C42, C43, C44 |
| 3. The fake took a broken producer call; the join could be empty | The fake binds the producer and projects to the fixture's own files; a maintained method joins to a known denominator, also renumbered | C38, C39, C40, C41 |
| 4. A passing runner could mask failed tests | (0, 1) rows at the campaign and the row; no join on either | C45, G11 |
| 5. The diagnosis tag and the note kind | The status-2 twin, explicit unavailability and the `absent-from-campaign` kind are checked | G12, G13, G14 |
| 6. Copied trees never faced replacement | `copy_tree` after replacement, two levels deep; the positive row is planted | H07, H08, H09, H10 |

**Shoulds, folded in.** DYD-3415: the fake escapes its XML; green under `TMPDIR=/tmp/dyd3378-a&b`.
DYD-3414: the campaign classes, a POSIX shell stub, skip on Windows by name; the `PATH` check
uses `os.pathsep`.

**Hosted `python-tests` at `eea577f95`.** These are two causes, both in this leaf's files:
- **Windows:** 40 errors. Each was a campaign row refusing the `C:\…` temp folder in its `:` check,
  before any campaign ran. The campaign classes now skip on Windows, as above.
- **Linux:** the tests passed, but `gate static --stack python` exited 1 on `eea577f95`, `085521dd8`
  and `8b600567c`, and no log or artifact named the finding. The pinned toolchain from
  `requirements.lock` (ruff 0.16.6, vulture 2.16, complexipy 8.0.0, radon 6.0.1) was already
  provisioned in another checkout, so the gate's three collectors ran read-only from it on this
  branch. The one finding: **ruff F401**, `gate_adapter` imported but unused in
  `test_python_and_dotnet_…`. The 3a wipe removed that test's dotnet half, its only user of the
  import. The fix is `24992232e`. Vulture reports only its whitelisted uses, and every callable and
  module is within the metric limits. The complexity splits of rounds 1 and 2 were not the cause.

## Round 2 (DYD-3423) and its fix

| Finding | Fix | Plants that now go red |
|---|---|---|
| Blocker 1: the positive restoration row had no red check, and compared opaque method lists | The row also checks the fixture's maintained method, by token, signature and point, in both published identities | C46 (post identity published without methods), C47 (method details dropped from both) |
| Blocker 2: the stub put the checkout path into shell source | The stub reads `$FAKE_DOTNET_PYTHON` and `$FAKE_DOTNET_SCRIPT`, and runs a copy of the fake inside the scratch tree; a row runs under `…/O'Brien $(touch INJECTED)/…` | F01 (paths written into the stub as shell source) |
| Should [DYD-3424](https://linear.app/bodnar-balazs/issue/DYD-3424): a stub that cannot run fell through to the system `dotnet` | `PATH` is the scratch folder alone; setup probes the stub and refuses one that cannot run | F02 (system folders back on `PATH`), F03 (refusal dropped) |

The F plants edit the fixture: the finding was in its own launcher. The quote row's injectable
`touch INJECTED` is confined to its temp folder, and the row asserts the file never appears.

## Rounds 4 and 5 (DYD-3555, DYD-3562) and their fixes

Children wrote outside their cases. Round 4, `9973c47ed` (DYD-3558): `child_environment()` drops
`GIT_*`, `NODE_V8_COVERAGE`, `PYTHONPYCACHEPREFIX`, bytecode off; the `python_suite` rows keep it.
Round 5, `86fc5444e` (DYD-3566): `bounded_environment(case)` builds Git and Node children from
nothing: platform variables, each home, config, cache and temp folder under the case, system Git
config off. It serves the union case, four Node launches and `test_c8_campaign_dumps.py`. Scratch
decoys gained a commit, trace events, V8 dumps, a receipt, cache, bytecode before; none after.

## Out of area

- `UnrecordedFailureTests.test_python_and_dotnet_…` keeps its Python half; its Job tag now says
  "a Python suite". It is 2a's to rebuild.
- The other tests of the split files belong to parts 2a, 2b, 2c and 6 (the DYD-3377 map); the
  merge kept #481's and #483's removals. This leaf deletes only 3a's.
- The Windows branch of `held_directory.py` and the campaign's Windows selection: no Windows plants,
  by the contract.
- `csharp_join`'s own rejections run only as far as the campaign needs them: DYD-3402.

## Findings

- **The shared file, split.** Under the 20,000-byte gate (DR 069), `test_coverage_metric.py` was
  55,585 bytes after the merge of `f98d4d465` (`4b9b338a9`). `437bd9e82` and `4c35bb3b5` move whole
  classes, line for line, by responsibility:
  - `test_coverage_notes.py`: `CoverageRowExitTests` and `JoinAbsenceTests`;
  - `test_coverage_verdicts.py`: `SuiteVerdictFirstTests`, `MeasurementCrashTests` and
    `UnrecordedFailureTests`;
  - `test_coverage_union.py`: `PlatformUnionTests` and `LegSelectionTests`;
  - `coverage_metric_fixtures.py`: the shared fixtures.

  `test_coverage_metric.py` keeps `PointlessModuleTests`, the workflow tests with their helpers,
  `_STATECHART_SELECTION` and `RecordedTestVerdictTests`. Those are the lines #486's removal applies
  against. Discovery finds the same 306 tests with the same method bodies. `git merge-tree` composes
  the head with #486, as it stands and merged onto `f98d4d465`, without conflict.
- **Inherited failures.** The same eight tests fail before and after the wipe and the split under
  the system Python. With the pinned interpreter only the three c8 rows fail; they need the coverage
  pnpm store, which hosted CI provisions.
- **Redundant checks.** Four single plants survive, each backed by a second check; their combined
  plants are red; see the plants record.
- **Not plantable here.** The owner check needs a directory another user owns, which a non-root
  runner can't make. A leaf's `O_NOFOLLOW` adds nothing to `O_CREAT|O_EXCL`, which refuses links.

## Hermeticity

- **The campaign rows** build their environment from nothing:
  - `PATH`, which is the stub's scratch folder alone;
  - `HOME`, `TMPDIR` and `LANG`;
  - the fake's scenario, interpreter and script.

  Setup refuses a temp folder whose path holds the path separator, and a stub that cannot run.
  Everything is written under the row's temp folder.
- **The other rows** run in-process and write only under their temp folders.
- **Hostile run, on `e72a84ce9`.** 38 of 38 green, with no marker written. `BASH_ENV` and `ENV`
  pointed at a marker script, and a decoy `dotnet` was first on `PATH`. `HOME`, XDG, git, dotnet,
  NuGet and `PYTHONPATH` pointed elsewhere, and four proxy variables were set.
- **No real AltCover, build, network, gate lock.**

## Refusals

Recorded on DYD-3378. Each stop below was on a command's form, and each was followed once by its
prescribed route:
- **Survey:** a variable expansion, rerun with literal paths; an inline `python3 -c`, replaced by a
  script file; a `cd` chain, where the `cd` ran on its own.
- **Build:** one more `cd` chain. A read batched with it raced the `cd` and found no file; the same
  read, sent after it, succeeded.
- **Round-1 fix:** one inline `python3 -c` inside a tool check, replaced by a script file.
- **Round-2 fix:** none from the hook. `gh api` refused to print a job log holding terminal escape
  sequences and named `--allow-escape-sequences`; that flag was used once. A tool other than the
  hook gave that instruction.
- **Install:** `pip install -r requirements.lock` into this checkout was refused; that step
  stopped. The gate ran from a toolchain already provisioned elsewhere.
- **After round 3:** an inline `-c` became a script file; three command substitutions and one sed
  `$` became literal values. Each was taken once.

No other refusal.

## Counts and times

Same runner: `python3 gap_check.py test --stack python -- -k <selection>`, under the 4G cap, on
this host. Test duration is unittest's.

| | Tests (rows) | Test duration |
|---|---|---|
| Old 3a tests at `46f490ded` | 10 methods, the two loops with all five stacks | 0.089 s (3 Python subtests fail: no `coverage`, inherited) |
| First rows at `b9db2b258` | 26 methods, 67 rows | 16.6 s |
| Round-1 fix at `adbf9d6c2` | 35 methods, 81 rows | 29.8 s |
| Round-2 fix at `e72a84ce9` | 38 methods, 84 rows | 42.5 s |

The new rows run real processes. Each campaign row runs the campaign, its fake `dotnet` and its
subject; the old rows replaced all three with in-process patches.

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

**Shoulds, folded in.**
- [DYD-3415](https://linear.app/bodnar-balazs/issue/DYD-3415): the fake escapes its XML. The area
  ran green under `TMPDIR=/tmp/dyd3378-a&b` and left nothing there.
- [DYD-3414](https://linear.app/bodnar-balazs/issue/DYD-3414): the campaign classes skip on Windows
  by name, since the fake is a POSIX shell stub and the brief asks for no Windows proof. The
  `PATH`-safety check now tests `os.pathsep`, not `:`.

**Hosted `python-tests` at `eea577f95`.** These are two causes, both in this leaf's files:
- **Windows:** 40 errors. Each was a campaign row refusing the `C:\…` temp folder in its `:` check,
  before any campaign ran. The campaign classes now skip on Windows, as above.
- **Linux:** the tests passed, 102 of 102, but `gate static --stack python` exited 1.
  - **No finding reached us.** It failed again on `085521dd8`, in the step "Canonical Python static
    gate". Neither run printed a finding. The full step log ends at `python static: FAILED (child
    exit 1)`. The runs' only artifacts are `viewer-dist` and `statechart-config-oracle-attempt-1`.
  - **Exit 1 means findings.** A collector error would be exit 2.
  - **What the gate checks** (`gate_collect.python_source`, `python_dead_code`,
    `python_dependencies`): cognitive complexity over 20 per callable and per module (complexipy);
    parameters over 7; nested ternaries; ruff `--select F`; vulture at every confidence, bar three
    whitelisted uses; local-import cycles.
  - **Checked exactly** with the gate's own stdlib code (`parameter_count`, `nested_ternaries`,
    `import_edges`, plus a cycle search): parameters, nested ternaries, dynamic imports and cycles.
    The six new files and the trimmed `test_coverage_metric.py` are clean at `085521dd8` and the head.
  - **Checked approximately**, stdlib only. Ruff F (unused imports and locals, undefined and
    redefined names, bare f-strings): nothing. Vulture (names never read across the tools tree):
    nothing new against the base but TestCase classes, which vulture ignores in test files.
    Cognitive (Sonar rules): at `085521dd8` the fake's `module_xml` scored about 18 and `prepare`
    about 17; the head's highest is about 10. This estimator overcounts: it scores the base's
    `_workflow_steps` at 22, and the base passed.
  - **Not checkable here:** complexipy's exact scores and vulture's exact rules. Ruff, vulture,
    radon and complexipy are not installed on this host, and installing them is refused.
  - **What changed.** The unused `Campaign.base` attribute went in round 1. Every fake function
    near the limit is now split: `prepare`, `instrument`, `module_xml`, `produce` and `build`.
  - **The cause is not proven.** The rule that failed is unidentified. Hosted CI on the head is the
    proof.

## Round 2 (DYD-3423) and its fix

| Finding | Fix | Plants that now go red |
|---|---|---|
| Blocker 1: the positive restoration row had no red check, and compared opaque method lists | The row also checks the fixture's maintained method, by token, signature and point, in both published identities | C46 (post identity published without methods), C47 (method details dropped from both) |
| Blocker 2: the stub put the checkout path into shell source | The stub reads `$FAKE_DOTNET_PYTHON` and `$FAKE_DOTNET_SCRIPT`, and runs a copy of the fake inside the scratch tree; a row runs under `…/O'Brien $(touch INJECTED)/…` | F01 (paths written into the stub as shell source) |
| Should [DYD-3424](https://linear.app/bodnar-balazs/issue/DYD-3424): a stub that cannot run fell through to the system `dotnet` | `PATH` is the scratch folder alone; setup probes the stub and refuses one that cannot run | F02 (system folders back on `PATH`), F03 (refusal dropped) |

The F plants edit the fixture: the finding was in the test's own launcher, so its red check plants
the launcher's old form. The quote row ran against the real launcher on this host, under the 4G cap.
The only command its path could inject, `touch INJECTED`, is confined to the row's temp folder, and
the row asserts the file never appears.

## Out of area

- `UnrecordedFailureTests.test_python_and_dotnet_…` keeps its Python half; its Job tag now says
  "a Python suite". It is 2a's to rebuild.
- The rest of `test_coverage_metric.py` belongs to parts 1, 2a, 2b, 2c, 4 and 6 (the DYD-3377 map).
  PR https://github.com/BalazsOrg/dydo/pull/481 (DYD-3379) also deletes rows there; this leaf
  deletes only 3a's.
- The Windows branch of `held_directory.py` and the campaign's Windows selection: no Windows plants,
  by the contract.
- `csharp_join`'s own rejections run only as far as the campaign needs them: DYD-3402.

## Findings

- **File size.** `test_coverage_metric.py` is still 65,294 bytes after this wipe (77,228 before). It
  goes once every owner has removed its share. Every file this leaf adds is under 20,000 bytes.
- **Inherited failures.** `-k test_coverage_metric` fails the same eight tests before and after the
  wipe on this host. The Python rows need `coverage` and the c8 rows need the coverage pnpm store;
  both wait on Balazs's install approval (DYD-3389, DYD-3390). Hosted CI provisions both and passed
  them.
- **Redundant checks.** Four single plants survive, each backed by a second check; their combined
  plants are red. The plants record explains each one.
- **Not plantable here.** The owner check needs a directory another user owns, which a non-root
  runner can't make. A leaf's `O_NOFOLLOW` adds nothing to `O_CREAT|O_EXCL`, which refuses links.

## Hermeticity

- **The campaign rows** build their environment from nothing:
  - `PATH`, which is the stub's scratch folder alone;
  - `HOME`, `TMPDIR` and `LANG`;
  - the fake's scenario, interpreter and script.

  Setup refuses a temp folder whose path holds the path separator, and a stub that cannot run.
  Everything is written under the row's temp folder.
- **The other rows** run in-process and write only under their temp folder.
- **Hostile run, on `e72a84ce9`.** 38 of 38 green, with no marker written. `BASH_ENV` and `ENV`
  pointed at a marker script, and a decoy `dotnet` was first on `PATH`. `HOME`, XDG, git, dotnet,
  NuGet and `PYTHONPATH` pointed elsewhere, and four proxy variables were set.
- **No real AltCover, build, network or gate lock.**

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

---
area: project
type: reference
---

# DYD-3378 - The C# campaign, dotnet row and held-directory tests, rebuilt from the spec

[DYD-3378](https://linear.app/bodnar-balazs/issue/DYD-3378), part 3a of
[DYD-3329](https://linear.app/bodnar-balazs/issue/DYD-3329), one area of
[DYD-1741](https://linear.app/bodnar-balazs/issue/DYD-1741), on base
`46f490ded5814d9ebedc41f8d8e53db3edefbec6` (`origin/feature/dydo-4-0-0`). It copies the method in
[DYD-1734's record](./dyd-1734-guard-hook-rebuild.md). This record is the author's; it claims no
independent review. The wipe is `68fa2529e`; the rebuilt rows are `b9db2b258`. The plant table is
in [the companion record](./dyd-1741-test-tooling-csharp-campaign-plants.md).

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
- `coverage-tools-measurement.md`, "The C# campaign".
- The `dotnet` row and "Coverage is a metric, never a gate" in `coverage-tools-coverage.md`.
- The C# campaign paragraph of `coverage-tools-provisioning.md`.
- The denominator sentence of `testing-measurements.md`.
- DR 068 G1 as amended by DYD-2355.
- DYD-664's acceptance contract for the held directory, which no reference doc describes.

Expected values come from that text, never from the code. Two exceptions are ruled on the ticket
and cited below.

- **The campaign** (`tests/test_csharp_campaign.py`, 14 methods, 40 rows). Each row runs
  `csharp_coverage.py --root --result-root --extra-json` as `run_tests.py` does: in a copy of the
  checkout, with a fake `dotnet` (`tests/csharp_campaign_fake.py`) first on a scratch `PATH`. The
  fake stands in for the SDK's build and test, AltCover's prepare and runner, and the GateMetrics
  producer, over JSON stand-ins for assemblies and PDBs. It refuses calls the real tools would
  refuse: an unknown verb, a producer call without `--assembly --root --project`, a runner without
  its subject, and a missing input directory.
  - **Commands:**
    - the three builds (`DynaDocs.sln` and `GateMetrics.csproj` in Debug, the producer in Release);
    - the exact prepare command, with no `--showGenerated`, and the exact runner command;
    - the subject's `dotnet test DynaDocs.sln -c Debug --no-build … -- RunConfiguration.TreatNoTestsAsError=true`.
  - **Flow:**
    - a failed build is exit 2 before AltCover;
    - selected-test arguments are exit 2 before anything runs;
    - `--denominator` builds, instruments and joins with no suite;
    - `--inplace` outputs are restored after the run.
  - **Identity after instrumentation:**
    - the MVID, the PDB, the document table, the points and the maintained source bytes are each a
      change that is exit 2 before the suite runs;
    - renumbered tokens in the instrumented assembly still measure;
    - a report module may name the original or its `__Saved` sibling, and nothing else.
  - **Template map:**
    - an unknown, renamed, duplicate or non-decimal token is exit 2 before the suite runs;
    - so is a wrong module hash, or a missing, ambiguous or unaccounted module;
    - so is a failed prepare, or one that wrote no template;
    - a collected report that changes the template map, or is missing, is exit 2.
  - **Restoration:** a changed source, staged assembly or reported identity is exit 2 with no join.
  - **Verdict:**
    - a recorded failure is 1;
    - a failed collection after a recorded pass, no record, or no collected report is 2;
    - a failure the suite could not record is 3;
    - the suite records its own exit in `subject.json`.
- **The dotnet row** (`tests/test_dotnet_coverage_row.py`, 7 methods, 17 rows). Each row drives
  `gate_adapter.collected_coverage` for `dotnet` and publishes the report as the adapter does. The
  isolated campaign is faked at `run_coverage_command`. The fake checks it was asked for exactly
  `run_tests.py --assurance-output <new dir>` in the repository root, and it leaves the evidence a
  campaign leaves. Platform selection is `dotnet_platform`'s, part 4's
  ([DYD-3379](https://linear.app/bodnar-balazs/issue/DYD-3379)), and is held at Linux. The fake
  `scope` checks it receives the unpartitioned join for that platform.
  - **Exits:**
    - the exit follows the suite record, not the runner: (0, 0) is 0; (1, 1) is 1; (1, 0), (1, none),
      (2, none) and (0, none) are 2; (3, none) is 1;
    - a recorded failure stays exit 1 under unconfirmed cleanup.
  - **Exit 2 diagnosis:** `native campaign incomplete`, with `runner_cleanup_unconfirmed`, the
    recorded failure, or no diagnosis.
  - **A step that raises:** exit 2 with no finding after a passing suite, exit 1 after a failed one.
  - **Windows selection:** a skipped selected Windows test fails the row.
  - **Notes:** an absent target source or assembly is a note naming it, exit 0; a test project's
    sources never are.
- **The held directory** (`tests/test_held_directory.py`, 5 methods, 10 rows). Replacement is real:
  the path is renamed away and a link or a foreign directory put in its place.
  - A held directory receives its files and copied trees.
  - An existing output, as a directory or a link, is never adopted.
  - A replacement between creation and holding gets no write. The variants are a link, a link to an
    empty directory, and a foreign directory.
  - A replacement while held keeps its writes and fails naming the path.
  - A leaf is created exclusively and never through a link.

**From the code, by ruling** (DYD-3378; the doc fix is
[DYD-3404](https://linear.app/bodnar-balazs/issue/DYD-3404)):
- The subject's suite carries `--filter` with `release-proofs.json`'s `coverageFilter` (DYD-840).
  The spec says "the ordinary unfiltered suite … followed by `tests/test_csharp_metrics.py`". The
  row checks the filter against a fixture map, never the production value.
- The spec names `tests/test_csharp_coverage.py` as the file that pins the commands. That file is
  gone; `test_csharp_campaign.py` pins them now.
- **A third drift line, for DYD-3404:** the spec's runner command ends at `--root <root>`. The code
  also passes `--verdict <results>/subject.json`, the record DYD-2495 introduced. The row takes the
  code's form.

## Traps

All ten old tests were on the owner map. Each real bug they carried is a boundary row here:

| Old test at `46f490ded` | Bug | Now |
|---|---|---|
| `RecordedTestVerdictTests.test_a_dotnet_runner_failure_is_a_test_failure_only_when_the_suite_recorded_one` | DYD-2495: the runner's exit taken as the verdict | `DotnetRowExitTests.test_the_row_exit_follows_the_suite_record_not_the_runner` |
| `RecordedTestVerdictTests.test_the_dotnet_campaign_takes_its_test_verdict_from_the_suite_record` | DYD-2495, in the campaign | `CampaignVerdictTests.test_the_campaign_exit_follows_the_suite_record` |
| `RecordedTestVerdictTests.test_the_dotnet_subject_records_its_own_verdict` | DYD-2495: the subject's own record | `CampaignVerdictTests.test_the_suite_records_its_own_exit`, through the real subject process |
| `UnrecordedFailureTests.test_the_dotnet_campaign_carries_a_failure_its_subject_cannot_record` | DYD-2498: exit 3 carried up | the `record unwritable` rows of the campaign verdict table, through a real unwritable record |
| `UnrecordedFailureTests.test_python_and_dotnet_…`, dotnet half | DYD-2498 in the row | the `failure carried on the exit` row |
| `SuiteVerdictFirstTests.test_a_complete_dotnet_campaign_with_failed_tests_and_unconfirmed_cleanup_exits_1` | DYD-2355 | `test_a_recorded_failure_keeps_its_verdict_when_the_runner_reports_unconfirmed_cleanup` |
| `SuiteVerdictFirstTests.test_a_skipped_selected_windows_dotnet_test_fails_the_row` | DR 068 amendment 2026-11-18 | `test_a_skipped_selected_windows_test_fails_the_row` |
| `MeasurementCrashTests` loops, dotnet rows | DYD-2355: a raise hides failed tests | `test_a_step_that_raises_keeps_a_failed_suite_and_otherwise_leaves_no_report` |
| `CoverageRowExitTests.test_sources_absent_from_the_campaign_are_notes_and_exit_0` | DYD-2355: absence failed the row | `DotnetRowNotesTests`, with the assembly-absent variant and the test-project twin |

None was dropped. The old rows patched `csharp_coverage._build`, `_instrument` and `_run_recorded`
in-process. The new campaign rows run the real campaign over the fake `dotnet`, so the build,
staging, identity and restore code the old rows skipped is now on the path.

## Out of area

- `UnrecordedFailureTests.test_python_and_dotnet_…` keeps its Python half; its Job tag now says
  "a Python suite". It is 2a's to rebuild.
- The rest of `test_coverage_metric.py` belongs to parts 1, 2a, 2b, 2c, 4 and 6 (the DYD-3377 map).
- The Windows branch of `held_directory.py` (DYD-664's Windows proof is hosted CI) and the
  campaign's `_platform_tests` Windows selection (DYD-3379): no Windows plants, by the contract.
- `csharp_join`'s own rejections run only as far as the campaign needs them: DYD-3402.

## Findings

- **File size.** `test_coverage_metric.py` is still 65,294 bytes after this wipe (77,228 before). The
  rest of it belongs to other leaves, so this leaf cannot bring it under the 20,000-byte limit. It
  goes once every owner has removed its share. Every file this leaf adds is under the limit.
- **Inherited failures.** `-k test_coverage_metric` fails the same eight tests before and after the
  wipe: the Python rows need `coverage`, and the c8 rows need the coverage pnpm store. This host has
  neither, and both wait on Balazs's install approval (DYD-3389, DYD-3390). The wipe changes none of
  them.
- **Redundant checks.** Three of the campaign's identity comparisons are backed by a second check
  no input can get past alone, and the plants say so (C14, C16, C18; their double plants C15, C17
  and C19 are red). The PDB hash, the document table and the flattened point multiset all come from
  the PDB, and the PDB's bytes are compared after instrumentation too. An ambiguous template module
  is also an unaccounted module (C27, double plant C27b).
- **Not plantable here.** `_posix_directory`'s owner check (`st_uid == geteuid()`) needs a directory
  another user owns, which a non-root runner cannot make. No row claims it. A leaf's `O_NOFOLLOW` is
  indistinguishable from its `O_EXCL`: `O_CREAT|O_EXCL` refuses any existing name, a link included,
  so no plant was run for it.

## Hermeticity

- **The campaign rows.** Each builds its environment from nothing: a scratch `PATH` (the fake's
  folder, `/usr/bin`, `/bin`), `HOME`, `TMPDIR`, `LANG` and the fake's scenario. No `BASH_ENV`, XDG,
  git, dotnet, NuGet or proxy variable of the runner's reaches the campaign. Setup refuses a temp
  folder whose path holds `:` or `'`, which would break `PATH` or the fake's shell line. Everything
  is written under the row's temp folder: the checkout copy, its results, the fake's log.
- **The row and held-directory rows.** They run in-process and write only under their temp folder.
- **Hostile run.** The area ran green, 26 of 26, with `BASH_ENV` and `ENV` set to a script that
  leaves a marker. The run also had a decoy `dotnet` first on `PATH` that leaves a marker, and
  `HOME`, `XDG_CONFIG_HOME`, `GIT_DIR`, `GIT_CONFIG_GLOBAL`, `DOTNET_ROOT`, `NUGET_PACKAGES`,
  `PYTHONPATH` and four proxy variables all pointed elsewhere. No marker was written.
- **No real AltCover, no real build, no network, no gate lock.** A focused test run takes no
  full-gate slot.

## Refusals

Recorded on DYD-3378. While surveying, three stops were each on a command's form, and each was
followed once by its prescribed route:
- a variable expansion, rerun with literal paths;
- an inline `python3 -c`, replaced by a script file;
- a `cd` chain, where the `cd` ran on its own.

While building, the hook stopped one more `cd` chain. The `cd` ran on its own, as prescribed. The
first read after it went out in the same batch, so it ran before the `cd` took effect and found no
file. The same read, sent again after the `cd`, succeeded. No other refusal.

## Counts and times

Same runner: `python3 gap_check.py test --stack python -- -k <selection>` under the 4G cap, this host,
2026-12-17. Test duration is unittest's.

| | Tests (rows) | Test duration |
|---|---|---|
| Old 3a tests at `46f490ded` | 10 methods, the two loops with all five stacks | 0.089 s (3 Python subtests fail: no `coverage`, inherited) |
| New area at `b9db2b258` | 26 methods, 67 rows | 16.6 s |

The new rows run real processes: each campaign row runs the campaign, its fake `dotnet` and its
subject. The old rows replaced all three with in-process patches.

---
area: project
type: reference
---

# DYD-3381 - The setup script and CI workflow guard tests, rebuilt from the spec

[DYD-3381](https://linear.app/bodnar-balazs/issue/DYD-3381) is part 6 of
[DYD-3329](https://linear.app/bodnar-balazs/issue/DYD-3329), one area of
[DYD-1741](https://linear.app/bodnar-balazs/issue/DYD-1741). Its base is
`ae39b3ccc8d6b122839e4fc87a119bb61abc50bb` (`origin/feature/dydo-4-0-0`). It copies the method in
[DYD-1734's record](./dyd-1734-guard-hook-rebuild.md). This record is the author's; it claims no
independent review. Round 1 of review ([DYD-3438](https://linear.app/bodnar-balazs/issue/DYD-3438))
failed the first candidate, `3a96512f`, with seven blockers. [Its fix record](./dyd-1741-test-tooling-setup-workflow-round-1.md)
supersedes this one wherever the two differ: the rows, plants and hostile runs below are the first
candidate's.

## Scope

| Old tests at `ae39b3ccc` | Fate |
|---|---|
| `DynaDocs.Tests/coverage/tests/setup-skills.test.cjs` (2 tests, 3 collision rows) | wiped; rebuilt in place |
| `DynaDocs.Tests/Workflow/ViewerPackTests.cs` (4 methods, 6 rows) | wiped; rebuilt in place |
| `CoverageWorkflowTests` in `test_coverage_metric.py` (5 tests), with `_workflow_steps`, `_job_keys` and `import re`, which only it used | wiped; rebuilt as `test_coverage_workflow.py`. The DYD-3377 owner map gives them to part 6 |
| `DynaDocs.Tests/Workflow/NodeTestGuardTests.cs` | **untouched**, split to [DYD-3432](https://linear.app/bodnar-balazs/issue/DYD-3432) |

**The split.** That class drives `.github/workflows/assert-node-tests-ran.ps1` under `pwsh`. This host has no
`pwsh`, and the repository provisions none, so its rows can be neither green- nor red-checked here.
At the claim, the user's ruling (17 Dec) was verbatim: "Don't install pwsh: it would be a new tool,
and Balázs has said Windows doesn't need testing." Its 10 rows skip locally, as they did before.

`node_tests.cjs` and `coverage/tests/node-tests.test.cjs` from
[PR #468](https://github.com/BalazsOrg/dydo/pull/468) are out of scope. #468 was still open when this
branch was cut. The wipe is `809a99175`; the trap pass read the old files at `ae39b3ccc`.

## Spec → behaviour list

Each row drives the subject as an adopter or CI does. Expected values come from the spec text, never
from production constants or wording.

**`setup-skills.mjs`.** Sources: README "Adopting the skills", `about-dynadocs.md` §2,
`dydo-commands-core.md`, `configuration.md`, `skills/README.md`, update-dydo's Prove step and
skill-mechanics' Distribution. Every row copies the shipped script into a scratch project root and
runs `node setup-skills.mjs` there, with an empty environment. That is the README's archive step,
then step 3.

| Behaviour | Test |
|---|---|
| every skill is linked flat into both host roots, at any category depth; a folder holding `SKILL.md` is a skill and its subfolders are never walked; a link, never a copy | `every skill is linked flat…` |
| both host roots are always created | `a project wired for one host gets the other host root too` |
| safe to rerun: exit 0, nothing changes (link text and inode) | `a rerun exits zero and changes nothing` |
| the whole plan is checked before anything is created; the run stops at the collision it names; host configuration is never replaced (four rows: a folder, a file, a link into the project, a link out of it) | `a skill's place held by …` |
| a host root that is not a folder stops the run untouched | `a host root that is not a folder…` |
| unrelated entries (a project's own skill folder, a foreign link, a file) survive byte for byte | `entries the script did not make…` |
| after a skill sync every link resolves to a current skill: a moved skill is relinked | `a skill moved to another category…` |
| links to deleted skills are gone | `the link of a deleted skill…` |

**The viewer pack guard (`ViewerPackaging.targets`).** Sources: the 3.6.0 changelog's DYD-687
line and its Install from source section, `dydo-commands-linear.md` (the viewer is embedded when
built first) and `coverage-tools-provisioning.md`. Every row runs `dotnet pack` from source on a
copy of `DynaDocs.csproj` with its real packaging and viewer items.

| Behaviour | Method |
|---|---|
| packing without a built viewer fails with the two `pnpm -C viewer` build lines and writes no package: no `dist`, an empty `dist`, a `dist` without `index.html` | `Pack_WithoutABuiltViewer_FailsWithTheBuildInstructions` |
| a built viewer is embedded in the packed tool, every bundle file, with and without `--no-build` (compared by content, never by resource name) | `Pack_WithABuiltViewer_EmbedsEveryBundleFileInTheTool` |

**The manual Coverage workflow (`coverage.yml`).** Sources: DR 068 G1 and its 2026-11-18 and
2026-12-09 amendments, `coverage-tools-platforms.md`, and `coverage-tools-running.md`'s row
deadlines (1800 s plus 30 s of cleanup; 2700 s for Windows Python coverage). The test reads the YAML
with a block-YAML reader that refuses any shape it does not understand. The print row runs the
print step's own `report.py`.

| Behaviour | Test |
|---|---|
| each leg's own tests decide it on every platform it runs on, never continuing on error | `test_each_leg_is_decided_by_its_own_tests_on_every_platform` |
| the leg's one report step continues on error; every later step runs `always()` | `test_the_coverage_report_never_decides_a_leg` |
| the report step's limit outlasts the row deadline; the job's outlasts both | `test_a_hung_coverage_report_ends_only_its_own_step` |
| each union job always runs after its leg, records `native-job-result.txt` and uploads | `test_every_union_job_runs_whatever_its_legs_concluded` |
| the Windows .NET leg's selected run is checked from its own TRX by a step that does not continue on error | `test_the_windows_dotnet_leg_requires_every_selected_test_to_pass` |
| the statechart leg's Windows check is ci.yml's, under the same condition | `test_the_windows_statechart_leg_runs_cis_selected_by_name_check` |
| the viewer upload never fails for want of files | `test_the_viewer_leg_uploads_its_evidence_without_a_coverage_report` |
| each print step renders an exit-2 summary with its gap, and continues on error | `test_each_print_step_shows_a_report_that_measured_nothing` |

## Traps

Ported as rows, tagged `trap:`: DYD-687's `pack --no-build` of an assembly built before the viewer
(two rows: publishable, and `IsPublishable=false`, where the build output is the only assembly
checked), and its viewerless publish output beside a build output that has the viewer.

Covered by contract rows: DYD-219 (a skill two categories deep), DYD-91 (a human-owned collision),
DYD-225 (a moved skill's link is relinked, not refused) and DYD-226 (a deleted skill's link is
pruned). The old `CoverageWorkflowTests` rows all became contract rows. Their expected deadlines now come from
`coverage-tools-running.md`, not from `gap_check.py`'s constants.

Dropped: the old test's check that the viewer upload path names no `viewer/coverage`. The spec
promises only that a missing report is a note, which the `if-no-files-found` row carries.

## Not tested, and why

- `setup-skills.mjs --root <dir> [--skill statechart]`. That is the statechart payload's entry
  (`Resources/Statechart/payload.json`), which the platforms area (DYD-3379) owns. No adopter doc
  names it.
- The walk rule's errors: an empty category, one skill name in two categories, no `skills/`. The
  spec words none of them.

## Hermeticity

| Input | Read by | Control |
|---|---|---|
| The caller's environment (`NODE_OPTIONS`, `BASH_ENV`, `HOME`, XDG, proxies, git config, `PATH`) | the spawned `node setup-skills.mjs` | an empty environment; `process.execPath`, never `PATH` |
| `PYTHONPATH`, `PYTHONHOME`, user site | the spawned `report.py` | `-E -s` and an empty environment (`SYSTEMROOT` only on Windows) |
| Every environment variable, which MSBuild reads as a property (`Configuration`, `PackAsTool`, `PublishDir`) | the spawned SDK | a cleared environment with only `PATH` (the muxer's folder) and the CLI's own switches; a scratch `HOME`, `DOTNET_CLI_HOME` and `TMPDIR` |
| `PATH` | which `dotnet` runs | the muxer of the installation running the tests, from the runtime folder; `PATH` is never searched |
| An ancestor `Directory.Build.*`, `Directory.Packages.props`, `NuGet.Config` or `global.json` | MSBuild, NuGet, the SDK resolver | the fixture holds its own empty or pinned copy; `<clear />` leaves NuGet no feed |
| The NuGet packages folder | restore | the folder the suite's own restore recorded in `project.assets.json`, which already holds every package; restore only reads it |
| The temp folder | every fixture | `FixtureRoot`: a real path, never the filesystem root or below a `dydo.json`; setup removes its folder when it throws, since xUnit disposes no instance whose constructor threw |
| `.github/workflows/*.yml` | the workflow rows | read only; the plants edit copies |

Hostile runs come from a driver kept out of the repository. It builds `/var/tmp/dyd3381/hostile/h`
fresh and lists it by sha256 before and after. The temp folder sits below an ancestor holding a
`Directory.Build.props` (`PackAsTool=false`), a marker-writing `Directory.Build.targets`, a
`global.json` pinning SDK 9.9.999 and a `NuGet.Config` with a dead feed. `HOME` holds that config and
a hooks `.gitconfig`; so does `XDG_CONFIG_HOME`. `BASH_ENV`, the proxies and `GIT_CONFIG_GLOBAL` are
hostile too. The Node run adds a `NODE_OPTIONS` preload and the Python run a `PYTHONPATH`
`sitecustomize`, each writing a marker. The .NET test host gets, through a `.runsettings`:
`Configuration=Debug`, `PackAsTool=false`, `PublishDir`, an empty `NUGET_PACKAGES`, and a `PATH` of
`::` plus a folder whose `dotnet` and `node` write a marker and exit 3.

| Run | Node | Python | .NET | Folder after | Markers from a subject |
|---|---|---|---|---|---|
| `TMPDIR` named `plain dir é` | 11 of 11 setup rows pass | 8 of 8 | 8 of 8 | `xdg/Reqnroll/userid`, and the facade's own `sitecustomize` bytecode | none |
| `TMPDIR` named `we"ird dir é` | 11 of 11 | 8 of 8 | 8 fail: `CSC : error CS2011: Error opening response file` | same | none |

The quote run's .NET failure is the SDK limit DYD-1734's record found: csc cannot open a response
file under a path holding `"`. It is no fixture's to avoid, since the project must live under the temp folder.
That run's first pass found two real fixture bugs, which are now fixed:
- `--source`/`--configfile` paths were mangled on their way to MSBuild. The fixture now passes neither.
- A setup that threw leaked its folder.

## Red-check record

The driver (out of the repository) applies each exact edit, runs the rows, records the output and
restores the bytes; `git status` was clean after every batch.
- Node rows run through `gap_check.py test --stack node`.
- `report.py` rows run through `gap_check.py test --stack python -- -k CoverageWorkflowTests`.
- .NET rows run through `run_tests.py` under the gate lock and the 8G cap.
- Workflow plants edit copies of `coverage.yml`, which the driver hands to `CoverageWorkflowTests`, so
  `.github` is never edited.

S01-S13 and W01-W16, R01 and R02 ran on `f6d8e786f`. V01-V08 ran on `96169ff5f`. The
`setup-skills`, workflow and `report.py` rows did not change between the two.

| Plant | Edit | Red rows |
|---|---|---|
| S01 | one host root | flat, other-host, moved, deleted (and every collision and host-file row) |
| S02 | categories not walked | flat (and most others) |
| S03 | a skill's own subfolders walked | flat |
| S04 | a folder instead of a link | flat, other-host, rerun, moved, deleted, theirs |
| S05 | a missing host root skipped when the other exists | other-host |
| S06 | a correct link recreated | rerun |
| S07 | links created before the refusal | the four collision rows |
| S08 | the collision replaced | the four collision rows |
| S09 | the refusal names no path | the four collision rows |
| S10 | a host-root file removed | host-root-not-a-folder |
| S11 | foreign links treated as dead | theirs |
| S12 | a moved skill's link refused (pre-DYD-225) | moved |
| S13 | dead links kept (pre-DYD-226) | deleted |
| W01-W03 | a Python test step continues on error; the Windows statechart check runs on Linux; the full .NET suite runs on Windows | each-leg-decided (W02 also the statechart row) |
| W04, W05 | the report step without `continue-on-error`; a .NET upload without `always()` | report-never-decides |
| W06-W08 | Python report 45 min (< 2730 s); viewer report 30 min (< 1830 s); Python job 80 min | hung-report |
| W09-W11 | the union without `always()`; the record step without it; the .NET union needs the Python leg | union |
| W12, W13 | the Windows check continues on error; it reads another TRX | windows-dotnet |
| W14 | the coverage leg's Windows check differs from ci.yml's | windows-statechart |
| W15 | viewer upload `if-no-files-found: error` | viewer-upload |
| W16 | a print step without `continue-on-error` | print |
| R01, R02 | `report.py` drops a gap's message; it crashes on the collectors | print |
| V01 | the build-output assembly check removed | no-build, built before the viewer (the `IsPublishable=false` row; added for this plant) |
| V02 | the publish-output check removed | no-build, viewerless publish output |
| V03 | the missing-bundle `Error` (DYDO001) never fires | **none**: the assembly checks still refuse, with the same instructions |
| V04 | the missing-bundle message without the `pnpm` lines | without-a-built-viewer (3 rows) |
| V05 | only `viewer/dist/*` embedded | embeds-every-bundle-file (2 rows) |
| V06 | both assembly checks removed | both no-build rows |
| V07 | DYDO001 and the build-output check removed | the unpublishable no-build row; the no-`dist` rows stay green, since pack publishes and the publish check refuses |
| V08 | all three checks removed | every refusal row |

V03 and V07 left rows green. The inference this record first drew from that, that a missing bundle
always means a viewerless assembly, was false: `pack --no-build` reuses an assembly built while the
bundle existed. Round 1 added that row, and both plants now redden it.

## Refusals

1. A size read through `python3 -c` (inline interpreter, a command-form block). The same data was
   read with plain tools.
2. A command using `$PWD` (variable expansion). Rerun once with the literal path.
3. A read chained after `cd`. Rerun once without the `cd`.
4. `.static-gates/python/bin/python -m pip install` of the pinned lock (the install nudge). The
   brief approves this install, so the identical command was retried once. It created nothing: the
   chain's own `git check-ignore -q .static-gates` precondition failed, because `/.static-gates/` matches
   only an existing folder. Not run again, so **the Python and Node static gates are unrun** on
   these files. The C# file passed the build's analyzers (`TreatWarningsAsErrors`, Sonar S3776 and
   S107).

## Counts and times

| | Tests / rows | Duration |
|---|---|---|
| Old setup-skills (node) | 5 | about 0.2 s |
| New setup-skills | 11 | about 0.4 s |
| Old `CoverageWorkflowTests` | 5 | 0.02 s |
| New `test_coverage_workflow.py` | 8 | 0.13-0.17 s |
| Old `ViewerPackTests` | 6 passed (and 10 `NodeTestGuardTests` skipped) | 18 s |
| New `ViewerPackTests` | 8 passed | 19-22 s |

Inherited failures on this worktree, owned elsewhere and unprovisioned here:
- The Node stack's two `lint/eslint-plugin-dydo` files need `eslint`.
- Nine Python tests in `test_coverage_metric.py` and `test_c8_campaign_dumps.py` need the `coverage`
  module or c8 from the toolchain step this worktree lacks (refusal 4).

The full .NET suite's result is on DYD-3381.

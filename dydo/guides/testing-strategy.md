---
area: guides
type: guide
---

# Testing Strategy

For dydo's own C# work on Linux, use [DYTEST](../reference/coverage-tools-running.md#dytest-profile).
Build both test projects with `dotnet build DynaDocs.sln -c Debug`. Run
`dydo test --feature dydo.merge` for a merge change, replacing the feature with the owners in
`dytest.profile.json`. Repeat `--feature` for each reached feature. Rebuild after edits.
For an everyday check of the whole portable suite, run `dydo test --feature dydo --fresh`.
Expect exit 0. Use `dydo test --full --fresh` to account for every case, including the
[three platform families](#platform-skips-and-the-merge-gate). On case-sensitive Linux without
PowerShell, expect exit 2 with exactly those skips. Record each one. DYTEST 0.2.0 counts
a skip as unknown, so that run cannot stand in for the
[combined-tree gate](../reference/dydo-merge-dytest.md).

The Python facade still runs the Python, Node, viewer and statechart suites, static checks
and reports. Its `test` command has no `--feature`, `--plan`, `--heavy` or Ripple support.
DYTEST 0.2.0 has adapters for pytest and Vitest. Our Python tests use unittest, and the
viewer's Vitest tests need their own DYTEST tags and setup before they can join. Playwright
and the Node and statechart `node:test` suites have no adapter in this version. Use
`code_check.py test --stack python,node,viewer,statechart` for the non-C# test rows.
Keep the separate browser checks.

Coverage is a metric, never a gate ([DR 068](../project/decisions/068-gate-set-mutation-over-coverage-changed-files-only.md)
G1 and its 2026-12-09 amendment), and no stage or process collects it by default. When a report is
wanted, `code_check.py report coverage`, narrowed at most to whole stacks with `--stack`, measures
each selected stack's whole suite; the manual `Coverage` workflow produces the same reports on
hosted Linux and Windows. A coverage run fails only when its own tests fail.
Map the required selection to existing project selectors/adapters and record the commands in the
ticket; return missing support rather than inventing flags or claiming later machinery shipped.

## Platform skips and the merge gate

The portable `dydo` family includes 19 `dydo.runtime` cases that test the warning and
network refusal on older .NET. Without a .NET 10 runtime below 10.0.16 they skip, so
no covered change can pass the merge gate. Keep the current patched runtime as the default.
In a private test SDK installation, use Microsoft's `dotnet-install.sh` with
`--runtime dotnet --version 10.0.14 --install-dir "$DOTNET_ROOT" --no-path --skip-non-versioned-files`
to add the old version beside it. Point `DOTNET_ROOT` at that installation first and
check that `"$DOTNET_ROOT/dotnet" --list-runtimes` lists both under `Microsoft.NETCore.App`.

On a case-sensitive Linux host without PowerShell the other three families skip.
Hosted `dotnet-tests` uses the native runner.

| Family | Cases | Where to run |
|---|---:|---|
| `dydo.windows` | 7 | Hosted Windows selects the installed-program tests. |
| `dydo.pwsh` | 10 | Hosted Linux requires PowerShell for the Node report tests. |
| `dydo.casefold` | 5 | Hosted Windows selects the check and fix case aliases. The graph alias needs a case-insensitive volume. The two full-fold tests need `STRASSE` to resolve to `Straße`. |

Three cases lack hosted proof on a suitable volume. They are `Graph_ConfiguredRootIsAnAliasForTheStoredProjectFolder`,
`Check_ExplicitDirectory_FullFoldAliasSelectsOnlyTheStoredGuide` and
`Fix_ExplicitFile_FullFoldAliasConvertsWikilinksOnlyInTheSelectedGuide`.

Give a new platform-only method its matching independent family, a level and a job.
Keep the native skip condition. Split mixed theories so no ordinary case leaves `dydo`.
Check discovery, run the case on its system and verify its name in the full report.

`--full --fresh` includes them all. DYTEST 0.2.0 reports skipped cases as unknown. Record their
names and reasons, investigate any unexpected omission and never report an unknown as a pass.
For [the merge gate](../reference/dydo-merge-dytest.md), build the clean detached combined tree and run
the printed `dydo test gate --base <target tip> --feature <owner>` there. It runs the whole
top-level family. Only a green for that folder, base and tree counts.

## Feature proof and gate placement

Feature/subfeature tests and parent-owned shared tests are the primary proof. Select every own
and reached feature from the actual change: inspect affected consumers of shared contracts,
fixtures and configuration, not just edited paths. A selected parent includes its descendants
and ancestor-owned shared tests. Selecting a child includes that child's tests and its ancestors'
shared tests; siblings join when the change reaches them. Selection may widen, never omit reach.

Light means the project's ordinary tests; Heavy adds its declared costly tests. Cost, feature
ownership and Ripple membership are separate dimensions. The project declares cost criteria and
the commands that implement selection; a cheap test is not automatically sufficient proof.

| Stage | Required proof |
|---|---|
| While building | Surgical tests that decide the change's behavior. |
| Each code commit handed to review | Affected-feature Light, including reached features and shared tests, plus applicable static assurance. |
| Final candidate | Own-feature Heavy when the declared plan contains Heavy, including any reached Heavy behavior. Retain required static gates. Mutation testing is optional. |
| Documentation-only change | Bounded documentation, setup and reference checks its contract names; runtime tests only where the change actually reaches behavior. |
| CI or explicit human request | Whole suites for broad observations, uninstrumented. |

Coverage is a tool in the box: it shows changed code that no selected test reaches, for the writer
and the reviewer. Run it on demand, when that question is worth asking. No stage requires it, no
threshold applies to it, and a line it reports as unreached is information, never a gate failure.

The ticket's Exact gates bind real project commands, reached features, levels, prerequisites and
stage. Use a supported selector/adapter; missing selection or Heavy support is a concrete gap to
return to the captain, not a flag to invent or proof to skip. Required integration, combined-merge
and release gates remain at their boundaries. Existing active ticket gates remain binding until
their owner explicitly reconciles the contract under governing authority, naming retained,
replaced and still-required gates; new guidance never retrospectively cancels an owed run.

## Runner prerequisites and shared hosts

Before an expensive run, cheaply verify the checkout/snapshot and exact source, supported command
and selection plan, and nonzero native discovery for every intended selection. An empty selection
is not a pass. Verify the runtime/tool versions and locked dependencies in the checkout that will
execute, including each selected route's install; another worktree's packages prove nothing here.
Missing prerequisites return a named setup gap before expensive execution.

Declare the owner of processes, worktrees, temporary data and result paths before launch. Preserve
source identity across isolation or copying, use per-run artifacts where needed, and retain raw
evidence through cleanup. Cleanup must verify owned resources are gone; it must not touch anyone
else's processes or shared services. Native proof uses authorized isolated scratch and reports
skips as missing proof, not passes. The adapter owns isolation and cancellation cleanup.

The session's shared FIFO, concurrency limits and host restrictions take priority over project
local scheduling exemptions, including slot-free Light. Use the supported queue and let a healthy
queued or quiet run continue. A Light label grants neither a bypass nor host access.

Memory belongs to the whole host: one runaway run can exhaust it and end every session on the
machine. Run each ad-hoc test, gate or probe under a hard cap with swap off:
`[env MSBUILDDISABLENODEREUSE=1 DOTNET_CLI_USE_MSBUILD_SERVER=0 UseSharedCompilation=false] systemd-run --user --scope --slice=<agent slice> -p MemoryMax=8G -p MemorySwapMax=0 -p OOMPolicy=continue timeout 3600 <cmd>`.
The bracketed env prefix applies to .NET commands; omit the brackets when using it. Use your
session's agent slice: the nearest `.slice` in `/proc/self/cgroup` within the user manager. On a
T3 host, `app-t3code-agents.slice` is an example; a nearer session slice takes precedence. Leave
out `--slice` where no agent slice exists. Each run has its own cap; concurrent runs share the
caller's slice budget. Give a focused probe `MemoryMax=4G` and a short timeout. Keep any host gate
lock before the command, outside the cap. Pass input that holds `$` through a script file, and
never scale an input upward uncapped. The testing facade caps its own operations the same way,
and `DYDO_MEMORY_MAX` may only lower its cap.

A cap hit is a finding to diagnose; nobody raises the cap to get past it. When the facade
survives, the hit is a `failed` row marked `memoryCapHit`. Otherwise the caller sees 137, or 143
when systemd stops a scope under its default `OOMPolicy=stop`, and the `journalctl --user` OOM line
confirms it. Behind `timeout`, a default-policy scope can even return 0; that race is why the
command sets `OOMPolicy=continue`. This ad-hoc command applies only where systemd exists.
On Windows the facade caps itself with `JOB_OBJECT_LIMIT_JOB_MEMORY` in its own nested Job object,
without restarting or killing itself or adding kill-on-close. The effective limit is the lower of
its target and the outer job's job-memory limit, when present; Windows enforces nested limits.
Its cap is `enforced`, with mechanism `windows job object`. Setup or query failure records
`unavailable` with the Windows error and one warning, and the operation proceeds.

The operation's `memoryCap` and every covered row record `memoryCapHitReporting`: `exact` on
Linux, `best-effort` on Windows. A delivered `JOB_OBJECT_MSG_JOB_MEMORY_LIMIT` on the facade's own
completion port makes that Windows row `failed`, exit 1, with `memoryCapHit: true` and
`memory cap hit (MemoryMax=<cap>): a finding; do not raise the cap`. Windows message delivery is
not guaranteed: a missing message proves nothing and never changes a failed row into a pass.
`peakJobMemory` records the job's cumulative `PeakJobMemoryUsed` at each row's end as diagnosis
only; neither a peak nor a child exit code establishes a hit. macOS and Linux without usable
systemd still record `unavailable` with a reason and warning; only deadlines bound those runs.

## Evidence and inherited failures

Each result names candidate/source identity, command and selection, environment/session, exit and
raw artifact location. Bind dirty inputs to their bytes; a HEAD label alone is not the tested tree.
Keep native output and producer/consumer receipts, including unavailable or deferred assurance.
Pending work has no invented success or numeric exit: preserve the runner's actual result.

Reuse evidence only for the exact candidate, selection and compatible environment when the gate
allows it. Final Heavy runs once per final candidate; a changed final tree (including a fix or
combined merge tree) requires fresh applicable final gates. New concerns and
distinct mandatory integration/release boundaries also require their specified reruns. Within one
gate run, deduplicate execution where the producer's contract proves both verdicts. Independent
review remains required. The reviewer and the captain accept the author's proof of a run on this
commit, and rerun it only if later changes put its result in doubt.

A failing result stays failed. Distinguish a change-caused defect from inherited debt, a fixture
fault or runner/environment failure with exact-candidate output and comparable base/source
evidence. An assertion that it was already broken is not attribution. Return the failure and
evidence to the captain; repair change-caused defects in scope. For inherited or infrastructure
failures, the accountable owner records disposition, separately routes repair or escalation, and
states which required gates remain blocked. Neither attribution nor filing a follow-up makes the
candidate green, waives a threshold, or authorizes unrelated repair work.
Flaky or unexplained failures require an accountable diagnosis and repair owner; they are not
an accepted final state.

## Ripple

Ripple supplements feature proof with cheap, high-value cross-feature detectors. Where supported,
the runner selects the deduplicated union of required feature tests and evidence-selected Ripple
members. Membership starts empty, admits only demonstrated value and excludes Heavy tests;
agents select features rather than hand-curating members. Empty or disabled Ripple gives zero
collateral protection and leaves feature proof mandatory.

Reward distinct, verified collateral product defects missed by feature proof and the other
members. Duplicate detectors of the same defect, flakes and infrastructure failures earn no
additional defect credit. Full CI supplies broad observations, including tests outside current
membership. Count opportunities only from eligible outside-feature observations: executed,
interpretable results with known change reach and comparable source/test versions. Required
own-feature executions earn neither detection credit nor a place in the opportunity denominator
or window. Repeated own-feature passes therefore cannot dilute or age out a prior collateral
catch; eligible outside-feature observations can affect the window. Missing, skipped or ambiguous
results are unknown, not passes; unresolved failures cannot establish that feature proof missed
the defect. No opportunity means no evidence of decay merely because time passed.

Selection values marginal catches per eligible opportunity relative to marginal runtime,
including added route overhead. A cost cap is a ceiling, not a target to fill. Numerical windows,
minimum samples, caps, catalogs and deployment belong to the project's proven mechanism.

When a project supports published membership, retain the actual list version/digest and source
used by each run. Bounded retrieval may use a valid compatible cache or disable Ripple, recording
the fallback reason and zero protection when disabled. Exact-version replay must report an
unavailable version rather than substitute another. This policy supplies no host service or
permission to deploy one.

## This repository

This repository's facade, its command grammar and its manifest are in
[Testing Facade](./testing-facade.md). What its rows measure on each stack and platform, and the
gate corrections on record, are in [Testing Measurements](./testing-measurements.md).

The shared `tdd` skill (`skills/engineering/tdd/`) teaches dydo's testing doctrine:
[DR 067](../project/decisions/067-what-tests-are-for.md) with its two accepted amendments. A change
to either keeps the other in line.

### Test Parallelism

xUnit assembly-wide parallelism is disabled in `DynaDocs.Tests`. Several code paths under test mutate process-global state - `Console.Out`/`Console.Error` capture, `ProcessUtils.IsProcessRunningOverride`, the working directory - so per-class isolation is not sufficient; running classes in parallel produces flakes that even an honest coverage report cannot see. The cost is roughly 50s of sequential overhead on a ~3:13 baseline, which we accept. If a single class genuinely benefits from internal parallelism, mark it with `[Collection(...)]` and opt that collection back in explicitly - but first verify it touches none of the shared statics above.

```csharp
// DynaDocs.Tests/AssemblyInfo.cs
[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)]
```

### .NET platform coverage

Moved to [Testing Measurements](./testing-measurements.md#net-platform-coverage).

### Dormant guard performance proofs

[Retired in 4.0.0](../project/changelog/2026/2026-12-23/dyd-892-retire-release-proof.md).

## Related

- [Testing Facade](./testing-facade.md) - this repository's facade, grammar and manifest
- [Testing Measurements](./testing-measurements.md) - what this repository measures
- [Coverage Tools](../reference/coverage-tools.md) - adapter commands, schemas and provenance
- [DR 048](../project/decisions/048-one-level-static-gates-certainly-wrong-no-escape-hatch.md) -
  one-level static gates, no escape hatch

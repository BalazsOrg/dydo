---
area: project
type: decision
status: accepted
date: 2026-09-05
accepted: 2026-09-05
participants: [balazs, Claude (Fable)]
applies: [dydo-easy-path]
---

# 048 - One-Level Static Gates: Certainly Wrong, No Escape Hatch

> **Amended 2026-11-18:** [the accepted amendment below](#amendment-2026-11-18---one-per-file-exception) makes DR 069 path (b) the only per-file exception to §1. The earlier text records the original rule.

> **Partially superseded by [067 - What Tests Are For](./067-what-tests-are-for.md)** for §3's Tests row clause *every non-trivial module has a test file*: a job-tag lint replaces it. The rest remains in force.

> **Partially superseded by [068 - The Gate Set: Mutation Over Coverage, Changed Files Only](./068-gate-set-mutation-over-coverage-changed-files-only.md)** for §3's gate set (the Coverage floor, HCRAP and Tests rows and the HCRAP note) and §4's per-project mutation thresholds; it amends §2, whose set the gates now check on changed files only, and the three amendments' coverage thresholds are no longer gates. §3's other rows stand. [DR 068's accepted 2026-11-18 amendment](./068-gate-set-mutation-over-coverage-changed-files-only.md#amendment-2026-11-18---the-runner-and-selected-tests) renames §2's runner to `code_check.py`, behind `dydo code-check`, and retains "all selected tests pass" as a gate. The rest remains in force.

> **Amended by [069 - File Token Limit](./069-file-token-limit.md)** for §3's "Not gated" note and the Consequences' rejection of file length as a gate: file size, in tokens, is now gated. Method length is untouched.

> **Amended 2026-12-09:** [the amendment below](#amendment-2026-12-09---coverage-is-a-metric) makes coverage a metric, not a gate. §1's and §2's coverage wording and the 2026-11-04 and 2026-11-05 amendments' measurement rules now place a report, never a gate. The earlier text records what was decided then.

Replaces the three-tier coverage system (T1/T2/T3 with CRAP thresholds 30/15/5) with one set of
static gates applied to every module of every stack, admitted by a single rule: a gate exists only
where a violation is certainly wrong, at a threshold where no exception would be accepted, with no
per-file suppression. Settled in the 2026-09-03 to 2026-09-05 co-think and measured against a private
downstream project rather than this repository; the measurements and the transition debt are parked
in Linear DYD-95, and project-specific detail stays there.

---

## Context

- [Testing Strategy](../../guides/testing-strategy.md) and [DR 009](./009-crap-per-method-metric.md)
  hold every module to a tier: line and branch floors plus `CRAP = CC² × (1 − cov)³ + CC` at 30, 15
  and 5. At full coverage CRAP equals cyclomatic complexity, so each tier is also a hard cyclomatic
  cap. Cyclomatic counts every `case`, so a fully covered 21-case reducer scores 25 and fails T2 with
  nothing left to cover; the only move the gate leaves is splitting a flat switch into helpers, which
  is worse code. Measured downstream, nineteen C# and TypeScript functions are flat but branchy (CC
  above 15, cognitive at or below 15) and would be forced apart by T2.
- Tiers are assigned per file by annotation and registry. The downstream project carries 179 T2 and
  24 T3 entries; this repository carries two T2. The tier is a judgment made once and rarely
  revisited, and T2 and T3 demand shape changes no reviewer would ask for.
- The downstream project's C# coverage has never included async methods: its Coverlet settings
  exclude `CompilerGeneratedAttribute`, which the compiler places on every async state machine, so
  Coverlet drops the body of every `async` method. The T2 and T3 figures were measured on the sync
  remainder. Recorded with evidence in Linear DYD-95.
- Agents iterate against a gate's error until it passes, so they find the cheapest fix far more
  reliably than people do. A gate is sound for agent-written code only when the cheapest way to
  satisfy it is the change actually wanted. Cyclomatic fails this test (split anywhere). Cognitive
  complexity passes it (remove nesting, extract the nested block). Coverage alone fails it (a test
  without assertions). Class-coupling counts fail it (hide ten types behind one facade).
- The gate is the first line, not the only one. Tests, mutation testing, independent review against
  the coding standards and the domain model, and the hardener hop carry "could be better". The gate
  carries "certainly wrong".

## Decision

### 1. Selection rule

A static gate is admitted only where a violation is certainly wrong, its threshold sits where no
exception would be accepted, and no per-file suppression exists. Path exclusions apply to code not
maintained here: vendored and minified libraries, generated files. Everything with a legitimate
exception is review territory, not a gate. *Amended 2026-09-17: this category is widened, for the
coverage thresholds alone, by the [Amendment](#amendment-2026-09-17) below.*

### 2. One level: universal policy, per-stack mechanism

Every module of every stack is held to the same set, with the one coverage-scoped exception the
[Amendment](#amendment-2026-09-17) below records. The tier registry, `@test-tier` annotations and
per-tier thresholds are removed. A stack that lacks a mechanism for a gate skips that gate and records
the gap in the project's testing guide; the gate is neither dropped elsewhere nor weakened to fit the
weakest stack.

dydo owns the rules, not the runners. Each project keeps its own `gap_check.py` and the small
producers that feed it, tuned to its stacks, built from the pattern this record and the Testing
Strategy describe. Setting the gate up, or opening the Issue that will, is a step of adopting dydo.

### 3. The gate set

| Gate | Threshold | C# | TypeScript | Python |
|---|---|---|---|---|
| Build invariants | warnings as errors, strict types | compiler and analyzers as configured | tsconfig strict | type checker as configured |
| Dead code | none: no unused locals, parameters, private members, exports or files | IDE0051, IDE0052, IDE0060 as errors | noUnusedLocals, noUnusedParameters, knip | ruff F401, F841, vulture |
| Tests | all pass; every non-trivial module has a test file | | | |
| Coverage floor | line ≥ 80%, branch ≥ 60% per module | Coverlet | Istanbul (LCOV) | coverage.py |
| HCRAP | `CC² × (1 − cov)³ + cognitive` ≤ 20 per method | gap_check, Roslyn walker | gap_check, TypeScript walker | gap_check, complexipy |
| Cognitive complexity | ≤ 20 per method, also at build time | Sonar S3776 as error | eslint-plugin-sonarjs cognitive-complexity | complexipy |
| Parameters | ≤ 7 per method or function; constructors excluded | gap_check, walker | gap_check, walker | gap_check, its own AST count |
| Nested ternary | none | Sonar S3358 | eslint no-nested-ternary | no mechanism; gap recorded |
| Duplication | no clone of at least 15 lines and 100 tokens | jscpd | jscpd | jscpd |
| Dependency cycles | none between namespaces or modules | NsDepCop or the architecture tests | dependency-cruiser | import-linter |

- **HCRAP**, hybrid CRAP, keeps CRAP's coverage term with cyclomatic complexity, because cyclomatic counts the
  paths coverage must reach, and replaces the floor with cognitive complexity, because the floor is
  what remains when tests are perfect and that is a readability question. At full coverage the score
  equals cognitive complexity, so its threshold is the cognitive threshold. A 21-case reducer at full
  coverage scores its cognitive value, 7. A six-deep nest at full coverage scores 21 and fails.
  Untested code is punished by the coverage term exactly as before. DR 009's per-method rule stands.
- **Cognitive complexity** follows SonarSource's definition: `switch` and `switch` expressions cost 1
  plus nesting and their cases are free; `if`, loops, `catch` and `?:` cost 1 plus nesting; `else`
  and `else if` cost a flat 1; a run of one boolean operator costs 1; lambdas and local functions
  raise nesting without cost. For TypeScript the mechanism must match SonarJS: each function is scored
  on its own control flow and reported separately, a React component is not charged for its
  callbacks, and `{a && b && <X/>}` chains inside JSX are exempt. A producer that charges components
  for their callbacks fails every React component downstream (121 functions instead of 31).
- **Threshold 20** was chosen after reading downstream code at 18 and 22. The 22 is a chain of
  thirteen guard clauses, nine at the top level and four inside one nested branch pair, plus a
  ternary and a catch; the gate's fix, extracting that pair, takes it to 12 and is a better shape.
  Denial by the gate changes shape; it does not make code worse. At 25 the gate would catch only
  code nobody defends; at 15 it catches code reviewers would pass.
- **Parameters** live in gap_check, fed by the C# and TypeScript walkers and by gap_check's own
  AST count for Python, because Sonar's S107 counts constructor parameters and cannot be told to
  skip them. Constructors are excluded because
  their count is dependency fan-in, and the cheapest fix is a facade that hides it.
- **Not gated**, by the selection rule: cyclomatic complexity on its own, method and file length,
  nesting depth (cognitive 20 already caps a chain at five levels), expression complexity,
  inheritance depth, class coupling, cohesion, maintainability index. They remain review lenses.

### 4. Mutation testing is the assurance layer, not a static gate

T3's intent, adversarial certainty on auth, crypto and billing paths, is carried by mutation score
and by the reviewer and inquisitor rubrics, not by a coverage tier. Mutation thresholds are set per
project as a separate gate; where they push coverage above the floor in practice, the system is
working.

### 5. The transition is the validation

When the new gates first run on an existing codebase, every failure is triaged against the selection
rule: code judged good as is means the gate or its threshold is wrong and is corrected; code judged
rightly caught is fixed. The triage is recorded per stack on the transition Project. The old tiers
passed code they never measured, so the failures the new gates surface are the true picture, not a
regression.

## Amendment 2026-09-17

Route 1 of a §5 triage, decided with the human: test tooling that drives an external host is treated
like embedded third-party source and is exempt from the coverage thresholds - line, branch and
HCRAP - and from nothing else. Two files, named exactly, no wildcard:

- `DynaDocs.Tests/HostCanaries/run-host-canaries.mjs`
- `DynaDocs.Tests/HostCanaries/openai-sse-provider.mjs`

This widens §1's "code not maintained here" by a fourth category and is the one exception to §2.
Both files remain full maintained sources: the `node` static row still measures them for ESLint
diagnostics, cognitive complexity, parameter counts, clone detection and knip accounting - the
Issue that recorded this amendment fixed two real `no-nested-ternary` findings in
`run-host-canaries.mjs` because that row runs.

The historical exemption required the driver's pure logic to be extracted into tested modules
and the driver itself to name a discovered native test file. The 4.0.0 purge deleted both drivers.
[DYD-1192](https://linear.app/bodnar-balazs/issue/DYD-1192) retires their conditional exemption
machinery; [DR 067 T5](./067-what-tests-are-for.md) owns the replacement job-tag rule.

This is a correction, not a waiver. Nothing in the measured source changes, the two paths are exact,
and adding a third file is another §5 triage to record, not a routine edit. Reach for it to shelter
a driver whose logic was never extracted, or widen it past the coverage thresholds, and it becomes
the escape hatch §1 refuses.

## Amendment 2026-11-04 — platform-scoped Python measurement

Balazs conditionally approved this amendment on 2026-11-04 (DYD-534), subject to fresh independent
review and full hosted Linux/Windows coverage proof on the candidate before merge. His note:
“in production the backend will be running on linux either way… I'm not sure if we should run anything on windows unless it's warranted.”
A project measures on Windows only when it ships code executing natively there, so a
Linux-deployed backend such as LC's needs no Windows coverage job.

DYD-518 implements that bounded selection. The policy stays line ≥ 80%, branch ≥ 60% per module and HCRAP ≤ 20 per
method. A native implementation is measured on the operating system where it executes. Linux
continues to measure every platform-neutral Python module and the neutral remainder of mixed
modules. Platform selection is measurement ownership, not an exclusion or coverage exemption.

`DynaDocs.Tests/coverage/python-platforms.json` records the selection explicitly: Linux owns
neutral code; named top-level native callables in `run_tests.py`, `windows_job.py` and
`skills/engineering/verify-dydo/scripts/owned_process.py` belong to Windows. Their spans include
nested callables, decorators and defaults. Every other point in those mixed modules remains
Linux-owned, including configuration, validation, orchestration and module initialization. Each
mixed source has a normalized UTF-8 SHA-256 pin, so changes require reviewing the selection again.
Missing sources or callables, source drift, missing selection and unsupported platforms fail closed.

Both hosted jobs run the whole Python suite with ordinary coverage.py and callable monitoring.
The consumer partitions the complete native line, branch and callable denominator by this
selection and applies the unchanged policy to each platform's portion of each module. A branch
belongs to the platform of its origin line; a module-initialization callable is partitioned by its
body points, retaining its full complexity scores on each measured portion. Static assurance is
unchanged and still measures every maintained source on each invocation.

Both gates must pass on the same clean PR candidate. Their receipts record all source hashes,
the selection hash and every point's owner. A dependent union check independently rebuilds the
Python target inventory, executable points, compiled callable bodies and source metrics from the
clean checkout matching the reports' commit. It recomputes source and selection hashes and owners,
checks each platform's actual points, callable bodies and unchanged policy, and rejects matching
omissions, altered ownership or different candidates. The union job runs even when a native leg
fails and explicitly fails unless both jobs pass. Native raw coverage and counters remain
in the artifacts; no point is discarded from the two-platform union. This amends measurement
placement under §2, without widening the September coverage exemption or changing any threshold.

## Amendment 2026-11-05 — platform-scoped .NET measurement

Balazs ratified this amendment on 2026-11-05
([DYD-649](https://linear.app/bodnar-balazs/issue/DYD-649)): the two-report hosted union, an
`ubuntu-24.04` full suite plus a `windows-latest` run of the selected tests, as
[DYD-558](https://linear.app/bodnar-balazs/issue/DYD-558) implements it in
[PR 268](https://github.com/BalazsOrg/dydo/pull/268).

This applies the 2026-11-04 principle to .NET: a project measures on Windows only when it ships
code that executes natively there. dydo ships the Windows statechart runtime: Job Object ownership,
kernel32 directory primitives and the Windows check and diagnosis paths. The policy is unchanged:
line ≥ 80% and branch ≥ 60% per module, and HCRAP ≤ 20 per method. Platform selection is
measurement ownership. It is not an exclusion or a coverage exemption.

`DynaDocs.Tests/coverage/dotnet-platforms.json` records the selection. Linux owns neutral code.
Named members belong to Windows, by their Roslyn member names, in `Commands/StatechartCommand.cs`,
`Services/Statechart/StatechartLifetime.cs`, `StatechartRunner.cs`, `WindowsStatechartFiles.cs`,
`WindowsStatechartJob.cs` and `WindowsStatechartLifetime.cs`. A point belongs to the member whose
emitted body owns it, so lambdas, local functions and field initializers stay with their member. A
branch belongs to the platform of its origin line, and a line claimed by both platforms is a
measurement error. Platform dispatch sites stay neutral and Linux-owned. Where a Windows arm sat
inside a neutral method, it becomes a behaviour-preserving named member so that it can be selected.
Each source has an SHA-256 pin with line endings normalized. A missing or drifted selection, a
missing source and an unsupported platform fail before a campaign starts; so does, on Windows, a
selected test not declared exactly once. A named member missing from the compiled source inventory
fails when the join is scoped, after the campaign.

Linux runs the full suite and measures every other point, including the neutral remainder of mixed
sources. Windows runs only the selection's fourteen named tests, seventeen cases with their theory
rows, which reach the Windows members. It passes only if every declared test runs, none fails or is
skipped, and no result falls outside the selection. Each of the fourteen needs at least one executed
result, with theory rows counting under their method. Linux already measures every point Windows
does not own, so a full Windows suite would measure nothing more. Both platforms keep the full native join as raw evidence and
apply the unchanged policy to their own portion.

One hosted job, `dotnet-coverage`, runs the gate on both platforms on the run's own commit,
`github.sha`, which on a pull request is the merge result, not the PR head: `ubuntu-24.04`
with the full suite and `windows-latest` with the selected tests. A dependent union check,
`dotnet-coverage-union`, requires both reports. It rejects a missing report, a failed, incomplete or
dirty gate, reports from different commits, a Windows receipt without its selected-test count and a
Linux receipt with one. It then rebuilds the clean commit's complete denominator on Linux: its own
build, PDB identities and AltCover instrumentation, with no suite and zero hits. It recomputes the
source and selection hashes and every owner, and requires each report to hold exactly its own
platform's lines, branches and callables under those hashes and owners, with callable facts matching
the rebuilt candidate. Matching omissions, altered ownership and a different selection therefore all
fail. Neither report alone establishes .NET coverage success. This amends measurement placement
under §2. It does not widen the September coverage exemption or change any threshold.

*Note 2026-11-06: Balazs ratified on 2026-11-06
([DYD-744](https://linear.app/bodnar-balazs/issue/DYD-744)) that hosted pull-request runs measure
the merge result, and receipts keep the PR head SHA. The 2026-11-05 text placed the gate on the PR
head. [DYD-717](https://linear.app/bodnar-balazs/issue/DYD-717) implements the change: every
`ci.yml` job checks out `github.sha`, and the preflight receipts record `pr_head_sha` and
`merge_ref_sha`.*

## Amendment 2026-11-18 - one per-file exception

**Status: accepted.** Approved by Balazs in
[DYD-1195 DECIDED, envoy 1](https://linear.app/bodnar-balazs/issue/DYD-1195#comment-fd543916-0ef1-4ce0-9f61-4ff8a5454b29).
Asked whether to amend §1 with DR 069 path (b) as the one exception requiring his blessing,
he answered, verbatim: "option 1".

§1's ban on per-file suppression stands except for
[DR 069](./069-file-token-limit.md) path (b), for the file-token gate only. An oversized authored
file goes through its own ticket, a council check and Balazs's blessing. This is the only per-file
exception; a PR cannot grant it to itself. The old coverage exemptions no longer exempt a gate,
because DR 068 removed the coverage thresholds as gates.

## Amendment 2026-12-09 - coverage is a metric

Balazs's ruling, relayed by the HRSI envoy on 2026-12-09 for
[DYD-2355](https://linear.app/bodnar-balazs/issue/DYD-2355):

> Coverage is a metric, not a gate. A gate decides pass or fail, and coverage no longer does that,
> so calling it a "coverage gate" is now misleading. His words: "In 4.0.0 we won't have that."
> Files a coverage tool can't measure (CSS, HTML, icons, JSON data) are not a problem either: being
> invisible to the tool is fine, and they don't count as failures.

[DR 068](./068-gate-set-mutation-over-coverage-changed-files-only.md) had already removed the
coverage thresholds as gates. This amendment removes the pass/fail meaning coverage kept here:

- §1's coverage wording, the category its 2026-09-17 note widens "for the coverage thresholds
  alone", and §2's "one coverage-scoped exception" describe a report. Neither exempts nor admits a
  gate.
- The 2026-11-04 amendment's "Both gates must pass on the same clean PR candidate", its union that
  "explicitly fails unless both jobs pass" and its unchanged policy applied to each platform's
  portion, and the 2026-11-05 amendment's union that "requires both reports", rejects "a failed,
  incomplete or dirty gate", fails matching omissions and holds that "Neither report alone
  establishes .NET coverage success", no longer decide pass or fail. Their measurement rules, the
  platform ownership, the source and selection pins, the same-commit check and the rebuilt
  partition, now place a report, never a gate. No coverage threshold applies to either portion.

The coordinator decided the following on
[DYD-2358](https://linear.app/bodnar-balazs/issue/DYD-2358) on 2026-12-09. Balazs may overrule any
of them:

1. The facade verb is `report coverage`. `gate coverage` stays a deprecated alias through 4.0.0.
   `gate static` and `gate mutation` are unchanged.
2. A coverage run exits 1 only when its own tests fail and exits 2 only when no report is
   produced. Unreached lines, unmeasurable files, inventory gaps and modules without points are
   notes, exit 0. The cognitive and parameter checks it repeated are dropped from it; `gate static`
   keeps them.
3. The manual Coverage workflow's union jobs keep the same-commit check and combine both platforms.
   A missing, partial or gapped report is a note. Only failed tests turn a job red.
4. The adopter note goes in a ticket-level changelog entry, and the release captain carries it into
   4.0.0's Upgrade steps.

§3's other rows stand, and the selected tests' pass requirement stands under DR 068's accepted
2026-11-18 amendment: a coverage run that fails is a test failure, not a coverage verdict.

## Consequences

- `gap_check.py` in each project: one threshold set; HCRAP replaces classic CRAP; per-method
  cognitive complexity and parameter counts come from per-stack producers (a Roslyn walker of about
  110 lines, a TypeScript walker mirroring SonarJS of about 130 lines, complexipy JSON); the tier
  registry, the annotations and `TIER_THRESHOLDS` go.
- Build-time analyzers per stack: SonarAnalyzer.CSharp with S3776 and S3358 as errors and every
  other rule off; eslint-plugin-sonarjs cognitive-complexity and ESLint's own no-nested-ternary;
  complexipy with
  `--max-complexity-allowed 20`; jscpd in every gate run.
- The measured failure counts at adoption live on DYD-95, not here. Per stack and gate they range
  from zero to the mid twenties, and the largest single family is one duplicated worker skeleton.
- Downstream transition Project, first Issues in order: the coverage settings fix and re-baseline
  (DYD-95); the producers; the gate swap; failure triage per stack; jscpd; dependency cycles;
  mutation thresholds. Mutation testing for the former T3 paths in C# is transition debt, carried on
  DYD-95 until it lands.
- Rejected: keeping the tiers; classic CRAP at 15 (forces the reducer split); "fail only if both
  gates fail" (passes a fully covered six-deep nest and passes untested code); modified cyclomatic
  inside CRAP (under-penalises an untested switch); Sonar S107 for parameters (counts constructors);
  method and file length as gates (legitimate exceptions exist); shipping the producers with dydo
  (the rules are universal, the runners are per project).

## Supersedes and amends

- Supersedes the three-tier system in [Testing Strategy](../../guides/testing-strategy.md) and in
  [Coverage Tools](../../reference/coverage-tools.md).
- Keeps [DR 009](./009-crap-per-method-metric.md): per-method max complexity, now applied inside
  HCRAP.

## Affects

- [Testing Strategy](../../guides/testing-strategy.md): rewritten around the one level.
- [Coverage Tools](../../reference/coverage-tools.md): tier table, annotation and registry sections go.
- `Templates/coding-standards.template.md`: the shipped tier table and CRAP paragraph are replaced by
  the gate set, so downstream projects compile the new policy.
- `Templates/skill-hardener.template.md` and [Control Flow](../../understand/control-flow.md): the
  hardener measures HCRAP against the one threshold, not "against the tier".
- [Glossary](../../glossary.md): HCRAP is defined there.
- `DynaDocs.Tests/coverage/gap_check.py` and each downstream project's copy: as in Consequences.
- [Getting Started](../../guides/getting-started.md): setting up the gate for the project's stacks,
  or opening the Issue that will, becomes a step of adopting dydo.
- Linear DYD-95: the ark for the measurements and the transition debt until the downstream
  transition Project exists.

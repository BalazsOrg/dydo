---
area: project
type: reference
---

# DYD-3330 — Stack record tests

[DYD-3318](https://linear.app/bodnar-balazs/issue/DYD-3318) chose the shipped roots.
The [DYD-1734 method](./dyd-1734-guard-hook-rebuild.md) applies to two member-order suites,
four ESLint modules and two CLI suites. Base `dd38a63e2a886299ff5c64207d899882bed7fc05`
has tree `a4aef11624071e7ad7d6991899e90754a95a1d04`. One explicit `git rm` and commit
`0063a7f0549bde9f7ee387cec3c7b71e9a017de5` removed exactly those eight files. All seven
nested fixture files stayed in place. The first spec pass passed 36 Node cases and two
.NET tests before the trap pass read the eight files from the wipe's parent.

This is the writer's record. **Red checks are incomplete.** No CI demonstration,
independent verdict or landing is claimed.

## What the boundary cases cover

| Promise | Observable result |
| --- | --- |
| [.NET record](../../reference/stacks/dotnet.md), DYD-3283 | The record and scaffold agree. An adopter copies its settings and runs its format command. Kind, accessibility, constants and static members move to the stated positions. Independent static and instance initializers can cross. A safe move still applies alongside a withheld move in one type, as the record specifies. |
| Initializer order and barriers | Exact resulting files keep field, event and auto-property order in each sequence. Region and preprocessor barriers stay intact. A second invocation with `--verify-no-changes` must fail with the expected file and SA1201 or SA1202 for each withheld move. |
| [DYD-3287](https://linear.app/bodnar-balazs/issue/DYD-3287) | The same runner sees a stalled formatter with a live worker, times out, stops the tree, waits for exit and reports stdout and stderr. The worker must stop before its own deadline and its directory must be removable. |
| [DR 075 §3](../decisions/075-what-dydo-ships-stack-records-lint-packages-and-hooks.md), DYD-3000 | The package entry's recommended config enforces every shipped rule at error. Plain JS gets a stepdown fix without registering a sorter. npm's offline dry run includes both mapped commands and the public entry and types, excluding fixtures, tests and Steiger config. |
| [TypeScript record](../../reference/stacks/typescript.md), DYD-1612, DYD-2998 | ESLint runs the published guard around Perfectionist. Check each offered edit, the complete fix, retained errors and repeat stability. Static and instance initialization and constructor and prototype keys each retain their own order. Private names, signatures, independent groups and deferred callbacks have positive cases. |
| Stepdown | Callers precede shared helpers, recursive groups stay together, and a possible early read gives an error without a fix. Inspect complete edits and repeat stability. |
| Structure in both records | Real commands consume Git subtrees or NUL inventories. Check all named catch-alls, ancestors, whole-name case folding, deduplication, 15 versus 16 direct sources, every recorded suffix and exclusion, root-relative shared and generated, and exits 0, 1 and 2. |
| Frontend placement | Both entry points scan concept folders. Clean scans are silent, exact `__tests__` directories and linked directories are skipped, misplaced tests and specs are named, unfamiliar suffixes count, missing roots and wrong arity have different exits. |

## Trap pass and cuts

| Old protection | Disposition |
| --- | --- |
| Existing trait order without kind, DYD-3286 | Keep the exact existing line below which adopters paste the settings. Isolate the static initializer inversion so another ordering failure cannot mask it. |
| Timeout under a linked temp root, DYD-3293 | Keep live-child evidence. The test observes the specific worker by PID independently of the spelling of its working directory. Drop the Linux-only scan of every process and the platform skip. The linked-root proof remains stopped. |
| Class edits | Keep setter, factory, spread, conversion, helper and exported-collection inputs as lint text. Keep TSX, comments, omitted semicolons, visibility, accessor, computed key, decorator, duplicate, dependency, directive and unconfigured-sort cases. A third-party sorter at the published adapter boundary supplies reversed, lost, altered, repeated, malformed and conflicting edits plus a valid twin. |
| Class reflection and ordering combinations | The four sequence cases cover the same key inversions without executing user snippets. No array-specific effect analysis is assumed. The old runtime log comparison is outside this proof under the existing class-runtime stop. |
| Stepdown | Keep callback order, alias and ASI, overload documentation, type-only and shadowed names, returning a function versus invoking it, reassignment, early reads, hoisting, merged declarations, directives and hazardous advice. Literal expected modules replace comparisons with the old program's execution. |
| Plugin factory and synthetic context | Drop internal object identity and factory wiring checks. The public entry, recommended severity, live fixes and unconfigured-sort refusal cover the adopter's contract. The package check keeps both exact bin mappings. |
| Structure | Keep installed versus checkout usage (DYD-3006), selected-folder depth (DYD-2980/2990), nested output trees (DYD-2982) and malformed empty records (DYD-2983). Placement's clean and misplaced examples run through both commands. |

The [Python record](../../reference/stacks/python.md) names no tool. Third-party rule
selection, Steiger and lint speed budgets belong to stack adoption and performance checks.
The typed consumer belongs to DYD-3243, workflow discovery and the hosted demonstration
to DYD-3284, and broader release packaging to DYD-3000. No other test root changed.

## Local results

Linux, Node 26.13.0 and .NET SDK 11.0.101 targeting net10.0. The frozen coverage install
used pnpm 12.16.1 with scripts disabled. The .NET build used the repository's existing
packages. The runner commands were

```sh
dotnet test DynaDocs.Tests/DynaDocs.Tests.csproj --filter FullyQualifiedName~DynaDocs.Tests.StackRecords --no-restore
node --test lint/eslint-plugin-dydo/test/*.test.mjs lint/structure/check-structure.test.mjs tools/frontend-test-placement/__tests__/check.test.mjs
```

The baseline used the same .NET filter with `--no-build` after discovery built the
assembly. Node received all six paths explicitly. These are individual runner durations,
excluding queue time and the outer build. Different restore work, host load and splitting
loop bodies into separately reported cases preclude a speed or coverage claim.

| Selection | Before | After |
| --- | --- | --- |
| .NET | 3 passed in 21 s | 3 passed in 20 s |
| Node | 43 passed in 1,126.63 ms | 108 passed in 830.21 ms |
| Test source | 8 files, 1,037 lines | 8 files, 848 lines |

No skips or failures in those measurements. The first expanded stepdown run also caught
a test error. A warning that a declaration cannot move independently is valid. The general
check now rejects instructions to move it, and the original early-read case separately
rejects any suggestion to move it by hand.

## Red checks

All changes below were temporary in the new test code. No shipped rule, stack record,
workflow or runner was edited. The .NET runs used the filter above. The package control
used `node --test lint/eslint-plugin-dydo/test/package.test.mjs`.

| Control | Observed failure |
| --- | --- |
| Drop memberKindOrder from copied settings | The event moved above the auto-property in Instance. |
| Drop elementOrder above the existing unsafe trait choice | Initially Kind failed first. After isolating Sequence, the public second field moved above the private first field. |
| Drop SA1203 alone | The variable remained ahead of the constant. |
| Omit the four explicit SA1201–1204 severities together | Six source mismatches across eleven examples, including all four safe fixes, Independent and the safe move inside Sequence. |
| Omit stderr, then separately stdout from the timeout report | Missing “waiting for packages”, then missing “restoring with” and the live worker ID. Tree termination stayed active. |
| Read the historical npm manifest at `f6d74816a` for the bin assertion | One failed, actual bin undefined where both mappings were required. No rule ran in this control. |

The first two .NET control batches each failed three tests. The last failed two and
passed the unchanged timeout case. Restored results are above. These checks do not prove
every path. No rule fault was introduced into ordering, placement or structure, and the
plugin's recommended wiring was not mutated. The DYD-3284 deliberate failure and YAML
check remain stopped. No class runtime or generated-graph probe, linked-temp timeout
mutation, or weakening of process termination ran. Windows, full suites, hosted CI and
independent review remain outstanding.

## Isolation

The focused commands launch no containers, browsers or development services. Heavy work
ran through the shared gate lock in an 8 GiB scope with swap disabled. Node used a
4 GiB scope. Fresh homes and caches were private to this run. The adapter that creates
another checkout was outside the ticket's permitted launch paths.

The formatter gets a resolved scratch root, its own build and NuGet files, fresh
package directories and an allowlisted child environment with build servers disabled.
It needs NuGet connectivity for the existing StyleCop package. The finite stand-in
publishes its worker ID before waiting. The test checks liveness before the timeout
and verifies termination before cleanup. The CLI cases use explicit working directories
and bounded launches. Git reads tracked paths without inherited Git overrides. npm
uses a disposable home and no install scripts. The placement link and target both live
in the same disposable folder. No fixture directories remained after verification.

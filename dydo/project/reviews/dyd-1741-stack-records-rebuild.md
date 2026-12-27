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

That candidate is `6a03dca27e2267c4bf348bd0d24f4f1b44e20489`. On 26 December it was merged onto
`feature/dydo-4-0-1` at `919896f2ec1a724ebd5ceb9743b709b7ffaba656` (merge `c628451e8`), and its open red checks
were run. This is the writers' record. It claims no independent verdict and no landing.

## What the target changed meanwhile

| Change in the target | In the rebuilt suite |
| --- | --- |
| DYD-4252, a `git.exe` in the checked repository ran instead of the installed git | Ported. Runs on Windows only. |
| DYD-4282, git ran the file monitor named in the checked repository's config | Ported, one test for the worktree and one for `--source-root`. The old test did both in one. |
| DYD-4283, git ran the fetch program named in the checked repository's config | Ported, with the refusal of an incomplete listing. |
| DYD-4242, the .NET expectation held Windows line ends when the checkout did | Covered. Expected files are built with `\n`, and the result is normalised before the comparison. |
| DYD-3706, the two classes no fix touches stand once in the test source | Covered. The rebuilt test source no longer holds the two classes. |

The three ported tests build their repositories with the host's Git configuration and `GIT_*` variables shut out, as
the rest of the suite does. The old ones used the host's. The file monitor and the fetch program they configure are
`touch ran;`, which Git runs inside the repository. The old text held the temp folder's path, which an apostrophe
could break out of its quotes, so a file could land outside (DYD-4912).

## What the boundary cases cover

| Promise | Observable result |
| --- | --- |
| [.NET record](../../reference/stacks/dotnet.md), DYD-3283 | The record and scaffold agree. An adopter copies its settings and runs its format command. Kind, accessibility, constants and static members move to the stated positions. Independent static and instance initializers can cross. A safe move still applies alongside a withheld move in one type, as the record specifies. |
| Initializer order and barriers | Exact resulting files keep field, event and auto-property order in each sequence. Region and preprocessor barriers stay intact. A second invocation with `--verify-no-changes` must fail with the expected file and SA1201 or SA1202 for each withheld move. |
| [DYD-3287](https://linear.app/bodnar-balazs/issue/DYD-3287) | The same runner sees a stalled formatter with a live worker, times out, stops the tree, waits for exit and reports stdout and stderr. The worker must stop before its own deadline and its directory must be removable. |
| [DR 075 §3](../decisions/075-what-dydo-ships-stack-records-lint-packages-and-hooks.md), DYD-3000 | The package entry's recommended config enforces every shipped rule at error. Plain JS gets a stepdown fix without registering a sorter. npm's offline dry run includes both mapped commands and the public entry and types, excluding fixtures, tests and Steiger config. |
| [TypeScript record](../../reference/stacks/typescript.md), DYD-1612, DYD-2998 | ESLint runs the published guard around Perfectionist. Check each offered edit, the complete fix, retained errors and repeat stability. Static and instance initialization and constructor and prototype keys each retain their own order. Private names, signatures, independent groups and deferred callbacks have positive cases. |
| Stepdown | Callers precede shared helpers, recursive groups stay together, and a possible early read gives an error without a fix. Inspect complete edits and repeat stability. |
| Structure in both records | Real commands consume Git subtrees or NUL inventories. Check all named catch-alls, `Shared` at the root in backend mode only, ancestors, whole-name case folding, deduplication, 15 versus 16 direct sources, every recorded suffix and exclusion, root-relative shared and generated, that untracked files do not count with or without `--source-root`, and exits 0, 1 and 2. |
| Frontend placement | Both entry points scan concept folders. Clean scans are silent, exact `__tests__` directories and linked directories are skipped, misplaced tests and specs are named, unfamiliar suffixes count, missing roots and wrong arity have different exits. |

## Trap pass and cuts

| Old protection | Disposition |
| --- | --- |
| Existing trait order without kind, DYD-3286 | Keep the exact existing line below which adopters paste the settings. Isolate the static initializer inversion so another ordering failure cannot mask it. |
| Timeout under a linked temp root, DYD-3293 | Keep live-child evidence. The test observes the specific worker by PID independently of the spelling of its working directory. Drop the Linux-only scan of every process and the platform skip. The linked-root proof remains stopped. |
| Class edits | Keep setter, factory, spread, conversion, helper and exported-collection inputs as lint text. Keep TSX, comments, omitted semicolons, visibility, accessor, computed key, decorator, duplicate, dependency, directive and unconfigured-sort cases. A third-party sorter at the published adapter boundary supplies reversed, lost, altered, repeated, malformed and conflicting edits plus a valid twin. |
| Class reflection and ordering combinations | The four sequence cases cover the same key inversions without executing user snippets. No array-specific effect analysis is assumed. The old runtime log comparison is outside this proof under the existing class-runtime stop. |
| Stepdown | Keep callback order, alias and ASI, overload documentation, type-only names, a name shadowed by a parameter, returning a function versus invoking it, reassignment, early reads, hoisting, merged declarations, directives and hazardous advice. Literal expected modules replace comparisons with the old program's execution. |
| Plugin factory and synthetic context | Drop internal object identity and factory wiring checks. The public entry, recommended severity, live fixes and unconfigured-sort refusal cover the adopter's contract. The package check keeps both exact bin mappings. |
| Structure | Keep installed versus checkout usage (DYD-3006), selected-folder depth (DYD-2980/2990), nested output trees (DYD-2982) and malformed empty records (DYD-2983). Placement's clean and misplaced examples run through both commands. |

The [Python record](../../reference/stacks/python.md) names no tool. Third-party rule
selection, Steiger and lint speed budgets belong to stack adoption and performance checks.
The typed consumer belongs to DYD-3243, workflow discovery and the hosted demonstration
to DYD-3284, and broader release packaging to DYD-3000. No other test root changed.

## Local results

Linux, Node 26.13.0, .NET SDK 11.0.101 targeting net10.0, and pnpm 12.25.1 for
`pnpm install --frozen-lockfile` in `DynaDocs.Tests/coverage`. The Node numbers are from `b34293ddd`, the
full .NET suite from `0d679d30c`. The .NET test files have not changed since.

| Command | Result |
| --- | --- |
| `node DynaDocs.Tests/coverage/node_tests.cjs` | 439 tests, 431 passed, 0 failed, 8 skipped because they need Windows, 15.0 s |
| `node --test` with the six rebuilt files | 118 tests, 117 passed, 0 failed, 1 skipped (DYD-4252, Windows only), 3.2 s |
| `dotnet test` with `--filter FullyQualifiedName~DynaDocs.Tests.StackRecords` | 3 passed, before the first plant and after the last. The tests took 4 s, 12 s and 12 s in the last run |
| `DynaDocs.Tests/coverage/run_tests.py`, the full .NET suite | 7,098 tests, 7,049 passed, 0 failed, 49 skipped, 15 m 17 s, from a clean checkout |

| | Before the rebuild | Candidate `6a03dca27` | Now |
| --- | --- | --- | --- |
| Node tests | 43 in 1.1 s, and 3 more in the target since | 108 in 0.8 s | 118 in 3.2 s |
| .NET tests | 3 in 21 s | 3 in 20 s | 3, each 4 to 12 s |
| Test source, 8 files | 1,037 lines | 848 lines | 937 lines |

Host load differed between the runs, and loop bodies became separate tests, so the numbers support no claim about
speed or coverage.

## Red checks

Every test that runs on Linux turned red under at least one planted fault, for the reason its job tag names.
[The plants page](./dyd-1741-stack-records-rebuild-plants.md) lists each fault and what it reddened. A driver, kept out of the
repository and posted on DYD-3330 with the exact edits, applied one fault at a time to the shipped rule, command,
manifest or record, ran that suite, and restored the original bytes. All suites were green before the first plant
and after the last, and the worktree was clean.

The first pass left faults unnoticed, and three of them were gaps in the tests. Each has a case now.

- `Shared` at the source root could stop being a backend catch-all.
- A call to a parameter that shares a function's name could count as a call to that function.
- The constructor or a private method could count as a prototype key, which withholds a safe class fix.

The first review found two more (DYD-4913). Untracked files were tested without `--source-root` only (S19-root), and
no row used an `eslint-disable` comment, which `--fix` could then part from its line (D23, C32). It also found that a
space or an apostrophe in the temp path hid the faults of DYD-4282 and DYD-4283. With `TMPDIR` ending in `my tmp` and in
`it's o'k`, S26 and S27 now turn the same tests red as in a plain folder, and nothing is written outside the repository.

**Two guards for one fault.** In five places the product holds two independent checks, so removing one leaves the
test green. The plant removes both: a reported dependency and the initializer order (C12), unstable sort settings and
the initializer order (C22), a repeated and a lost member (C26), a directive and a comment between members (C31),
the scope check around `eval` and the executable-code check (D05). Git's two switches against fetching (S27) were
removed together as well.

**Not shown red**

- The DYD-4252 test, which runs on Windows only. The original was written red on hosted Windows (`5373beca3`). The
  ported copy has not run there yet.
- The placement checker missing one of its two name markers, and a class guard that never offers a fix. These are the
  two faults of DYD-3284's stopped demonstration. The tests that would catch them are red under other faults: P01 to
  P03, P06 and P10 for placement, C06 to C11, C13, C15, C28 and C30 for the class fixes.

**Stopped earlier and still unrun**

- DYD-3284's deliberate failure, and its YAML check. `node_tests.cjs` never ran with a fault in place.
- The class runtime and generated-graph probes of DYD-2975. The class sources are linted as text and never executed.
- The timeout experiment under a linked temp folder. N11 stops only the formatter, in an ordinary temp folder.

No red check needed one of these to be complete. Hosted CI and the independent review are outside this record.

**Windows: look at these in the next release trial**

- **The six Node files.** No pull request runs them on Windows. The `validation` job of `release.yml` does, and a failure
  there stops the release. None of the rebuilt files has been through it yet, the DYD-4252 test included.
- **The timeout test's Windows half** has never run. The old test skipped outside Linux. The new one starts a PowerShell
  stand-in with a 4 s limit, and the hosted Windows .NET job does not select it.
- **The member-order fixture** passes `ProgramFiles` to the formatter but not `ProgramData`. DYD-4242 found that NuGet
  needs such folders on Windows, so these two tests may fail there. This is not shown either way.

## Isolation

The focused commands launch no containers, browsers or development services. The .NET work
ran through the shared gate lock in an 8 GiB scope with swap disabled. The full suite ran from a
separate clean checkout, so no plant could reach it.

The formatter gets a resolved scratch root, its own build and NuGet files, fresh
package directories and an allowlisted child environment with build servers disabled.
It needs NuGet connectivity for the existing StyleCop package. The finite stand-in
publishes its worker ID before waiting. The test checks liveness before the timeout
and verifies termination before cleanup. The CLI cases use explicit working directories
and bounded launches. Git reads tracked paths without inherited Git overrides. npm
uses a disposable home and no install scripts. The placement link and target both live
in the same disposable folder. The structure traps build their repositories in a resolved temp
folder that is never the filesystem root, and delete them afterwards.

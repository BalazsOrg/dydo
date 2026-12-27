---
area: project
type: reference
---

# DYD-3330 - The stack-record rebuild's plants

The plants of [the stack-record rebuild](./dyd-1741-stack-records-rebuild.md), which says how they ran and which
faults were left out. Each row is one temporary fault, the tests it turned red of those run, and the first of them.

## Structure

Planted in `dydo-check-structure.mjs`.

| Plant | What was broken | Red | First red test |
|---|---|---|---|
| S01 | the limit is 16 | 3/24 | backend accepts 15 and reports the 16th direct source |
| S02 | the limit is 14 | 2/24 | backend accepts 15 and reports the 16th direct source |
| S03-ts | .ts files do not count | 2/24 | frontend accepts 15 and reports the 16th direct source |
| S03-tsx | .tsx files do not count | 1/24 | frontend accepts 15 and reports the 16th direct source |
| S03-mts | .mts files do not count | 1/24 | frontend accepts 15 and reports the 16th direct source |
| S03-mjs | .mjs files do not count | 1/24 | frontend accepts 15 and reports the 16th direct source |
| S03-css | .css files do not count | 1/24 | frontend accepts 15 and reports the 16th direct source |
| S04-cs | .cs files do not count | 1/24 | backend accepts 15 and reports the 16th direct source |
| S05-test | test files count | 1/24 | frontend accepts 15 and reports the 16th direct source |
| S05-spec | spec files count | 1/24 | frontend accepts 15 and reports the 16th direct source |
| S06-bin | bin/ is not skipped | 1/24 | backend accepts 15 and reports the 16th direct source |
| S06-obj | obj/ is not skipped | 1/24 | backend accepts 15 and reports the 16th direct source |
| S06-migrations | migrations/ is not skipped | 1/24 | backend accepts 15 and reports the 16th direct source |
| S06-tests | `__tests__/` is not skipped | 1/24 | frontend accepts 15 and reports the 16th direct source |
| S06-mocks | `__mocks__/` is not skipped | 1/24 | frontend accepts 15 and reports the 16th direct source |
| S07-services | services is not a catch-all | 2/24 | backend reports every catch-all ancestor and permits more specific names |
| S07-helpers | helpers is not a catch-all | 2/24 | backend reports every catch-all ancestor and permits more specific names |
| S07-utils | utils is not a catch-all | 5/24 | backend reports every catch-all ancestor and permits more specific names |
| S07-common | common is not a catch-all | 2/24 | backend reports every catch-all ancestor and permits more specific names |
| S07-misc | misc is not a catch-all | 2/24 | backend reports every catch-all ancestor and permits more specific names |
| S07-interfaces | interfaces is not a catch-all | 1/24 | backend reports every catch-all ancestor and permits more specific names |
| S07-utilities | utilities is not a catch-all | 1/24 | backend reports every catch-all ancestor and permits more specific names |
| S07-extensions | extensions is not a catch-all | 1/24 | backend reports every catch-all ancestor and permits more specific names |
| S07-exceptions | exceptions is not a catch-all | 1/24 | backend reports every catch-all ancestor and permits more specific names |
| S07-shared | shared is not a catch-all | 1/24 | backend reports a shared folder at the source root |
| S07-util | util is not a catch-all | 1/24 | frontend reports every catch-all ancestor and permits more specific names |
| S07-components | components is not a catch-all | 1/24 | frontend reports every catch-all ancestor and permits more specific names |
| S07-hooks | hooks is not a catch-all | 1/24 | frontend reports every catch-all ancestor and permits more specific names |
| S07-types | types is not a catch-all | 1/24 | frontend reports every catch-all ancestor and permits more specific names |
| S07-primitives | primitives is not a catch-all | 1/24 | frontend reports every catch-all ancestor and permits more specific names |
| S07-sections | sections is not a catch-all | 1/24 | frontend reports every catch-all ancestor and permits more specific names |
| S07-constants | constants is not a catch-all | 1/24 | frontend reports every catch-all ancestor and permits more specific names |
| S08 | folder names match case-sensitively | 3/24 | backend reports every catch-all ancestor and permits more specific names |
| S09 | a longer name that starts with a catch-all is reported | 2/24 | backend reports every catch-all ancestor and permits more specific names |
| S10 | only the folder that holds the file is checked, not its ancestors | 2/24 | backend reports every catch-all ancestor and permits more specific names |
| S11 | nested shared folders pass in frontend mode | 2/24 | frontend reports every catch-all ancestor and permits more specific names |
| S12 | shared at the source root is reported | 2/24 | only the source root owns a generated output tree |
| S13 | DYD-2982: generated is skipped at any depth | 2/24 | only the source root owns a generated output tree |
| S14 | generated at the source root is checked | 2/24 | only the source root owns a generated output tree |
| S15 | DYD-2980/2990: a selected subtree is listed relative to itself | 1/24 | Git paths are relative to the selected root, or to the checkout by default |
| S16 | default paths are relative to the selected folder, not the worktree | 1/24 | Git paths are relative to the selected root, or to the checkout by default |
| S17 | a folder beside the source root is accepted | 1/24 | Git paths are relative to the selected root, or to the checkout by default |
| S18 | the folder above the source root is accepted | 1/24 | reject ["frontend",".","--source-root","fixtures"] with "" |
| S19 | untracked files count | 1/24 | a folder is reported once Git tracks a file in it, for the worktree |
| S19-root | untracked files count with --source-root | 1/24 | a folder is reported once Git tracks a file in it, for a source root |
| S20 | DYD-3006: the installed command points to the checkout script | 1/24 | usage points back to dydo-check-structure |
| S21 | the checkout script points to the installed command | 1/24 | usage points back to node lint/structure/check-structure.mjs |
| S22 | DYD-2983: empty records are accepted | 5/24 | reject an empty record in "\u0000\u0000" |
| S23 | an empty inventory is accepted | 1/24 | reject ["backend","-"] with "" |
| S24 | an unterminated inventory is accepted | 1/24 | reject ["frontend","-"] with "cart.ts" |
| S25 | an unknown mode falls back to frontend | 1/24 | reject ["unknown","-"] with "x\u0000" |
| S26 | DYD-4282: the configured file monitor is not turned off | 2/24 | a file monitor named in the checked repository's git config does not ru... |
| S27 | DYD-4283: git may fetch a missing object | 1/24 | a program named for fetching in the checked repository's git config doe... |
| S28 | DYD-4283: a listing git left incomplete is accepted | 1/24 | a program named for fetching in the checked repository's git config doe... |

## Frontend placement

Planted in `dydo-check-test-placement.mjs`, `check.mjs`.

| Plant | What was broken | Red | First red test |
|---|---|---|---|
| P01 | a folder whose name only starts with `__tests__` is skipped | 2/5 | checkout accepts concept tests silently and names every misplaced test ... |
| P02 | `__tests__` is scanned like any folder | 2/5 | checkout accepts concept tests silently and names every misplaced test ... |
| P03 | the scan does not recurse | 2/5 | checkout accepts concept tests silently and names every misplaced test ... |
| P04 | linked directories are followed | 1/5 | a linked directory is outside the scan and an unfamiliar extension stil... |
| P05 | only the extensions runners know count | 1/5 | a linked directory is outside the scan and an unfamiliar extension stil... |
| P06 | misplaced files leave exit 0 | 3/5 | checkout accepts concept tests silently and names every misplaced test ... |
| P07 | extra arguments are ignored | 2/5 | checkout distinguishes usage from a missing scan root |
| P08 | a usage error exits 1 | 2/5 | checkout distinguishes usage from a missing scan root |
| P09 | a missing root counts as clean | 2/5 | checkout distinguishes usage from a missing scan root |
| P10 | a clean scan prints | 3/5 | checkout accepts concept tests silently and names every misplaced test ... |
| P11 | the checkout entry point runs nothing | 2/5 | checkout accepts concept tests silently and names every misplaced test ... |

## Class member order

Planted in `class-member-order.mjs`, `order-safety.mjs`.

| Plant | What was broken | Red | First red test |
|---|---|---|---|
| C01 | prototype and constructor key order is not checked | 23/55 | keep the diagnostic and withhold the fix for prototype keys |
| C02 | initializer order is not checked | 3/55 | reject a sorter proposal moving static { log() } ahead of static x = 1; |
| C03 | static blocks are outside the static sequence | 2/55 | reject a sorter proposal moving static { log() } ahead of static x = 1; |
| C04 | accessors keep only their initializer order | 2/55 | keep the diagnostic and withhold the fix for constructor keys |
| C05 | accessors keep only their key order | 3/55 | reject a sorter proposal moving static accessor y = 2; ahead of static ... |
| C06 | a private accessor counts as a prototype key | 1/55 | apply a stable class fix for private accessor |
| C07 | the constructor counts as a prototype key | 1/55 | apply a stable class fix for constructor and private method |
| C08 | a private method counts as a prototype key | 1/55 | apply a stable class fix for constructor and private method |
| C09 | an index signature stops the fix | 1/55 | apply a stable class fix for erased signature |
| C10 | static and instance members share one sequence | 3/55 | apply a stable class fix for independent constructor and prototype keys |
| C11 | fields and methods share one sequence | 5/55 | apply a stable class fix for non-alphabetic peers |
| C12 | neither a reported dependency nor the initializer order stops the fix | 6/55 | keep the diagnostic and withhold the fix for instance initializer depen... |
| C13 | DYD-2989: an added semicolon stops the fix | 1/55 | a deferred callback can cross methods without a source semicolon |
| C14 | DYD-3230: a comment between members is ignored | 1/55 | keep the commented field in place and identify the misplaced member |
| C15 | DYD-3007: the edited class is parsed without its file name | 1/55 | the TSX parser accepts the stable callback move and rejects the key inv... |
| C16 | class decorators are ignored | 1/55 | withhold all fixes for @decorate class C { run() {} x = 1; } |
| C17 | member decorators are ignored | 1/55 | withhold all fixes for class C { @mark run() {} @mark x = 1; } |
| C18 | parameter decorators are ignored | 1/55 | withhold all fixes for class C { run(@mark n: number) {} x = 1; } |
| C19 | computed keys are ignored | 1/55 | withhold all fixes for class C { [key()]() {} static [key()] = 2; } |
| C20 | duplicate keys are ignored | 1/55 | withhold all fixes for class C { get read() { return 1 } static make() ... |
| C21 | scoped directives are ignored | 2/55 | withhold all fixes for // @ts-ignore reason\nclass C { run() {} x = 1; } |
| C22 | unstable sort settings are trusted and the initializer order is not checked | 4/55 | unconfigured sort-classes can report but cannot fix |
| C23 | only the first of several edits is checked | 1/55 | withhold the entire proposal x = 1; run() {} versus x = 2; run() {} |
| C24 | a lost member is accepted | 1/55 | withhold the entire proposal x = 1; |
| C25 | an altered member is accepted | 1/55 | withhold the entire proposal x = 2; run() {} |
| C26 | a repeated member is accepted and a lost one is not missed | 2/55 | withhold the entire proposal x = 1; |
| C30 | a static block stops the fix | 1/55 | apply a stable class fix for static block |
| C31 | a directive between members is ignored, and so is any comment there | 4/55 | keep the commented field in place and identify the misplaced member |
| C27 | an edit that does not parse is accepted | 1/55 | withhold the entire proposal x = 1; run( |
| C28 | several equal edits are treated as a conflict | 4/55 | apply a stable class fix for constructor and private method |
| C32 | eslint-disable comments are not recognized | 1/55 | withhold all fixes for // eslint-disable-next-line no-console\nclass C... |
| C29 | directives in comments are not recognized | 1/55 | withhold all fixes for // @ts-ignore reason\nclass C { run() {} x = 1; } |

## Stepdown

Planted in `stepdown-order.mjs`, `stepdown.mjs`, `order-safety.mjs`.

| Plant | What was broken | Red | First red test |
|---|---|---|---|
| D01 | a shared helper follows its first caller | 2/31 | a shared helper follows both callers and the recursive pair stays together |
| D02 | callbacks are not calls | 2/31 | callback order and the position of a top-level effect survive reordering |
| D03 | a binding may move across code that runs | 9/31 | do not move a helper past a possible direct read |
| D04 | a class body counts as code that does not run | 2/31 | do not move a helper past a possible class initialization |
| D05 | eval and an early call are both missed | 10/31 | do not move a helper past a possible direct read |
| D06-mock | mock() is not seen as hoisted | 2/31 | explain the hazard without offering a move in const leaf = () => 1\nex... |
| D06-unmock | unmock() is not seen as hoisted | 1/31 | explain the hazard without offering a move in const leaf = () => 1\nex... |
| D06-hoisted | hoisted() is not seen as hoisted | 1/31 | explain the hazard without offering a move in const leaf = () => 1\nex... |
| D07 | no semicolon before a line that starts with a bracket | 1/31 | a recursive pair below its aliased caller ends before the array expression |
| D08 | an overloaded function moves without its signatures | 1/31 | documentation and overloads travel with the implementation |
| D09 | documentation stays behind | 1/31 | documentation and overloads travel with the implementation |
| D10 | a default arrow is not a function | 1/31 | the exported arrow reads the same reassigned function |
| D11 | returning a function counts as calling it | 3/31 | do not invent a caller in export function entry() { return 1 }\nfuncti... |
| D12 | typeof counts as calling | 1/31 | do not invent a caller in export function run(leaf: typeof leafType) { ... |
| D13 | names are matched without their scope | 1/31 | do not invent a caller in export function leaf() { return 1 }\nexport ... |
| D14 | a call or callback inside a return counts as returning the function | 4/31 | a shared helper follows both callers and the recursive pair stays together |
| D15 | one of two declarators moves alone | 1/31 | explain the hazard without offering a move in const leaf = () => 1, kee... |
| D16 | a scoped directive is ignored | 2/31 | explain the hazard without offering a move in // @ts-expect-error reaso... |
| D17 | a function merged with a namespace moves | 1/31 | explain the hazard without offering a move in function leaf() {}\nname... |
| D18 | a trailing comment is ignored | 1/31 | explain the hazard without offering a move in const leaf = () => 1 // b... |
| D19 | the unsafe message tells the user to move it by hand | 19/31 | do not move a helper past a possible direct read |
| D20 | the reason names nothing | 1/31 | explain the initializer risk for both displaced declarations |
| D21 | only the first displaced declaration is reported | 1/31 | explain the initializer risk for both displaced declarations |
| D22 | recursive groups are split | 2/31 | a shared helper follows both callers and the recursive pair stays together |
| D23 | eslint-disable comments are not recognized | 1/31 | explain the hazard without offering a move in // eslint-disable-next-li... |

## Plugin entry

Planted in `plugin.mjs`, `index.mjs`, `stepdown.mjs`.

| Plant | What was broken | Red | First red test |
|---|---|---|---|
| G01 | recommended only warns | 1/1 | a JS consumer gets caller-first diagnostics and a fix from recommended ... |
| G02 | recommended turns no rule on | 1/1 | a JS consumer gets caller-first diagnostics and a fix from recommended ... |
| G03 | the namespace is lost | 1/1 | a JS consumer gets caller-first diagnostics and a fix from recommended ... |
| G04 | the plugin reports a version of its own | 1/1 | a JS consumer gets caller-first diagnostics and a fix from recommended ... |
| G05 | stepdown reports without its edit | 1/1 | a JS consumer gets caller-first diagnostics and a fix from recommended ... |

## Package

Planted in `package.json`.

| Plant | What was broken | Red | First red test |
|---|---|---|---|
| K01 | the placement command is not mapped | 1/1 | npm includes both executable targets and excludes fixtures and Steiger ... |
| K02 | the package carries its tests | 1/1 | npm includes both executable targets and excludes fixtures and Steiger ... |
| K03 | the types are left out | 1/1 | npm includes both executable targets and excludes fixtures and Steiger ... |
| K04 | the entry is left out | 1/1 | npm includes both executable targets and excludes fixtures and Steiger ... |
| K05 | the package carries a third command | 1/1 | npm includes both executable targets and excludes fixtures and Steiger ... |

## .NET

Planted in both copies of `stacks/dotnet.md`, or in the runner of `DotnetMemberOrderFixTests.cs` (N09 to N11).

| Plant | What was broken | Red | Tests |
|---|---|---|---|
| N01 | the record has no member kind order | 2/3 | RecordOverridesAnExistingUnsafeTraitOrder, AdoptingTheRecordFixesOnlyMovableMembers |
| N02 | the record's trait order has no kind | 2/3 | RecordOverridesAnExistingUnsafeTraitOrder, AdoptingTheRecordFixesOnlyMovableMembers |
| N03 | the record sets no trait order, so an existing one stays | 1/3 | RecordOverridesAnExistingUnsafeTraitOrder |
| N04 | the record does not turn SA1201 on | 1/3 | AdoptingTheRecordFixesOnlyMovableMembers |
| N05 | the record does not turn SA1202 on | 2/3 | RecordOverridesAnExistingUnsafeTraitOrder, AdoptingTheRecordFixesOnlyMovableMembers |
| N06 | the record does not turn SA1203 on | 1/3 | AdoptingTheRecordFixesOnlyMovableMembers |
| N07 | the record does not turn SA1204 on | 1/3 | AdoptingTheRecordFixesOnlyMovableMembers |
| N08 | the shipped scaffold differs from the record | 2/3 | RecordOverridesAnExistingUnsafeTraitOrder, AdoptingTheRecordFixesOnlyMovableMembers |
| N09 | the timeout report loses the formatter's output | 1/3 | TimeoutLeavesNoWorkerAndReportsBothStreams |
| N10 | the timeout report loses the formatter's errors | 1/3 | TimeoutLeavesNoWorkerAndReportsBothStreams |
| N11 | only the formatter is stopped, not its child (ordinary temp folder; the child ends by itself after 25 s) | 1/3 | TimeoutLeavesNoWorkerAndReportsBothStreams |

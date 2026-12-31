---
area: project
type: reference
---

# DYD-3319 - The guard-shell tests, rebuilt from the spec

[DYD-3319](https://linear.app/bodnar-balazs/issue/DYD-3319) is the guard-shell area of
[DYD-1741](https://linear.app/bodnar-balazs/issue/DYD-1741). It follows the method in
[dyd-1734-guard-hook-rebuild.md](./dyd-1734-guard-hook-rebuild.md). Base:
`origin/feature/dydo-4-0-0` at `e32ce33b10044dc0e272ec3420e2c86764c48017`. The trap pass reads the
old tests from that commit.

This file is the area's index. L0 ([DYD-3442](https://linear.app/bodnar-balazs/issue/DYD-3442))
wrote the wipe and the skeleton; each leaf wrote its own record, because the skeleton was already
past 20,000 bytes (coordinator ruling on DYD-3319). L7, the join
([DYD-3452](https://linear.app/bodnar-balazs/issue/DYD-3452)), cut the skeleton to this index and
moved the behaviour list into two files.

Every case drives `dydo guard` as a hook call: `Bash`, `PowerShell` or a Codex shell tool name.
None uses the CLI `--command` lane, which DYD-3321 owns. Every case must survive DYD-2257's
rebuild of the shell analysis, so no case calls `BashCommandAnalyzer` or `ShellReader` directly.

## Leaves

Classes are in `DynaDocs.Tests/Integration/GuardShell/`. Each leaf's record holds its cases, traps
ported and dropped, plants, hostile runs and the refusals it met.

| Leaf | Scope | Behaviours | Record | Classes |
|---|---|---|---|---|
| L1 | Dangerous commands: the built-in denylist and how it anchors a command | B01-B23 | [l1](./dyd-1741-guard-shell-rebuild-l1.md) | `DangerousFamilyTests`, `DenylistBudgetTests`, `DenylistProcessTests`, `DenylistReadingTests` on `DangerousCaseBase` |
| L2 | Hidden programs: inline interpreter code and a Python program on stdin | B24-B31 | [l2](./dyd-1741-guard-shell-rebuild-l2.md) | `GuardShellInlineCodeTests`, `GuardShellPythonStdinTests` |
| L3a | Heredoc and here-string bodies, the bypass rule | B32-B41, B51 | [l3](./dyd-1741-guard-shell-rebuild-l3.md) | `GuardShellBodyBoundaryTests`, `GuardShellBypassTests`, `GuardShellDataBodyTests` |
| L3b | Single-quoted `sed`/`printf`/`echo` line relief | B42-B50 | [l3b](./dyd-1741-guard-shell-rebuild-l3b.md) | `GuardShellLineReliefTests`, `GuardShellLineReliefCommandTests`, `GuardShellLineReliefSearchTests` |
| L4 | Shell readings: PowerShell's reading, dialect choice, the reader's bounds | B52-B65 | [l4](./dyd-1741-guard-shell-rebuild-l4.md) | `GuardShellPwshReadingTests`, `GuardShellDialectTests`, `GuardShellBoundsTests` on `ShellReadingCaseBase` |
| L5 | File operations and the path tiers, through the shell | B66-B78 | [l5](./dyd-1741-guard-shell-rebuild-l5.md) | `GuardShellExtractionTests`, `GuardShellHostMemoryTests`, `GuardShellOffLimitsTests`, `GuardShellProtectedTests` on `GuardShellFileCaseBase` |
| L6 | Nudges through the shell, and the refusal order | B79-B89 | [l6](./dyd-1741-guard-shell-rebuild-l6.md) | `GuardShellNudgeBodyTests`, `GuardShellNudgeOrderTests`, `GuardShellNudgeReadingTests` on `ShellNudgeCaseBase` |
| L7 | Join: merges, folded base, `GuardRetroCommands.cs`, `GUARD_CLASSES`, this index, the area PR | none | this file | none |

L3a's and L3b's classes share `LiteralDataCaseBase`. Every base sits on `GuardHookCaseBase`.

## Behaviour list

89 behaviours, each with at least one boundary row:

- [B01-B51, L1-L3](./dyd-1741-guard-shell-rebuild-behaviours-l1-l3.md)
- [B52-B89, L4-L6](./dyd-1741-guard-shell-rebuild-behaviours-l4-l6.md)

## Spec sources

- `dydo/understand/guard-system-bash.md` (Layer 2: Bash Command Analysis), cited as **bash**.
- `dydo/understand/guard-system-denylist.md`, cited as **denylist**.
- `dydo/understand/guard-system-paths.md`, cited as **paths**, and `dydo/files-off-limits.md`,
  cited as **off-limits**, where a shell command reaches the path tiers.
- `dydo/reference/configuration.md` (Nudges), cited as **config**.
- `dydo/understand/guard-system-nudges.md` (Command nudges, Body relief, Shipped defaults), cited
  as **nudges**. It is L6's spec source by the coordinator's ruling on gap G1: it holds the
  launch-word and indirect-dydo text the carried-in rows test.
- DR 055, cited as **DR 055**.

## Gaps

Each gap carries the coordinator's ruling.

| # | Gap | Ruling |
|---|---|---|
| G1 | DYD-3319's spec sources omit `guard-system-nudges.md`, which holds the command-nudge matching text B81-B86 rest on. | Added to L6's spec sources above. |
| G2 | The 1 MiB length bound and the nesting bound (B65) have no spec text in this area's sources; they come from DYD-723's traps. | L4 ports them as DYD-723 traps. |
| G3 | The documented residuals are pass-throughs the spec names. A must-pass row would pin a known gap that DYD-2257 may close. | One line each under Known residuals; no row pins a known pass-through. |
| G4 | DR 055 §3: Codex writes memories from a process the guard never sees. Not testable at the hook. | No action. |
| G5 | `GUARD_CLASSES` in `.github/workflows/ci.yml` named the three deleted classes, and guard-windows fails when a listed class is missing. | L0 removed them. L7 added the area's 22 classes. |
| G6 | `DynaDocs.Tests/Services/StartupHook.cs` served only `DangerousPatternCultureTests`. | L1 reuses it for B20 and B23 (`DenylistProcessTests`), so it stays. |

## Known residuals

The spec names these as pass-throughs the guard accepts, since it stops accidents, not a bypass.
No test pins any of them.

- A literal written by a relieved `sed`/`printf`/`echo` or quoted heredoc into a file a later call runs, such as `.git/hooks/pre-commit`: the guard does not follow a file into a later call (bash 4).
- Pre-existing state: a file an earlier call left (one named `-f`), a profile, alias or git configuration set before the call (bash 4).
- cmd's own handling of a bare carriage return is not modelled (bash Residuals).
- File-operation extraction does not know typographic quotes, so `echo 'a’; Remove-Item notes.md; ’b'` extracts no delete and `Remove-Item ‘dydo/index.md’` is not matched (DYD-661).
- The command string `iex` or `Invoke-Expression` runs is not searched for file operations, so `iex 'Remove-Item dydo/index.md'` passes (DYD-666).
- bash's backslash-CRLF continuation can hide the next line's command from the guard; a PR merge there is not refused (DYD-898). A protected-file delete in that shape is still refused (B64).
- Python behind a runner with no `run` subcommand or behind a second runner is not recognised (B27), and a script file's own file operations are not followed (B31).
- The install nudge and command-nudge analysis do not resolve aliases, follow script files or evaluate file-descriptor routing (nudges).

## Product bugs the leaves filed

Each stays out of the rows it contradicts: DYD-3456 and DYD-3507 (L1); DYD-3479, DYD-3480 and
DYD-3481 (L3a); DYD-3483, DYD-3484, DYD-3485, and DYD-3518 for a spec ruling (L3b); DYD-3478 (L4);
DYD-3476, and a reproduction on the existing DYD-2269 (L5); DYD-3474 (L6).

## Out of area

| What | Goes to |
|---|---|
| Raw worktree removal (`GuardWorktreeRemovalTests.cs`) | DYD-3320 |
| Merge-route and PR-ready rules, the review-block nudge's body file | DYD-3320 |
| B60, the backtick-CRLF merge-route reading | DYD-3320's merge-route tests (L4 record) |
| The CLI `--command` lane | DYD-3321 |
| Nudge enforcement itself, the install nudge, new-file nudges, the DYD-386 order for a block nudge, the off-limits tier and a new-file block | DYD-1734 (kept) |
| Path tiers for direct tools | DYD-1734 (kept) |

## The join

L7 branched `dyd-3452-guard-shell-join` from `dyd-3319-guard-shell` at `d19128c4d` and merged
each leaf at its independently passed head, with one merge commit each, in this order:

| Leaf | Head | Independent review | PR |
|---|---|---|---|
| L1 | `13150f9d1` | PASS, DYD-3520 | https://github.com/BalazsOrg/dydo/pull/488 |
| L2 | `08a873d64` | PASS, DYD-3469 | https://github.com/BalazsOrg/dydo/pull/487 |
| L3a | `5008d24ed` | PASS, DYD-3525 | https://github.com/BalazsOrg/dydo/pull/492 |
| L3b | `ca7c0e758` | PASS, DYD-3524 | https://github.com/BalazsOrg/dydo/pull/494 |
| L4 | `db97cc1b1` | PASS, DYD-3517 | https://github.com/BalazsOrg/dydo/pull/493 |
| L5 | `a8dd4d958` | PASS, DYD-3509 | https://github.com/BalazsOrg/dydo/pull/490 |
| L6 | `3f3d5efbb` | PASS, DYD-3514 | https://github.com/BalazsOrg/dydo/pull/489 |

No leaf merge conflicted: the leaves touch disjoint files, and only L1 edits a shared file
(`StartupHook.cs`). `origin/feature/dydo-4-0-0` at `ab0421d79` then merged in without conflict,
and later its tip at `9187084b9`, which brought guard-routes (below).

Then, each in its own commit:

- **Folded base.** L3b's `LineReliefCaseBase` repeated L3a's `LiteralDataCaseBase`. Its payload
  overloads and `PwshEnvelope` moved into `LiteralDataCaseBase`, and the file is deleted.
- **`GuardRetroCommands.cs`.** Fourteen members had no reference in code, here or on the
  guard-routes branch: the nine `Gs02*Lines` TheoryData members, and `Gs03ProcessListing`,
  `Gs03QuotedProcessListing`, `Gs03PowerShellProcessListing`, `Gs03GitGrepPattern` and
  `Gs03LogGrep`. They are removed. The other 15 members are each read by a guard-shell class, or by
  `GuardHookNudgeTests` (`Gs03RgPattern`).
- **Deferred shoulds.** DYD-3519: `DenylistProcessTests` waits for its guard child at most 60 s,
  then kills it and fails the row. A 1 ms plant failed all 26 of its rows on that message.
  DYD-3513: `Meet` also requires the retry not to name the message for a passed or refused answer,
  and the L6 record says how the round-1 files were read. DYD-3513's apostrophe-in-`TMPDIR` should
  stays open on its ticket: with the path written as `'…'\''…'`, the guard refused the call as the
  warn nudge, not as a host-memory write, so the fix reaches the guard's reading, not only the
  fixture.
- **`GUARD_CLASSES`.** The 22 classes above join the list, and `guard-windows` gets 60 minutes
  instead of 20. Hosted `guard-windows` on the area PR is their Windows proof.

**Overlap with guard-routes** (DYD-3320, https://github.com/BalazsOrg/dydo/pull/496). It landed in
`feature/dydo-4-0-0` at `9187084b9` during the join, so the join merged that tip in as well. Two
files conflicted, as expected:
- `ci.yml`: both branches edited the `timeout-minutes` comment and the end of `GUARD_CLASSES`. The
  resolution keeps one 60-minute timeout, with a comment naming both areas, and both class lists.
  It drops `GuardMergeRouteTests` and `GuardPrReadyTests`, which guard-routes replaced, and
  `GuardSecurityTests`, which L0 wiped here.
- `_reviews.md`: both added a line in the same place; both lines are kept.

Guard-routes also changed `HostIsolation`: it pins `SHELL` to bash off Windows and deletes with
`LinkSafeDelete`. This area edits neither `HostIsolation`, `GuardHookCaseBase` nor `FixtureRoot`, so
that change merged cleanly. The pin now also covers this area's Codex rows that do not set `SHELL`
themselves (`PwshEnvelope` in L3b, and L2's, L3a's and L5's Codex rows); L1 and L4 set their own.

## Review round 1 fixes

DYD-3548 closes the DYD-3529 verdict's test-side blockers; DYD-3559 the Windows rows.

- **Token limit** (blocker 1, test half). `GuardRetroCommands.cs` is a partial class in two files,
  each under 20,000 bytes: GS-02 in `GuardRetroCommands.Gs02.cs`, the rest in the old file, every
  constant's bytes unchanged. The `ci.yml` half waits on DYD-3535.
- **B20's budget** (blocker 2). It is proof, not a suite test; the L1 record has the read of all
  46 rules from proof commit `ebf5fd089`, and its finding on `RunsDestructiveGit`.
- **B86's twins** (blocker 3). Each plant is one overbroad edit of a shipped indirect-dydo
  pattern in `Services/ConfigFactory.cs`, run against `GuardShellNudgeReadingTests` and restored:

  | Plant | Edit | Red |
  |---|---|---|
  | N1 | the npx rule's `npx` optional | `dydo check` |
  | N2 | the npx rule takes any package | `npx prettier --check .` |
  | N3 | the dotnet rule takes any `tool` subcommand | `dotnet tool list`, `dotnet tool run other-tool --flag` |
  | N4 | the shell rule takes any script | `bash scripts/build.sh`, `bash dydo-helper.sh` |
  | N5 | the python rule takes a path holding `dydo` | `python tools/dydo_report.py` |

  Each failed an assertion, the bytes were restored, and the restored class passed.
- **H19/H20 on Windows** (DYD-3559). An unmarked Bash call on Windows is read both ways, and in
  PowerShell's reading the `\$(` inside these four rows' double-quoted strings is live code, so
  the two data rows warned. They now send Claude's Bash with `--host claude`, read as bash on every
  platform (B63). A plant giving Linux Windows' rule for unmarked Bash calls reddened exactly
  H19-script-data and H20-script-ps-data before the change, and none of the 83 rows after it.

## Counts and times

| | Classes | Methods | Rows | Test duration |
|---|---|---|---|---|
| Old area at `e32ce33b1` | 4 | about 107 | 1,794 | 3 m 21 s |
| New area, at the join | 22 | 196 | 1,477 | 1 m 40 s |
| New area, after DYD-3548 | 22 | 194 | 1,475 | 1 m 26 s |

| Leaf | Methods | Rows | Plants |
|---|---|---|---|
| L1 | 19 | 319 | 51, then 18 and 5 in two fix rounds: each red, or shadowed by another rule with its pair red |
| L2 | 26 | 121 | 35: 33 red, 2 equivalent |
| L3a | 35 | 176 | 40: 39 red; P33 survives alone and goes red in P34 |
| L3b | 34 | 207 | 37: 35 red; P04 equivalent (P31); P23 unproved pending DYD-3518 |
| L4 | 32 | 122 | 43, then 5 in a fix round; 4 equivalent |
| L5 | 21 | 335 | 86, all red |
| L6 | 27 | 195 | 59: 57 red, 2 equivalent; then N1-N5 and the host plant (above) |

Every run went through `DynaDocs.Tests/coverage/run_tests.py` under the 8G cap, on Linux. The old
area's row count is the runner's on the same commit; the old method count is from DYD-3319's split.
The new area's runs and the hostile runs are in the join's return on DYD-3452.

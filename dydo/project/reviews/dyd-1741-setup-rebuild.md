---
area: project
type: reference
---

# DYD-3323 - The project-setup tests, rebuilt from the spec

[DYD-3323](https://linear.app/bodnar-balazs/issue/DYD-3323), one area of
[DYD-1741](https://linear.app/bodnar-balazs/issue/DYD-1741), on base
`51d4bdaa8fedb600ef31a653e2fe734e53767e30` (`origin/feature/dydo-4-0-0`). It copies the method in
[DYD-1734's record](./dyd-1734-guard-hook-rebuild.md). This record is the author's; it claims no
independent review. Round 1 of review ([DYD-3338](https://linear.app/bodnar-balazs/issue/DYD-3338))
failed the first candidate, `74c40399`; this record describes its fix. The plant table is in
[the companion record](./dyd-1741-setup-rebuild-plants.md).

## Spec → behaviour list

Sources: `dydo-commands-core.md` (`dydo init`, `dydo adopt`), `dydo-commands-utilities.md`
(`dydo validate`, Exit Codes), `configuration.md`, `scaffold-and-customization.md`,
`getting-started.md`, DR 055, DR 056, DR 073. Every case drives `dydo` through its root command
(in-process) or the built CLI (`dotnet dydo.dll`). It reads the exit code, the output and the files
left behind. Expected values come from the spec, the repository's `Scaffold/` folder, the
`dydo-principles` skill and the downstream fixture, never from the code.

- **Init, every mode:** `dydo.json`, the tree, `AGENTS.md` (never `CLAUDE.md`), the four
  `.gitignore` rows; `none` wires no runtime; each `Scaffold/dydo/**` file verbatim; the entry
  point with the project name; the running release in `dydoVersion`; existing documents, entry
  point and `types.json` kept; an initialized project not re-initialized; a fresh tree passes
  `check`, and customizing the foundation docs clears their warnings; DR 073 §4's principles copy.
- **Init, hosts:** Claude's committed guard and PostToolUse, depth, memory off, local allow list;
  Codex's full matcher (shell names included), hook type, PostToolUse, an allow rule for archive,
  clean and merge, `[agents]`, memories off; no files for an unselected host; an unknown
  integration refused.
- **Init and join, existing files:** dydo's earlier entries collapse to one in place; a dydo
  command inside a mixed entry goes and the foreign one stays; Stop and local dydo hooks go,
  foreign local hooks stay; the committed file gets no allow list (DR 056 §2); JSON text kept; a
  conflicting managed value stops init and join before any write; memory written off over `true`;
  `CLAUDE.md` handling and warnings; the completion line.
- **Join:** wires the host without touching the tree; on a fresh clone writes each host's settings
  values; joining `all` records both hosts; writes a missing entry point; leaves `dydoVersion` alone; rewrites `dydo.rules`; a rerun
  writes nothing; records a new integration keeping `dydo.json`'s text; refused outside a project.
- **Downstream (the LC fixture, `TestData/downstream-lc`):** join changes only dydo's lines of the
  committed Claude and Codex files; it keeps BOMs, UTF-16 files and the project's own hooks byte
  for byte. A first adoption inserts the version and keeps every line. Adopting the recorded
  release writes nothing, in five marked encodings. An upgrade keeps encoding and unknown keys.
- **Adopt:** records a release, drops a leading `v`, keeps the file's text; anything else, a missing
  or unparsable `dydo.json`, exits 2 untouched.
- **Validate:** a fresh init passes; no `dydo.json` is an error; a bad nudge field is an error, exit
  1. Settings without `dydo guard --host claude` under PreToolUse give one warning naming the fix
  `dydo init claude --join`, and "readable" or "Fix the JSON" first where the spec says so. That
  covers ten shapes, PostToolUse-only included. A guard anywhere under PreToolUse counts. No check
  runs without `integrations.claude`. `--root` names the project.
- **`dydo.json`:** twelve malformed shapes are errors in `validate` and stop `check`; seven
  well-formed ones validate (UTF-32 BE included); 2.x fields are ignored; `--root` finds the
  nearest.
- **Process:** exit codes reach the shell; `dydo --help` and seven subcommands' `--help` start and
  exit 0. That is an edge row from `CliEndToEndTests`, which the docs record cuts to setup.

## Traps

Ported as boundary rows, each tagged `trap:`:

- **DYD-1734 carried:** `--join` refuses malformed settings (four shapes); a fresh init validates
  with and without Claude; the warning names the fix, and running it clears the warning.
- **DYD-392:** the downstream fixture rows above; adopt keeps a UTF-16 `dydo.json`.
- **Issue 0295:** a Codex shell name missing from the matcher went unguarded.
- **Issue 0300:** a joined second host replaced the first (claude→codex and codex→claude only).
- **Matcher, local settings, scanExclude:** a Claude tool the matcher misses, local settings
  replaced, agent scratch in `check`.
- **de501340:** a worktree read the main project's root. One row uses the original folder,
  `dydo/_system/.local/worktrees/`. A warn nudge there must leave its pass-through marker under the
  worktree's own root, which the guard takes from the config service's dydo root. Round 2 replaced
  an earlier row on this folder that checked the daily-validation stamp: the guard computes that
  path separately, so the row could not go red for this bug. The other row uses
  `.claude/worktrees/` and checks the worktree's own off-limits file. P84a and P84b each redden one
  of them.
- **DYD-736, issue 0177, Round 1 N2:** the shipped nudges, at the guard hook.

Covered by contract rows: DYD-218, issue 0303, DYD-1885, DYD-99. Dropped: DYD-134 (a failed save
keeps `dydo.json`). Its tests injected I/O faults no portable boundary input produces. This area
claims no atomic-save coverage; DYD-1742 decides whether a seam is worth adding.

## Out of area

| Deleted rows at `51d4bdaa8` | Goes to |
|---|---|
| `VerificationModeTests` (DYD-351) | modes, DYD-3324 |
| `DydoPrinciplesReferenceTests`: law consistency and the exact render | docs, DYD-3325 (this area keeps DR 073 §4) |
| `ScaffoldTreeTests` and `InitCommandTests` DYD-1919 rows | stack records, DYD-3330 |
| `CliEndToEndTests` `check` rows | docs, DYD-3325 (`Docs/CheckCommandTests.cs`) |
| `testing.runner`, `clean.*`, `archive.*` | tooling DYD-3329, clean DYD-3324, archive DYD-3322 |

`TestData/downstream-lc` was wiped with its suite and restored in round 1 as the downstream rows'
input. The release checklist in `.github/workflows/release.yml` still names the deleted
`DownstreamConfigTests`. Correcting it is DYD-3341, left for its own PR: a change to that file makes
a PR one-way, and this one stays two-way.

**Held:** `Services/InstallNudgeTests.cs`, which open
[PR #467](https://github.com/BalazsOrg/dydo/pull/467) (DYD-3270) edits; it is the guard-hook area's
once #467 lands. **[PR #474](https://github.com/BalazsOrg/dydo/pull/474):** no shared file, and no
row pins the full set of `dydo.json` keys.

## Findings for the docs and DYD-1742

None is filed as a Bug: none breaks a promise the spec makes unambiguously.

1. **Open, for the docs owner.** `dydo-commands-core.md` says the Codex rules allow `archive`,
   `clean` and `merge` "under `dydo` or `dydo.exe`". Init writes the `clean` rule for `dydo` only,
   and `configuration.md` names `dydo.exe` for merge only. The two sources disagree. The row
   requires an allow rule for each verb, with `dydo.exe` for archive and merge, and accepts either
   form for clean until this is decided.
2. "A conflicting value stops init": only a value below the minimum, or of the wrong type, stops
   it. A memory `true` is overwritten (DR 055).
3. "Init tops up `_system/types.json`": built-in types are merged when the file is read.
4. Nit: `AGENTS.md` drops the template's final newline.
5. `dydo validate` without `--root` reads only the working folder's `dydo.json`.
6. `dydo init none` records `integrations.none: true`.
7. `dydo adopt` runs nudge migrations the spec does not name. The downstream row accepts nudges
   appended after the project's own, and pins none.
8. The guard refuses reading any file in a worktree under `dydo/_system/.local/worktrees/`, even
   from inside it. `dydo-commands-core.md` calls such a worktree "a checkout of its own" for lifts
   only. The guard area should decide.

## Hermeticity

`Integration/Setup/SetupCaseBase.cs` copies the guard-hook area's controls:

- `FixtureRoot` refuses a temp folder below a `dydo.json` or at the root.
- `HostIsolation` provides scratch `HOME`, `CLAUDE_CONFIG_DIR` and `CODEX_HOME`, and clears
  `XDG_CONFIG_HOME`, `GH_REPO` and `GIT_*`.

New here: init's completion step reads `SHELL` and writes the profile it detects. The base pins
`SHELL=dydo-test-no-shell`; the two profile rows write into the scratch `HOME` and are `[PosixFact]`.
Round 1 (DYD-3340): the unopenable-file row releases its Windows handle in a `finally` of its own,
and the base returns the working directory to the project before it deletes the scratch homes.

Hostile runs on `08731cd1f` (driver out of the repo; values through `.runsettings`; folders listed
before and after):

| Run | The test host's environment | Area | Hostile folders after |
|---|---|---|---|
| Ra | `TMPDIR` below a foreign `dydo.json` | 201 fail at setup, naming it | unchanged |
| Rc | `TMPDIR` is `…/we"ird dir é` | 201 passed | unchanged |
| Rd | Hostile homes with `.bashrc`, `.zshrc`, `.gitconfig`; `SHELL=/bin/bash`; hostile `CLAUDE_CONFIG_DIR`, `CODEX_HOME`, `XDG_CONFIG_HOME`; `GH_REPO`; `GIT_DIR`, `GIT_WORK_TREE` | 201 passed | Reqnroll's `xdg/Reqnroll/userid` only, as in DYD-1734 |

## Refusals

The host refused these steps. What happened after each is stated as it was, and only fresh runs
count as evidence.

1. A `grep` of the CI workflows for the job list (a nudge on `dotnet test`). Not redone; unchecked.
2. A shell loop over wiped helpers (variable expansion). Not redone; the build compiled clean.
3. The before-wipe area run (chained `cd`). Not redone; the old counts are static.
4. `git worktree remove` of `/tmp/dyd3323-before` (destructive Git deletion). Not redone; the clean
   checkout at `51d4bdaa8` is left.
5. A Python-on-stdin edit of `ValidateTests.cs`. The part the build then required (a public
   `Dispose`, xUnit1013) was redone with the file tool. Round 1 rewrote the file as DYD-3340 asked.
6. A read of the first plant run's output (chained `cd`). The same data was then read from the
   driver's table file. That read is not established evidence. Round 1 reran every plant fresh, and
   the companion record cites only those runs.
7. The full-suite run in a timer using command substitution. Round 1 ran it once by the route the
   hook prescribed, literal paths and no substitution, under the updated refusal rule (17 Dec).

## Counts and times

| | Methods | Rows | Test duration |
|---|---|---|---|
| Old area at `51d4bdaa8` | 118 in 12 classes, plus 1 scenario outline (4 examples) | not run (refusal 3); 150 `InlineData` rows | not measured |
| First candidate `74c40399` | 60 in 8 classes | 172 | 3-4 s |
| Round-1 fix `08731cd1f` | 74 in 9 classes | 201 (2 skip on Windows) | 3 s |
| Round-2 fix `bef211b4a` | 75 in 9 classes | 202 (2 skip on Windows) | 4 s |
| After merge `f8938888` and the help port | 76 in 9 classes | 210 (2 skip on Windows) | 4 s |

Runner: `python3 DynaDocs.Tests/coverage/run_tests.py -- --filter "FullyQualifiedName~DynaDocs.Tests.Integration.Setup|FullyQualifiedName~SetupProcessTests"`
under `systemd-run --user --scope -p MemoryMax=8G -p MemorySwapMax=0`, serially on this host.

Full suite, once, on `08731cd1f` plus this record's uncommitted text (no code differs): plain
`run_tests.py` under the cap. Result: `Passed! - Failed: 0, Passed: 4794, Skipped: 39, Total: 4833,
Duration: 4 m 58 s`. After merging `feature/dydo-4-0-0` at `c87b8d21` (merge `7403dae3`):
`Passed: 4798, Skipped: 39, Failed: 0`, 5 m 32 s. On the round-2 fix `bef211b4a`: `Passed: 4799,
Skipped: 39, Failed: 0`, 5 m 4 s; the setup area 202 passed and the merge area 264 passed, each
through `run_tests.py` and run one after the other. After merging `7868e511` (the docs rebuild,
merge `f8938888`) and porting the help rows (`f6b47e083`): the setup area 210 passed; the docs area
240 passed and 2 skipped (its own case-folding rows); the full suite `Passed: 4720, Skipped: 39,
Failed: 0`, 4 m 58 s.

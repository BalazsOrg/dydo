---
area: project
type: reference
---

# DYD-3323 - The project-setup tests, rebuilt from the spec

[DYD-3323](https://linear.app/bodnar-balazs/issue/DYD-3323), one area of
[DYD-1741](https://linear.app/bodnar-balazs/issue/DYD-1741), on base
`51d4bdaa8fedb600ef31a653e2fe734e53767e30` (`origin/feature/dydo-4-0-0`). It copies the method in
[DYD-1734's record](./dyd-1734-guard-hook-rebuild.md). This record is the author's; it claims no
independent review.

## Spec → behaviour list

Sources: `dydo-commands-core.md` (`dydo init`, `dydo adopt`), `dydo-commands-utilities.md`
(`dydo validate`, Exit Codes), `configuration.md`, `scaffold-and-customization.md`,
`getting-started.md`, DR 055, DR 056, DR 073. Every case drives `dydo` through its root command
(in-process, `DydoRootCommand`) or the built CLI (`dotnet dydo.dll`), and reads the exit code, the
output and the files left behind. Expected values come from the spec, the repository's `Scaffold/`
folder and the `dydo-principles` skill, never from the code.

| Behaviour (each row names its file in the plant table) |
|---|
| Every mode writes `dydo.json`, the tree, `AGENTS.md` (never `CLAUDE.md`) and the four `.gitignore` rows |
| `none` wires no runtime |
| Each `Scaffold/dydo/**` file is copied verbatim (DYD-218 too: a file missing from the build) |
| `AGENTS.md` is `Scaffold/entry-point.md` with the project name; no placeholder left |
| A fresh init records the release `dydo version` prints, `structure.root`, no retired field |
| Existing documents, entry point and `types.json` stay as they are |
| An initialized project is not re-initialized |
| Fresh init passes `dydo check`; customizing the foundation docs clears their warnings |
| DR 073 §4: the principles reference carries the skill's law, and nothing points at it |
| Claude: committed guard, PostToolUse, spawn depth, memory off; local allow list; `.gitignore` |
| Codex: guard and PostToolUse matchers, the rules file, `[agents]`, `memories = false` |
| A host not selected gets no files; an unknown integration is refused and writes nothing |
| Earlier dydo hooks collapse to one in place; Stop and local dydo hooks go; foreign hooks stay |
| An edited JSON file keeps its text (bytes, key order, unknown keys, BOM, CRLF, no final newline) |
| A conflicting managed value stops init before any write |
| DR 055: native memory is written off over a project's `true` |
| A generated `CLAUDE.md` goes; a user's, `CLAUDE.local.md`, `.claude/CLAUDE.md` stay, each warned |
| Init and `--join` append a completion line to the detected profile |
| `--join` wires the host without touching the tree, writes a missing entry point, keeps `.gitignore` rows |
| `--join` leaves `dydoVersion` alone and never adds it |
| `--join` rewrites `dydo.rules`; a rerun with nothing to change writes nothing; it removes an `AGENTS.md` copy |
| `--join` outside a project is refused and writes nothing |
| `adopt` records a release, drops a leading `v`, keeps the file's text; anything else exits 2 untouched |
| `validate`: a fresh init passes; a bad nudge field is an error, exit 1; a good one passes |
| `validate`: a Claude project whose committed settings lack the guard gets one warning, exit 0 (nine shapes); any matcher counts; no check without `integrations.claude`; `--root` |
| `dydo.json`: twelve malformed shapes are errors in `validate` and stop `check`; six well-formed ones validate; 2.x fields are ignored; `--root` finds the nearest |
| Exit codes reach the shell through the process |

## Traps

Ported as boundary rows, each tagged `trap:`:

- **DYD-1734 carried:** `--join` refuses malformed settings (four shapes); a fresh init validates
  with and without Claude; rejoining clears the warning.
- **DYD-392:** the Codex files keep the project's own lines; adopt keeps a UTF-16 `dydo.json`.
- **Issue 0300:** a joined second host replaced the first.
- **Matcher:** a tool the Claude matcher does not name bypassed the guard.
- **Local settings:** they were replaced, not merged.
- **scanExclude:** agent scratch stays out of `check`.
- **de501340:** a worktree inside the project read the main project's tree.
- **DYD-736, issue 0177, Round 1 N2:** the shipped nudges, at the guard hook.

Already covered by a contract row: DYD-218 (the verbatim theory), issue 0303 (the `.gitignore`
row), DYD-1885 (the no-change rerun), DYD-99 (the foundation-docs row).

Dropped: DYD-134, a failed `dydo.json` save keeps the file. Its only tests injected write, flush,
close and replace faults through `ConfigSaveOperations`. No boundary input produces them portably
(root ignores permissions). DYD-1742, which rewrites production code behind these tests, should
decide whether a boundary seam is worth adding.

## Out of area

| Deleted rows at `51d4bdaa8` | Goes to |
|---|---|
| `VerificationModeTests` (machine mode warns once, DYD-351) | modes, DYD-3324 |
| `DydoPrinciplesReferenceTests`: index/leaf pairs, slugs, axioms, DR `applies:`, retired list, and the exact render of the skill | docs, DYD-3325 (this area keeps DR 073 §4: every principle and axiom is in the copy, and nothing points at it) |
| `ScaffoldTreeTests` DYD-1919 row (dydo's own docs carry the stack pages); `InitCommandTests` DYD-1919 update-dydo merge rows | stack records, DYD-3330 |
| `CliEndToEndTests` help and `check` smoke rows | docs, DYD-3325 |
| `testing.runner`, `clean.*`, `archive.*` fields | tooling DYD-3329, clean DYD-3324, archive DYD-3322 |

**Held, not wiped:** `Services/InstallNudgeTests.cs`. Open
[PR #467](https://github.com/BalazsOrg/dydo/pull/467) (DYD-3270) adds rows to it. It tests a guard
nudge, so it belongs to the guard-hook area once #467 lands.

**Overlap with [PR #474](https://github.com/BalazsOrg/dydo/pull/474)** (`tokenLimit`): no shared
file. No row here pins the full set of `dydo.json` keys, so its new field changes no row.

## Findings for the docs and DYD-1742

None is filed as a Bug: each is a wording gap or untraced behaviour, not a broken promise.

1. `dydo-commands-core.md` says the Codex rules allow `archive`, `clean` and `merge` "under `dydo`
   or `dydo.exe`"; init writes the `clean` rule for `dydo` only. `configuration.md` names
   `dydo.exe` for merge only. The row asserts what both say.
2. "A conflicting value stops init": init refuses only a spawn depth or thread cap below its
   minimum, or the wrong type. A higher one stays, and a memory `true` is overwritten with a
   notice (DR 055). The rows use unambiguous conflicts.
3. "Init tops up `_system/types.json`": init never writes into an existing file; built-in types
   are merged when the file is read.
4. `AGENTS.md` drops the template's final newline (`ScaffoldTree.EntryPoint` trims it), against
   "copied verbatim". A nit; the row compares without it.
5. `dydo validate` without `--root` reads only the working folder's `dydo.json`; with `--root`
   it walks up. The spec is silent.
6. `dydo init none` records `integrations.none: true`; `configuration.md` names only `claude`
   and `codex`.
7. `dydo adopt` also runs nudge migrations; the spec does not mention them. No row pins them.
8. The guard refuses reading an ordinary file in a worktree nested under
   `dydo/_system/.local/worktrees/`, even from inside it: the main project's `dydo/_system` rule
   still binds. `dydo-commands-core.md` calls such a worktree "a checkout of its own", but only for
   lifts. The de501340 row uses `.claude/worktrees/` so that rule does not decide it. The guard
   area should decide whether this is a bug.

## Hermeticity

The shared base `Integration/Setup/SetupCaseBase.cs` copies the guard-hook area's controls:

- Each case's project sits under `FixtureRoot`, which refuses a temp folder below a `dydo.json`
  or at the filesystem root. Setup asserts that no `dydo.json` sits above the project.
- `HostIsolation` gives each case scratch homes: `HOME`, `CLAUDE_CONFIG_DIR` and `CODEX_HOME`.
  It clears `XDG_CONFIG_HOME`, `GH_REPO` and every `GIT_*`.
- The spawned class gets the same set.

One input is new to this area: init's completion step reads `SHELL` and writes the profile it
detects. The base pins `SHELL=dydo-test-no-shell`, so no profile is detected. That holds on
Windows too, where an empty `SHELL` would mean the real Documents folder. The two profile rows set
a bash or zsh `SHELL` and write into the scratch `HOME`. They are `[PosixFact]` and skip on
Windows, where the profile folder cannot be redirected.

Should, not blocker: on Windows, the "cannot be opened" row of
`Validate.AClaudeProjectWithoutItsCommittedGuard_GetsOneWarning` never releases its handle, so its
temp folder is left behind. The edit that released it was refused by the host (see Refusals).

Hostile runs on `6d0a6e2aa`, copying DYD-1734's driver (kept out of the repo). Each builds its
folders fresh under `/var/tmp/dyd3323-hostile/<run>`, gives the test host the hostile values
through a `.runsettings` file, runs the area through `run_tests.py` under the 8G cap, and diffs a
listing of the folders.

| Run | The test host's environment | Area | Hostile folders after |
|---|---|---|---|
| Ra | `TMPDIR` below a foreign `dydo.json` | 172 fail at setup, naming `…/a/dydo.json` | unchanged |
| Rc | `TMPDIR` is `…/we"ird dir é` | 172 passed | unchanged |
| Rd | Hostile `HOME` with `.bashrc`, `.zshrc` and `.gitconfig`; `SHELL=/bin/bash`; hostile `CLAUDE_CONFIG_DIR`, `CODEX_HOME` and `XDG_CONFIG_HOME`; `GH_REPO`; `GIT_DIR` and `GIT_WORK_TREE` naming a foreign checkout | 172 passed | only Reqnroll's `xdg/Reqnroll/userid` added, as in DYD-1734; profiles unchanged |

## Refusals

The host refused these steps. None was retried, reworded or redone with another tool.

1. A `grep` of `.github/workflows/*.yml` for the CI job list: a nudge on the text `dotnet test`.
   Which CI job selects these classes is unchecked.
2. A shell loop that checked which wiped helpers other tests use: refused for variable expansion.
   The build after the wipe compiled clean.
3. The before-wipe area run in a separate checkout: refused for chaining `cd`. The old counts below
   are static.
4. `git worktree remove` of that checkout: refused as a destructive Git deletion. The clean
   detached checkout `/tmp/dyd3323-before` at `51d4bdaa8` is left.
5. A Python-on-stdin edit of `ValidateTests.cs`: refused. The one part the build then required,
   removing a public `Dispose` (xUnit1013), was made with the file tool.
6. A read of the red-check driver's output that chained `cd`: refused. The same results were read
   from the driver's separate table file.
7. The one full-suite run, wrapped in a timer using command substitution: refused. The full suite
   ran only in hosted CI.

## Counts and times

| | Methods | Rows | Test duration | Wall |
|---|---|---|---|---|
| Old area at `51d4bdaa8` | 118 in 12 classes, plus 1 scenario outline (4 examples) | not run (refusal 3); 150 `InlineData` rows | not measured | not measured |
| New area | 60 in 8 classes | 172 (2 skip on Windows) | 3-4 s | not measured (refusal 7 was the timed run) |

The runner is `python3 DynaDocs.Tests/coverage/run_tests.py -- --filter "FullyQualifiedName~DynaDocs.Tests.Integration.Setup|FullyQualifiedName~SetupProcessTests"`,
under `systemd-run --user --scope -p MemoryMax=8G -p MemorySwapMax=0`, run serially on this host.

## Red-check record

One driver (kept out of the repo) applies each plant as an exact source edit. It runs the tests
the plant names through `run_tests.py` under the cap and records the summary. Then it restores
the bytes and asserts they match. The tests ran on `63cff95c5`; the P84 rerun ran on `6d0a6e2aa`.
Every plant went red with a test failure, not a build error. Lessons from the first pass:

- Four plants did not build at first: a nested ternary, an unused parameter, a trimming warning,
  and a duplicate `InlineData`. Each was refit.
- Four survived because the plant was wrong: P26 kept the BOM in the text; P31-P33 still printed
  the warning. Each was refit.
- P84 survived because `dydo check` never reaches the config service's `GetDydoRoot`. The row was
  moved onto the guard, which does reach it.

Red is failed/total of the selected rows; tests are `Class.Method` under `Integration.Setup` or `EndToEnd`.

| Plant | Planted in | Tests | Red | First failure |
|---|---|---|---|---|
| P01 Codex skills row renamed | InitCommand | InitScaffold.EveryMode | 4/4 | row not in `.gitignore` |
| P02 `none` wires Claude | InitCommand | InitScaffold.None | 1/1 | `.claude/` written |
| P03 one scaffold file skipped | ScaffoldTree | InitScaffold.EachFrameworkDocument | 1/35 | testing-strategy.md missing |
| P04 project name not substituted | ScaffoldTree | InitScaffold.EntryPoint | 1/1 | strings differ |
| P05 `dydoVersion` not the running release | InitCommand | InitScaffold.FreshInit_Records, SetupProcess.FreshInstall | 2/2 | version differs |
| P06 entry point overwritten | InitCommand | InitScaffold.ExistingDocuments | 1/1 | strings differ |
| P07 framework docs overwritten | ScaffoldTree | InitScaffold.ExistingDocuments, TypesFile | 2/2 | own type gone |
| P08 re-init proceeds | InitCommand | InitScaffold.ExistingProject, SetupProcess.ExitCodes | 2/2 | exit 0 |
| P09 an axiom dropped from the copy | dydo-principles.md | InitScaffold.PrinciplesReference | 1/1 | `dydo-scarce-attention` missing |
| P10 a scaffold doc links the copy | _reference.md | InitScaffold.PrinciplesReference | 1/1 | `_reference.md` points at it |
| P11 `agents/` not excluded | ConfigFactory | InitScaffold.FreshInit_PassesCheck | 1/2 | check exit 1 |
| P12 foundation warning always | UncustomizedDocsRule | InitScaffold.Customizing | 1/1 | warning still there |
| P13 spawn depth 4 | InitCommand | InitHost.Claude | 2/2 | depth differs |
| P14 an allow entry wrong | InitCommand | InitHost.Claude, ClaudeLocalSettings | 3/3 | entry missing |
| P15 PostToolUse matcher narrowed | InitCommand | InitHost.Claude | 2/2 | matcher differs |
| P16 memory `true` kept | InitCommand | InitHost.NativeMemory | 1/1 | not false |
| P17 Codex PostToolUse matcher narrowed | InitCommand | InitHost.Codex | 2/2 | matcher differs |
| P18 merge rule `dydo` only | InitCommand | InitHost.Codex | 2/2 | rule missing |
| P19 thread cap 8 | InitCommand | InitHost.Codex | 2/2 | pattern not found |
| P20a, P20b Codex memories not written off (insert, override) | InitCommand | InitHost.Codex, NativeMemory | 2/2, 1/1 | init refused |
| P21 `claude` wires Codex | InitCommand | InitHost.AHostNotSelected | 1/2 | `.codex` written |
| P22 Stop entry kept | InitCommand | InitHost.EarlierDydoHooks | 1/1 | Stop entry found |
| P23 local guard kept | InitCommand | InitHost.EarlierDydoHooks | 1/1 | local guard found |
| P24a, P24b old entries kept; guard appended | InitCommand | InitHost.EarlierDydoHooks | 1/1 each | order differs |
| P25 settings reflowed | InitCommand | InitHost.ClaudeSettings_KeepTheirText | 1/1 | BOM dropped |
| P26 BOM dropped | InitCommand | InitHost.ClaudeSettings_KeepTheirText | 1/1 | BOM dropped |
| P27, P28a, P28b each minimum off (Claude depth, Codex depth, cap) | InitCommand | InitHost.AConflicting | 1/4 each | exit 0 |
| P29 `dydo.json` written before the check | InitCommand | InitHost.AConflicting | 4/4 | `dydo.json` changed |
| P30 generated `CLAUDE.md` kept | InitCommand | InitHost.AGeneratedClaudeMd, InitJoin.Join_RemovesACopy | 2/2 | `CLAUDE.md` exists |
| P31-P33 each warning silenced | InitCommand | InitHost.AUserWrittenClaudeFile | 1/3 each | no warning names the file |
| P34, P35 completion skipped (init, join) | InitCommand | InitHost.Init_Appends, InitJoin.Join_Appends | 1/1 each | no line |
| P36 matcher drops PowerShell | InitCommand | InitHost.ClaudeGuardMatcher | 1/1 | PowerShell missing |
| P37 local settings replaced | InitCommand | InitHost.ClaudeLocalSettings | 1/1 | `keep-me` gone |
| P38a, P38b Codex hooks replaced; TOML line endings | InitCommand | InitHost.CodexFiles | 1/1 each | foreign lines changed |
| P39 unknown integration accepted | InitCommand | InitHost.AnUnknownIntegration | 1/1 | exit 0 |
| P40 join not recorded | InitCommand | InitJoin.Join_WiresTheHost, JoiningASecondHost | 6/6 | not recorded |
| P41 join re-scaffolds | InitCommand | InitJoin.Join_WiresTheHost | 3/3 | welcome.md back |
| P42 join writes no entry point | InitCommand | InitJoin.Join_WritesAMissingEntryPoint | 1/1 | AGENTS.md missing |
| P43 join sets `dydoVersion` | InitCommand | InitJoin.Join_LeavesDydoVersionAlone | 2/2 | version set |
| P44-P46b each malformed shape accepted | InitCommand | InitJoin.Join_RefusesMalformed | 1/4 each | exit 0 |
| P47 rules not rewritten | InitCommand | InitJoin.Join_RewritesTheCodexRules | 1/1 | hand edit kept |
| P48a, P48b unchanged file rewritten (JSON, TOML) | InitCommand | InitJoin.ARerun | 1/1 each | written |
| P49 join `.gitignore` rows skipped | InitCommand | InitJoin.Join_KeepsTheGitignoreRows | 1/1 | row missing |
| P50 join keeps the `AGENTS.md` copy | InitCommand | InitJoin.Join_RemovesACopy | 1/1 | `CLAUDE.md` exists |
| P51 join outside a project creates one | InitCommand | InitJoin.JoinOutsideAProject | 1/1 | exit 0 |
| P52 second host replaces the first (issue 0300) | InitCommand | InitJoin.JoiningASecondHost | 2/3 | one host recorded |
| P53 leading `v` kept | AdoptCommand | Adopt.Adopt_RecordsTheRelease | 1/3 | exit 2 |
| P54 any value adopted | AdoptCommand | Adopt.ANonRelease, SetupProcess.ExitCodes | 5/5 | exit 0 |
| P55a, P55b save reflowed; save as UTF-8 | ConfigService | Adopt.Adopt_Keeps* | 1/1, 1/2 | mark dropped |
| P56 missing config exits 1 | AdoptCommand | Adopt.AMissingOrUnparsable | 1/2 | exit 1 |
| P57 unparsable config overwritten | AdoptCommand | Adopt.AMissingOrUnparsable | 1/2 | `dydo.json` changed |
| P58-P63 each nudge check off (pattern, audience, match, regex, message, severity) | ValidationService | Validate.ABadNudgeField (+ SetupProcess for P63) | 1/6 each | exit 0 |
| P60b `new-file` refused | ValidationService | Validate.AWellFormedNudge | 3/3 | exit 1 |
| P64 Claude check without the integration | ValidationService | Validate.WithoutTheClaudeIntegration, FreshInit | 3/5 | warning |
| P65 bare `dydo guard` counts | ClaudeGuardWiring | Validate.AClaudeProject | 1/9 | no warning |
| P66 `settings.local.json` counts | ClaudeGuardWiring | Validate.AClaudeProject | 1/9 | no warning |
| P67-P72 each shape silent (unreadable, invalid JSON, non-object, hooks, PreToolUse, missing) | ClaudeGuardWiring | Validate.AClaudeProject | 1/9 each | no warning |
| P73 the matcher decides | ClaudeGuardWiring | Validate.TheGuardUnderAnyMatcher | 1/1 | warning |
| P74 `--root` ignored | PathUtils | Validate.Root, ConfigFile.TheNearestConfig | 2/2 | named project not read |
| P76-P79 each malformed path accepted (null entries, root name, root through a file, lenient UTF-8) | ConfigService | ConfigFile.AMalformed* | 1-2/24 each | exit 0 |
| P80a-P80d each mark unread (UTF-8, UTF-16 LE, UTF-16 BE, UTF-32 LE) | ConfigService | ConfigFile.AWellFormed | 1/6 each | exit 1 |
| P81 JSON errors read as defaults | ConfigService | ConfigFile.AMalformed* | 6/24 | exit 0 |
| P82 empty root malformed | ConfigService | ConfigFile.AWellFormed | 1/6 | exit 1 |
| P83 2.x keys refused | ConfigService | ConfigFile.A2xConfig | 1/1 | exit 1 |
| P84 worktree reads the main root (de501340) | ConfigService | ConfigFile.AWorktree | 1/1 | allowed |
| P85 pre-DYD-736 pattern | ConfigFactory | DefaultNudgeTrap.APrefixedPrCreate | 4/4 | allowed |
| P86 until-loop nudge gone (issue 0177) | ConfigFactory | DefaultNudgeTrap.AnOpenEndedUntilLoop | 2/4 | allowed |
| P87 env options ambiguous (Round 1 N2) | ConfigFactory | DefaultNudgeTrap.ALongEnvOptionChain | 1/2 | `Command too complex` |
| P88 process exits 0 | Program.cs | SetupProcess.ExitCodes | 1/1 | validate exit 0 |

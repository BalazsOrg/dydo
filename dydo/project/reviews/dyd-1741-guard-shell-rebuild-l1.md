---
area: project
type: reference
---

# DYD-3446 - Guard-shell L1: dangerous commands and the denylist

L1 of [dyd-1741-guard-shell-rebuild.md](./dyd-1741-guard-shell-rebuild.md), ticket
[DYD-3446](https://linear.app/bodnar-balazs/issue/DYD-3446), on `dyd-3319-guard-shell` at
`d19128c4d`. It covers B01-B23. The area record is past the 20,000-byte file limit, so L1's rows,
traps and plants live here. The join (L7) folds them in. This record is the author's; it claims no
independent review.

## Rows

Every case drives `dydo guard` with a hook payload on stdin. A lane is the caller that sends it:
- `Bash`: Claude's Bash tool with `--host claude`, read as bash on every platform.
- `PowerShell`: Claude's PowerShell tool.
- `Codex`: Codex's `shell_command`, with `SHELL` pinned to a bash path for the call.
- `Worker`: the Bash lane with an `agent_id`, the guard's sub-agent route.

None uses the CLI `--command` lane. The spawned cases run the built `dydo.dll guard --host claude`.

A dangerous refusal is a deny on the first try and on the identical retry. Its reason starts
`BLOCKED:` and contains "dangerous", the spec's name for the layer ("Dangerous pattern detection").
Both tries must give the same reason. A look-alike must be allowed outright. No expected value
comes from a production constant: the only fixed texts asserted are the spec's words "dangerous"
and "too complex to verify", plus the off-limits and protected prefixes the DYD-1734 base already
pins.

All files are under `DynaDocs.Tests/Integration/GuardShell/`, plus the extended
`DynaDocs.Tests/Services/StartupHook.cs`.

| Class | Method | Rows | Behaviour |
|---|---|---|---|
| `DangerousFamilyTests` | `DangerousFamily_IsRefusedOnEveryAttempt` | 107 Bash, 7 PowerShell | B02-B15 |
| | `LookAlike_IsAllowed` | 41 Bash, 5 PowerShell | B02-B15 twins |
| `DenylistReadingTests` | `DangerousCommand_IsRefusedForEveryCaller` | 16 (4 commands x 4 lanes) | B01 |
| | `DangerousRule_RunsBeforeNudgesAndPathAnalysis` | 4 | B01 |
| | `DangerousRule_CannotBeConfiguredAway` | 2 | B22 |
| | `CommandAtCommandPosition_IsRefused` | 24 | B17 |
| | `QuotedDanger_IsRefusedWhereTheRuleSaysSo` | 11 | B18 |
| | `QuotedOrEmbeddedCommandWord_IsAllowed` | 6 | B17-B18 twins |
| | `PasswordStoreRun_IsRefused` | 19 | B16 |
| | `PassInDataOrProse_IsAllowed` | 10 | B16 twins |
| | `PullRequestBodySayingPass_IsWarnedOnceThenPasses` | 4 | B16, trap DYD-294 |
| | `UncertainLine_KeepsThePasswordStoreVerdict` | 4 | B19 |
| | `GenericResetOrClean_IsAllowed` | 3 | B21 |
| | `GenericResetOrClean_StillMeetsThePathChecks` | 1 | B21 |
| `DenylistBudgetTests` | `LongLiteralData_IsAllowed` | 13 | trap DYD-610 |
| | `DangerAfterALongRun_IsRefusedOnEveryAttempt` | 18 | trap DYD-610 |
| `DenylistProcessTests` | `GuardStartedInATurkishCasingCulture_RefusesTheCommand` | 18 | B23, trap DYD-610 |
| | `RuleTimeout_RefusesAsTooComplexOnEveryAttempt` | 4 (first and last rule) | B20, trap DYD-723 |
| | `EveryRegexRule_HasTheSpecifiedMatchTimeout` | 1 | B20 budget |
| | `PasswordStoreRule_HasTheSpecifiedMatchTimeout` | 1 | B20 budget, B16's rule |
| | `WithoutTheTimeout_TheSameCommandIsAllowed` | 2 | B20 twin |

That is 21 methods and 321 rows, all passed on 2026-12-19
(`run_tests.py --filter FullyQualifiedName~DynaDocs.Tests.Integration.GuardShell`).

Notes on the rows:
- **B17 uses `/dev/loop0`.** A `dd` to `sd*`, `nvme*`, `vd*` or `mmcblk*` blocks anywhere in the
  text, so the old `/dev/sda` anchor rows could not go red for a broken anchor. `loop0` is refused
  only at command position. Each separator the spec names has a row where it alone stands right
  before the command: `;`, `&`, `|`, `(`, `)`, `{`, `}`, backtick, `!` and `\` (plants AN-*). B18
  holds a quoted-data row for each known-disk family, `sd`, `nvme`, `vd` and `mmcblk` (plants DK-*).
- **B16's PR bodies are DYD-294's.** Each runs in its own pushed checkout, so the only other rule
  a `gh pr create` without an Independent review section meets is the review-block warn. The
  first try is that warn, and the identical retry passes; a password-store refusal is hard and
  would refuse the retry too (plant PS1).
- **Push and PR rows get their own checkout** (DYD-3466). Each runs in a clean checkout pushed to
  a bare origin inside the project, which git finds before any tree above it.
- **B01 pushes to `feature/x`.** The merge-route block runs between the dangerous rules and the
  nudges, and refuses a push to `main` on its own. With `main`, the ordering plants were caught by
  the merge route, not by these rows. The nudge marker is an unquoted `echo` argument, which a
  nudge counts; in a comment it earned relief and met no nudge.
- **B20 uses a fault, on the first rule and on the last.** No command times a rule out on demand,
  since every command-shaped rule is linear (DYD-610). The old row swapped the rule table by
  reflection, in process, by its private name. The new rows run the built CLI with a startup hook
  armed by `DYDO_TEST_RULE_TIMEOUT=first` or `=last`. The hook finds every static
  `(Func<string, bool>, string)[]` in the dydo assembly and makes the first or the last match throw
  `RegexMatchTimeoutException`, as a timed-out `Regex` does. The last is the Python fallback the
  old trap faulted, which the guard reaches only after every other rule. The fault writes
  `rule <index> of <count>` to a file the case names. The guard reports its own stderr as the
  refusal reason, so the marker stays out of it. The case asserts the selected rule fired exactly
  once. The hook fails the start when it finds no table, so a DYD-2257 rebuild that changes the
  table's shape turns the rows red with "re-seat the timeout fault", rather than passing. That
  coupling to the table's shape is deliberate.
- **B20's budget is read, not supplied.** With `=budget` the hook changes no verdict. For each
  rule it writes to the case's file the `MatchTimeout` of every `Regex` the rule runs: the rule's
  own `Regex` instance, or, for a rule matched by a method, each parameterless static `Regex` its
  body calls (read from its IL). It tags the line `regex` or `method`, and logs which rule matched.
  `EveryRegexRule_*` asserts 250 ms for every `regex` rule. `PasswordStoreRule_*` sends
  `pass show prod/aws`, takes the one rule that matched and refused it, and asserts that its
  `Regex` was read and is 250 ms. That rule is `RunsPasswordStore`, and the `Regex` is
  `OndrejPassRegex`. The read found that the interpreter rule's `PythonWordRegex` has no timeout:
  [DYD-3507](https://linear.app/bodnar-balazs/issue/DYD-3507), which belongs to L2.
- **B22's only configurable command rules are the nudges.** A `notice` nudge on `git push` lets
  `git push origin feature/x` through, and the force push is still refused. A `warn` nudge on the
  same text changes nothing either.
- **B23 sends a hook payload.** The old culture case used `--command`, which DYD-3321 owns.

## For L7

- **B06 scope.** The area skeleton's B06 reads "base64 or hex decoded into an interpreter". Bash
  part 1 promises base64 only, and part 4 treats a hex decode as bypass detection (B32, L3). L1's
  B06 rows are base64. The skeleton line should say so when L7 consolidates.

## Product bugs found

- [DYD-3456](https://linear.app/bodnar-balazs/issue/DYD-3456): `(open -a Bitwarden)` and
  `Remove-Item / -Recurse -Force` pass. Neither is pinned. `CommandAtCommandPosition_IsRefused`
  uses `(open -a Bitwarden; true)`.

## Traps ported and dropped

Read from `e32ce33b1`: all four old files. `GuardOffLimitsTests.cs` holds nothing for L1.

| Old rows | What became of them |
|---|---|
| `GuardShellCorpusTests.DangerousCommands` (DYD-188/280/295), family rows | Contract rows of `DangerousFamily_IsRefusedOnEveryAttempt`; the spec names each shape. The inline-interpreter rows go to L2 |
| `GuardShellCorpusTests.DangerousAfterAWrapper` (DYD-280) | `CommandAtCommandPosition_IsRefused` and `QuotedDanger_IsRefusedWhereTheRuleSaysSo`, re-aimed at `/dev/loop0` (above). Dropped as the same whitespace-start class: `doas`, `time`, `nohup`, `ionice`, `timeout`, `stdbuf`, `command -p`, `env FOO=1`, `sudo -- dd`; plant A3 reddens every whitespace-start row. `echo $(dd …)`, `eval '…'`, `echo '…' \| sh`, `bash <<< '…'`, `powershell -Command "…"` use `/dev/sda`, which blocks anywhere; they test L3/L4 readings, not the anchor |
| `GuardShellCorpusTests.PasswordStoreRuns` (DYD-295, DYD-406 GS-04) | `PasswordStoreRun_IsRefused`. Dropped: `pass github ` (trailing space), `pass show -c x`, `pass otp code x`, `pass 'github'`, `pass "$(cat f)"`, `pass github 2>&1`, `gopass show prod/aws`; each is a shape a kept row already holds |
| `GuardShellCorpusTests.PythonOnStdin` | L2 |
| `GuardShellCorpusTests.DangerousWherePwshRunsIt` (DYD-641) | L4, which owns pwsh's reading of a bare CR and typographic quotes. L1 has no PowerShell-reading row |
| `GuardShellCorpusTests.SafeCommands`, `SafePowerShellCommands` (DYD-188/295) | L1's look-alikes in `LookAlike_IsAllowed`, `QuotedOrEmbeddedCommandWord_IsAllowed`, `PassInDataOrProse_IsAllowed`. The Python rows go to L2, the two nesting rows to L4 |
| `GuardShellCorpusTests.WarnedLookAlike_IsNeverAHardRefusal` (DYD-294 PR body says pass) | `PullRequestBodySayingPass_IsWarnedOnceThenPasses` carries four of its bodies, the multiline "pass blind" one included, in a pushed checkout. Dropped: the table-cell rows (a code comment's accepted gap, not spec), `gh pr view … \| grep` (no body), `brew install nordpass-cli` (install nudge, DYD-1734) and the Python rows (L2) |
| `GuardShellCorpusTests.LongLiteralData`, `DangerousAfterALongRun` (DYD-610) | `DenylistBudgetTests`. Dropped: the `git worktree remove` and `rm -rf worktrees/x` rows (worktree removal, DYD-3320) and the `Gs02CatAppendEvidence` body row (literal data; its quadratic shapes are the units kept). Added `sudo -u x` and `pass show x` |
| `GuardSecurityTests.PythonFallbackTimeout_HookRefusesOnEveryAttempt` (DYD-723) | Replaced by `RuleTimeout_RefusesAsTooComplexOnEveryAttempt`, red-checked by F1 |
| `GuardSecurityTests.Finding4_DangerousPattern_CheckedBeforeNudges` | `DangerousRule_RunsBeforeNudgesAndPathAnalysis`; the old row asserted only a deny |
| `GuardSecurityTests.BugB_PowerShell_DangerousPattern_IsBlocked`, `Issue295_CodexShellTool_DangerousPattern_IsBlocked` | The PowerShell and Codex rows of `DangerousCommand_IsRefusedForEveryCaller`, red-checked by L2 and L3 |
| `GuardSecurityTests.Issue155_*_DangerousPattern_*` | L6 (B80, dydo commands keep the checks) |
| `GuardSecurityTests` length and nesting bounds (DYD-723) | L4 (B65) |
| `DangerousPatternCultureTests` (DYD-610) | `GuardStartedInATurkishCasingCulture_RefusesTheCommand`, through the hook. Dropped: the three `worktrees/x` rows (worktree removal, DYD-3320) |

Out of L1: the rule's `RunsDestructiveGit` also refuses `git branch -D`, `update-ref -d` and
`push --prune`/`--mirror`, which `guard-system-enforcement.md` specifies, not L1's sources. L1 rows
reach it only through push deletion; plants S3 and S4 below.

## Plants

A driver kept out of the repo makes each plant's exact source edit and runs
the four L1 classes. It uses `run_tests.py` under the gate lock and an 8G cap. It records the red
rows, then restores the bytes and checks them. The production tree was clean after every run.
Every red run below is a test failure, not a build error.

A plant that removes a rule replaces its match with `c => c.Length < 0 && Rule(c)`, so
`TreatWarningsAsErrors` finds no unused member. A rule map, made once by a throwaway probe that was
never committed, recorded which rules match each row. A grouped plant counts only when every
planted rule has at least one row that it alone catches, and every such row went red. A script
checked that against each log: no planted rule kept a green sole-catch row.

| Plant | Edit | Red |
|---|---|---|
| T1-T7 | Rules #0-#8, #12-#40 off, in seven groups of disjoint sole-catch rows (#9-#11 and #42 below; #41, #43 worktree removal and #44, #45 interpreters are other leaves') | 8, 8, 45, 23, 41, 37, 36 |
| S1 | #9-#11 off (curl/wget piped to `sh`) | 0, as expected: every L1 row they match is also matched by #26. Removing them changes only the refusal's Reason line, which no row may assert |
| S2 | #9-#11 and #26 off | 7 |
| S3 | #42 off (`RunsDestructiveGit`) | 0, as expected: L1's push-deletion rows also meet #27 |
| S4 | #27 and #42 off | 21 |
| O1 | Dangerous check after the block nudges | 8: the nudge-marker and `notice` rows among them |
| O2 | Dangerous check after path analysis | 8; the `.env` rows stay green, see O3 |
| O3 | O2, and the analyzer no longer returns early on a dangerous match | 24, `.env` rows included |
| O4 | That early return alone | 0, as expected: the order still holds. The two paths are planted together in O3 |
| L1 | Worker lane skips the dangerous check | 6, every Worker row |
| L2 | PowerShell tool not routed to the shell guard | 11 |
| L3 | Codex shell tool names not routed | 4, every Codex row |
| F1 | A rule timeout fails open | 2, both timeout rows |
| C1 | `CultureInvariant` dropped from the linear rules | 18, every culture row |
| A1 | Anchor without `;`, `&`, `\|` | 3 |
| A2 | Anchor without `( ) { }`, backtick, `!`, `\` | 4 |
| A3 | Anchor without whitespace | 31 |
| A4 | Anchor without the `-c` and `ssh` quote contexts | 6 |
| A5 | No path-qualified command | 1 |
| PS1 | Password store refused on its text alone | 4 look-alikes |
| PS2 | An uncertain line read as certain | 4, every B19 row |
| D1 | The `sudo … rm` rule backtracks | 3 |
| D2 | Rules read only the first 20,000 characters | 18, every long-run danger |
| W1-W14, W16-W23 (22 plants; there is no W15) | One over-broad rule each: dd to `/dev/null`, push `--force-with-lease`, any reflog date, any `chmod 777` target, any `gh api` method, any `op` subcommand, any `gpg --export`, any `open -a` app, any `sudo` command, any absolute `rm`, `curl` piped to anything, any `security find-*`, any `rm -rf` word, any `Remove-Item` target, any `history` argument, any `iptables` flag, any `/etc` file, any `diskutil` verb, any `gh` verb, any `gh auth` verb, `git reset`/`clean` listed, path checks skipped on a git line | 1-4 each, the matching look-alike or B21 rows |

The table above is round 1: 51 plants on the 309-row candidate. These are round 2's: DYD-3465's
counterexamples, on the 320-row candidate. Every red run names exactly the row the plant targets.

| Plant | Edit | Red |
|---|---|---|
| AN-`;` `&` `\|` `(` `)` `{` `}` backtick `!` `\` | That one character leaves the anchor's separator class | 1 each: its own row (`(` also reddens `(open -a Bitwarden; true)`) |
| DK-sd, -nvme, -vd, -mmcblk | That family leaves the anywhere-in-text `dd` rule | 1 each: its quoted-data row |
| F1 | A rule timeout fails open | 4, every first and last timeout row |
| F2 | The last rule is evaluated after the handler | 2, both `last` rows |
| F3 | The rules' budget is 500 ms | 1, `EveryRegexRule_HasTheSpecifiedMatchTimeout` |
| PS1 | Password store refused on its text alone | 5: the "pass blind" PR body and four look-alikes |
| O1 | Dangerous check after the block nudges | 8, as in round 1 |

These are round 3's, for DYD-3473's blockers, on the 321-row candidate, made by the same method.
Every red row failed an assertion; none failed a build.

| Plant | Edit | Red |
|---|---|---|
| B1 | `OndrejPassRegex`'s timeout alone is 500 ms | 1, `PasswordStoreRule_HasTheSpecifiedMatchTimeout`: "Item: 500" |
| N1 | No rule matches and none times out, yet the analyzer refuses as too complex | 87, every allow row of the four classes; `WithoutTheTimeout_TheSameCommandIsAllowed` fails for `echo ready` and for `git status --short`, each with "exit 0" and a deny |
| Q1 | A quote opens a command anywhere: `'` and `"` join the anchor's separators | 4, `QuotedOrEmbeddedCommandWord_IsAllowed`'s four quoted rows, each "refused the look-alike" |
| E1 | A command name may start inside a word: `\w` and `-` join the separators | 1, its `mydd` row |
| E2 | The `sudo … rm` rule as the bare search `sudo.*rm` | 1, its `echo nosudo-rm-tool` row |

## Hostile runs

Same method as DYD-1734's checklist. Each hostile folder is built fresh under
`/var/tmp/dyd3446-hostile/<run>`. Its values reach the test host through a `.runsettings` file,
and the folder is listed before and after the run.

| Run | The test host's environment | Result | Hostile folder after |
|---|---|---|---|
| H-env | `HOME`, `CLAUDE_CONFIG_DIR` (settings naming the folder as `autoMemoryDirectory`), `CODEX_HOME`, `XDG_CONFIG_HOME`, `XDG_DATA_HOME`, `XDG_CACHE_HOME` hostile; a `~/.gitconfig` with failing hooks; `GIT_DIR` and `GIT_WORK_TREE` naming a foreign checkout; `GH_REPO`; `BASH_ENV` and `ENV` scripts that leave a marker; `SHELL` naming pwsh; every proxy variable at `127.0.0.1:9`; `PATH` led by fake `dotnet`, `git`, `bash`, `sh` and `pwsh` that leave a marker and exit 97; `DOTNET_SYSTEM_GLOBALIZATION_PREDEFINED_CULTURES_ONLY=true`; `DYDO_TEST_RULE_TIMEOUT=1` and `DYDO_TEST_STARTUP_CULTURE=tr-TR` | 309 passed | One file added, `MARKER-git` |
| H-tmp-dydo | `TMPDIR` holds a foreign `dydo.json` | 309 fail at setup, naming the file, by design (FixtureRoot) | Unchanged |
| H-tmp-git | `TMPDIR` is a git checkout with one commit | 309 passed | Unchanged |

Round 2 reran all four on the 320-row candidate. H-env, H-tmp-git and the new H-tmp-origin-head
passed all 320 rows. H-tmp-dydo failed all 320 at setup, by design. No hostile folder changed. Two
changes from round 1:
- **H-env drops the fake `git`.** The checkout fixture needs the runner's `git`, and DYD-1734's
  checklist leaves `PATH` to the runner. The fakes for `dotnet`, `bash`, `sh` and `pwsh` stay.
- **H-tmp-origin-head is new** (DYD-3466). It makes `TMPDIR` a checkout whose
  `refs/remotes/origin/HEAD` names `feature/x`, the branch the push look-alikes name. With
  `UseOwnCheckout` made a no-op as a test-side plant, 8 rows went red: the push look-alikes and the
  PR-body rows. With the fixture, all 320 pass.

What they show:
- **No `dotnet` marker.** The spawned rows run the test run's own host (`DOTNET_HOST_PATH`), not a
  `PATH` entry.
- **No timeout or culture leak.** The armed fault and culture never reach a child they weren't
  meant for: the child drops every `DYDO_*` variable.
- **`SHELL` changes no Codex row.** The lane pins it.
- **`MARKER-git` is the runner's `PATH`.** An in-process look-alike, `git push origin feature/x`,
  passes the dangerous rules and reaches the merge-route check, which reads git state through the
  first `git` on `PATH`. A `git` that fails resolves nothing and the row still passes, as
  `guard-system-enforcement.md` says. DYD-1734's checklist leaves `PATH` as the runner's.

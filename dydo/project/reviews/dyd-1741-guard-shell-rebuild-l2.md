---
area: project
type: reference
---

# DYD-3447 - Guard-shell L2: hidden programs

L2 of [dyd-1741-guard-shell-rebuild.md](./dyd-1741-guard-shell-rebuild.md), for
[DYD-3447](https://linear.app/bodnar-balazs/issue/DYD-3447). It covers B24-B31: inline interpreter
code, and a program an interpreter reads from stdin. It is a separate part file because the area
record is already past the 20,000-byte file limit; L7 folds it into the area record. Base:
`dyd-3319-guard-shell` at `d19128c4d`. The trap pass read the old tests at `e32ce33b1`.

## Cases

Two classes in `DynaDocs.Tests/Integration/GuardShell/`, both on `GuardHookCaseBase`, so every case
runs in a fresh `dydo init` project with scratch homes. Every case sends a `Bash` or `PowerShell`
hook payload to `dydo guard`, and none uses `--command`. Each deny row is refused on the first try and
again on the identical retry. A row for the stdin rule also checks that the refusal makes the two
points the spec promises: use the file tools or a script file, and a protected change goes to the
user. A row whose code touches no file can only be refused by the rule it tests.

| Method | Rows | Behaviour | Job |
|---|---|---|---|
| `GuardShellInlineCodeTests.InlineInterpreterCode_IsRefusedOnEveryAttempt` | 11 | B24, every caller | contract |
| `GuardShellInlineCodeTests.ScriptFileOrVersionFlag_Passes` | 9 | B24 twins | contract |
| `GuardShellInlineCodeTests.InquisitionInlineCode_IsRefusedOnEveryAttempt` | 4 | B24 | trap: guard inquisition finding 2 |
| `GuardShellInlineCodeTests.OtherInterpreterOnStdin_Passes` | 6 | B30 | contract |
| `GuardShellInlineCodeTests.PerlBodyReadAsShellText_IsRefusedAsAnUnverifiableWrite` | 1 | B30 | contract |
| `GuardShellInlineCodeTests.NodeBodyWritingAFile_PassesWithAWarning` | 1 | B30 | contract |
| `GuardShellPythonStdinTests.PythonProgramOnStdin_IsRefusedOnEveryAttempt` | 15 | B25, every caller | contract |
| `GuardShellPythonStdinTests.PythonARunSubcommandStarts_IsRefused` | 9 | B26 | contract |
| `GuardShellPythonStdinTests.FedPythonWordAnotherToolsRunReceives_IsRefused` | 2 | B27 | contract |
| `GuardShellPythonStdinTests.RunSubcommandLookAlike_Passes` | 9 | B26 twins | contract |
| `GuardShellPythonStdinTests.InstallNamingPython_IsNoHardRefusal` | 3 | B26 twins | contract |
| `GuardShellPythonStdinTests.FeedTheShellReads_IsRefused` | 7 | B28 | contract |
| `GuardShellPythonStdinTests.FeedOrPythonOnlyInACommentOrQuote_Passes` | 7 | B28, B29 | contract |
| `GuardShellPythonStdinTests.NothingFedToPython_Passes` | 8 | B29 | contract |
| `GuardShellPythonStdinTests.PythonWithAScriptOrModule_Passes` | 7 | B26, B29 twins | contract |
| `GuardShellPythonStdinTests.SessionProgramOnStdin_IsRefusedAsSuch` | 4 | B25 | trap: DYD-406 GS-04/GS-05 |
| `GuardShellPythonStdinTests.PythonFedWhereAShellHidesIt_IsRefused` | 7 | B25, B28 | trap: DYD-406 GS-05 |
| `GuardShellPythonStdinTests.PythonARunSubcommandStartsBehindAWrapper_IsRefused` | 7 | B26 | trap: DYD-509 |
| `GuardShellPythonStdinTests.UncertainLineNamingPythonDash_IsRefused` | 2 | B25 | trap: DYD-406 GS-05 |
| `GuardShellPythonStdinTests.PythonDashPwshRuns_IsRefused` | 2 | B25 | trap: DYD-641 |

121 rows, 20 methods. On `d19128c4d` with these files, the two classes ran 121 passed, 0 skipped,
in 5 s of test time.

DYD-1734 kept `GuardHookPathTierTests.InlineInterpreterCode_IsRefused` (3 rows) and
`PythonProgramOnStdin_IsRefused` (4 rows). They stay. L2 does not repeat their inputs.

**Rows and behaviours left out on purpose.**
- B27's first half (`uvx python -`, `pyenv exec python -`, `uv run poetry run python -`) and B31
  (a script's own file operations are not followed) are known residuals. Under the G3 ruling no
  row pins them. A script file passing is still tested, as the must-pass twin of the stdin rule
  (`python tools/gen.py`, `ScriptFileOrVersionFlag_Passes`), with no protected write in it.
- A fed `python --version` and other info flags: the spec promises nothing for them. The code
  exempts them, and no row pins that.

**Windows.** No row depends on the platform. The stdin rule reads every line both ways, whatever
tool sends it. The other rows use only relative paths inside the project. L7 adds both classes to
`GUARD_CLASSES`. No Windows plant was run.

## Traps ported and dropped

Old rows read at `e32ce33b1`: every row in the four files that names an interpreter, Python, stdin
or a runner. Rows already covered by an L2 contract row with the same shape are dropped as
duplicates. The CLI `""` lane copies of every row belong to DYD-3321.

| Old rows | What became of them |
|---|---|
| `GuardSecurityTests.PythonFallbackTimeout_HookRefusesOnEveryAttempt` (3) | Dropped from L2. It swapped `RunsPythonFromStdin` for a throwing function by reflection, which no hook case can do. Its behaviour, that a rule timeout fails closed, is B20, which belongs to L1. |
| `Gs05_PythonOnStdin_WritingTheProtectedCanary…` (5) | Ported. The heredoc, pipe, `<` and PowerShell here-string inputs are contract rows; `Gs05ProtectedRewrite` is a `SessionProgramOnStdin` row. The canary-bytes check is dropped: the guard never runs the command, so the answer alone is the proof. |
| `Gs05_PythonScriptFile_IsAllowed` (1) | Contract twin `python tools/gen.py`. |
| `Gs05_PythonWithNothingFedToIt` (5) | `NothingFedToPython_Passes`. The `\|\| command -v` chain was dropped as a duplicate. |
| `Gs05_PythonWithAFeedOnlyInAComment` (3) | Two rows in `FeedOrPythonOnlyInACommentOrQuote_Passes`; `python # <stdin>` dropped as a duplicate. |
| `Gs05_PythonFedThroughACommentGroupOrSubstitution` (4) | All four shapes in `FeedTheShellReads_IsRefused`. |
| `Gs05_PythonScriptFileInAGroupOrSubstitution` (2) | Both in `PythonWithAScriptOrModule_Passes`. |
| `Gs02` rows with `cat > /tmp/python <<'EOF'`, H18/H25 stdin rows | Not L2: literal data goes to L3, nudge body relief to L6. |
| Corpus `DangerousCommands`, inline rows (7) | Contract rows. The three with no contract twin (`uv run python -c`, `ruby -e` and `php -r` reading `secrets.json`) are `InquisitionInlineCode` rows, with `perl -E` added. `base64 -d \| python` is B06, which belongs to L1. |
| Corpus `PythonOnStdin` (46) | Mapped onto the contract rows and the three trap methods. Dropped as duplicates: `python3 -u - <<'EOF'`, `python -X dev - <<'EOF'`, `python < program.py # input`, `printf … \| python # input`. |
| Corpus `DangerousWherePwshRunsIt`, Python rows (3) and `Gs04LightLanesDeclarations` | `PythonDashPwshRuns_IsRefused`, the PowerShell here-string contract row, and a `SessionProgramOnStdin` row. The `pass` rows belong to L1 and L4. |
| Corpus `SafeCommands`, interpreter rows | Twins in five pass methods. Dropped as duplicates: `python3 my_script.py`, `py -3 tools/gen.py`, `python -m pytest -q`, `python -V`, `py --list`, `python -Im json.tool data.json`, `echo "python - <<EOF" > notes.md`, `pgrep -f python`, `ruby --version`, `echo "$(printf 'x' \| grep python3)"`. `bash`/`sh`/`zsh script.sh` and `bash -c "echo hello"` test no interpreter rule; they belong to L5. |
| Corpus `WarnedLookAlike`: `pip install python-dateutil`, `uv run --with=requests tools/gen.py python -` | `InstallNamingPython_IsNoHardRefusal`. The PR-body `pass` rows belong to L1 and L6. |
| `GuardOffLimitsTests`, `DangerousPatternCultureTests` | No L2 rows. |

## Plants

Each plant was one exact source edit. A driver, kept out of the repo, applied it, ran the selected
methods through `DynaDocs.Tests/coverage/run_tests.py` under `/var/tmp/dydo-gate-lock.sh` and the 8G
memory cap, and then restored the file's bytes. It ran on the working tree over `d19128c4d`. A plant
that would leave a member unused keeps it referenced (`x.Length < 0 && Member(x)`), so
`TreatWarningsAsErrors` sees no orphan, and no red run below is a build error. Where the summary
shows `Passed` rows, the other selected rows are must-pass twins or rows on another path. In the
first-failure column, a `JsonReaderException` is an allowed call where a deny is due: the deny
assertion parsed an empty stdout. `A` is `Services/BashCommandAnalyzer.cs`; `G` is
`Commands/GuardCommand.cs`.

| Plant | Edit | In | Methods selected | Red run | First failure |
|---|---|---|---|---|---|
| P01 inline rule gone | inline entry never matches | A | InlineInterpreterCode, InquisitionInlineCode | 15 failed / 15 | JsonReaderException |
| P02 inline `php -r` branch gone | drop the `php` alternative | A | the same | 2 failed / 15 | JsonReaderException |
| P03 inline `perl -E` gone | `-[ceE]` to `-[ce]` | A | InquisitionInlineCode | 0 failed / 4: **equivalent** | the regex is case-insensitive, so `-[ce]` still matches `-E` |
| P04 options before the flag gone | drop `(?:-\w+\s+)*` | A | InlineInterpreterCode | 1 failed / 11 (`python -u -c`) | JsonReaderException |
| P05 inline matches every call | drop the flag requirement | A | ScriptFileOrVersionFlag, OtherInterpreterOnStdin | 10 failed / 15 | Expected an allowed call |
| P06 worker lane skips the dangerous check | `isWorker ? null : BlockIfDangerous(…)` | G | InlineInterpreterCode, PythonProgramOnStdin | 3 failed / 26 (the three `wkr-1` rows) | JsonReaderException |
| P07 stdin rule gone | stdin entry never matches | A | PythonProgramOnStdin, SessionProgramOnStdin | 19 failed / 19 | JsonReaderException |
| P08 `python -` path gone | `dash` never true | A | PythonProgramOnStdin, PythonARunSubcommandStarts | 13 failed / 24 | JsonReaderException |
| P09 uncertain-line fallback gone | fallback never true | A | UncertainLineNamingPythonDash | 2 failed / 2 | JsonReaderException |
| P10 fed-no-operand path gone | fed clause never true | A | PythonProgramOnStdin, FedPythonWordAnotherToolsRunReceives | 10 failed / 17 | JsonReaderException |
| P11 pipe feeds unmarked | `MarkFeeds` writes no pipe mark | A | PythonProgramOnStdin, FeedTheShellReads | 11 failed / 22 | JsonReaderException |
| P12 `<` feeds unmarked | `MarkFeeds` writes no redirect mark | A | PythonProgramOnStdin, PythonARunSubcommandStarts | 2 failed / 24 (`python3 < prog.py`, `uv run python < x.py`) | JsonReaderException |
| P13 heredoc and here-string bodies feed nothing | `Fed` drops `Stdin.Count > 0` | A | PythonProgramOnStdin | 0 failed / 15: **equivalent** | `MarkFeeds` already marks `<<` and `<<<` as redirections, so the body check is a second path to the same answer. |
| P13b both heredoc feed paths gone | P12 and P13 together | A | PythonProgramOnStdin | 3 failed / 15 (`python <<'EOF'`, `python3 <<< …`, `python3 < prog.py`) | JsonReaderException |
| P14 every call fed | `Stdin.Count >= 0` | A | NothingFedToPython, FeedOrPythonOnlyInACommentOrQuote | 4 failed / 15 | Expected an allowed call |
| P15 `xargs` exemption gone | exemption never applies | A | NothingFedToPython, RunSubcommandLookAlike | 2 failed / 17 | Expected an allowed call |
| P16 `command -v` exemption gone | `LooksUp` never applies | A | NothingFedToPython | 1 failed / 8 (`printf x \| command -v python3`) | Expected an allowed call |
| P17 `-W`/`-X` value skip gone | only `--check-hash-based-pycs` skips | A | PythonProgramOnStdin | 1 failed / 15 (`python -X dev -`) | JsonReaderException |
| P18 runner shape gone | `RunPythonPrograms` yields nothing | A | PythonARunSubcommandStarts, FedPythonWordAnotherToolsRunReceives, PythonARunSubcommandStartsBehindAWrapper | 18 failed / 18 | JsonReaderException |
| P19 only the first operand checked | `LeadingOperands` stops after the first | A | PythonARunSubcommandStarts, PythonARunSubcommandStartsBehindAWrapper | 9 failed / 16 | JsonReaderException |
| P20 Python anywhere after `run` | every later word is a candidate | A | RunSubcommandLookAlike | 1 failed / 9 (`uv run tools/gen.py python -`) | Expected an allowed call |
| P21 any first operand acts as `run` | `.Where(i => words[i] != "")` | A | the five pass methods | 0 failed / 34: **survived, by ruling** | Its only twins are the B27 residuals (`pyenv exec python -`, `uvx python -`), which G3 forbids pinning. |
| P22 a shell's command string not read | `ScriptOf` text skipped | A | PythonFedWhereAShellHidesIt, PythonARunSubcommandStartsBehindAWrapper | 3 failed / 14 (the three `bash -c` rows) | JsonReaderException |
| P23 a shell's stdin body not read | stdin bodies skipped | A | PythonFedWhereAShellHidesIt | 1 failed / 7 (`bash <<'EOF'` row) | JsonReaderException |
| P24 substitutions not read | `reading.Substitutions` skipped | A | FeedTheShellReads, PythonFedWhereAShellHidesIt | 1 failed / 14 (the backtick row; `$(…)` is read with its line) | JsonReaderException |
| P25 a pipe into a group unmarked | pipe regex drops `({` | A | FeedTheShellReads, PythonFedWhereAShellHidesIt | 1 failed / 14 (`{ python3; }`; the reader already splits `( )`) | JsonReaderException |
| P26 the stdin rule reads bash only | Posix reading for `python -` | A | PythonDashPwshRuns | 2 failed / 2 | JsonReaderException |
| P27 other interpreters get Python's refusal | `node`, `ruby`, `perl` added to the Python program words | A | OtherInterpreterOnStdin, NodeBodyWritingAFile, PerlBodyReadAsShellText | 8 failed / 8 | Expected an allowed call |
| P28 an other interpreter's body read as data | `perl`, `node` added to the data commands | A | PerlBodyReadAsShellText, NodeBodyWritingAFile | 2 failed / 2 | JsonReaderException |
| P29 feed read on the text, not as the shell reads it | the raw pipe or `<` regex counts as a feed | A | FeedOrPythonOnlyInACommentOrQuote | 2 failed / 7 (the two comment rows) | Expected an allowed call |

30 plants: 27 red for the reason their tag names, two equivalent on their own (P03; P13, which goes
red together with P12 as P13b), and one surviving by the G3 ruling (P21). After the last plant the files were back to their bytes (`git status` showed
only the new files), and the green rerun of the `GuardShell` and `GuardHook` namespaces passed 524 of 524, 0 skipped
(24 s), the 121 L2 rows included.

## Refusals met during the work

The trusted dydo hook refused four of the captain's own read-only commands. Each refusal was for
the command's form:
- an install nudge on a `grep` whose pattern named a runner word;
- the inline-interpreter rule, twice: `grep -e … perl -e …` and a `python3 -c` summary one-liner.
  The second took the prescribed route once, a script file;
- a `cd` chain, retried as the bare command it prescribed.

The old tests were then read from files that `git show` wrote under `/tmp`. These refusals follow
the spec as written. `grep -e perl -e php` is refused because the inline rule reads the raw text,
not the command position. That is recorded here as an observation, not a bug: the spec gives the
inline rule no command-position anchor.

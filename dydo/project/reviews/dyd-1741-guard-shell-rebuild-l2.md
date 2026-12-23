---
area: project
type: reference
---

# DYD-3447 - Guard-shell L2: hidden programs

L2 of [dyd-1741-guard-shell-rebuild.md](./dyd-1741-guard-shell-rebuild.md), for
[DYD-3447](https://linear.app/bodnar-balazs/issue/DYD-3447). It covers B24-B31: inline interpreter
code, and a program an interpreter reads from stdin. It is a separate part file because the area
record is already past the 20,000-byte file limit. By the DYD-3319 ruling, each leaf keeps its own
file, and L7 links the files from an index in the area record. Base: `dyd-3319-guard-shell` at
`d19128c4d`. The trap pass read the old tests at `e32ce33b1`.

## Cases

Two classes in `DynaDocs.Tests/Integration/GuardShell/`, both on `GuardHookCaseBase`, so every case
runs in a fresh `dydo init` project with scratch homes. Every case sends a `Bash` or `PowerShell`
hook payload to `dydo guard`, and none uses `--command`. Each deny row is refused on the first try
and again on the identical retry. A row for the stdin rule also checks that the refusal makes the
two points the spec promises: use the file tools or a script file, and a protected change goes to
the user. A row whose code touches no file can only be refused by the rule it tests.

`I.` is `GuardShellInlineCodeTests`; `S.` is `GuardShellPythonStdinTests`.

| Method | Rows | Behaviour | Job |
|---|---|---|---|
| `I.InlineInterpreterCode_IsRefusedOnEveryAttempt` | 11 | B24, every caller | contract |
| `I.ScriptFileOrVersionFlag_Passes` | 8 | B24 twins | contract |
| `I.InquisitionInlineCode_IsRefusedOnEveryAttempt` | 4 | B24 | trap: guard inquisition finding 2 |
| `I.OtherInterpreterOnStdin_Passes` | 6 | B30 | contract |
| `I.PerlBodyReadAsShellText_IsRefusedAsAnUnverifiableWrite` | 1 | B30 | contract |
| `I.NodeBodyWritingAFile_PassesWithAWarning` | 1 | B30 | contract |
| `S.PythonProgramOnStdin_IsRefusedOnEveryAttempt` | 15 | B25, every caller | contract |
| `S.PythonARunSubcommandStarts_IsRefused` | 9 | B26 | contract |
| `S.FedPythonWordAnotherToolsRunReceives_IsRefused` | 2 | B27 | contract |
| `S.RunSubcommandLookAlike_Passes` | 8 | B26 twins | contract |
| `S.PythonDashAsAnotherCommandsArgument_Passes` | 2 | B25, B26 twins | contract |
| `S.InstallNamingPython_IsNoHardRefusal` | 2 | B26 twins | contract |
| `S.ScriptARunSubcommandStartsWithPythonAfterIt_IsNoHardRefusal` | 1 | B26 twin | trap: DYD-509 look-alike |
| `S.PipeIntoAGroupOrSubstitution_IsRefused` | 5 | B28 | contract |
| `S.FeedTheShellReads_IsRefused` | 2 | B28 | contract |
| `S.FeedOrPythonOnlyInACommentOrQuote_Passes` | 6 | B28, B29 | contract |
| `S.UnfedPython_Passes` | 2 | B29 | contract |
| `S.CommandThatOnlyNamesPython_Passes` | 5 | B29 | contract |
| `S.XargsSuppliesThePythonScript_Passes` | 2 | B29 | contract |
| `S.PythonWithAScriptOrModule_Passes` | 7 | B26, B29 twins | contract |
| `S.SessionProgramOnStdin_IsRefusedAsSuch` | 4 | B25 | trap: DYD-406 GS-04/GS-05 |
| `S.PythonFedWhereAShellHidesIt_IsRefused` | 6 | B25, B28 | trap: DYD-406 GS-05 |
| `S.PythonwDash_IsRefused` | 1 | B25 | trap: DYD-406 GS-05 |
| `S.PythonARunSubcommandStartsBehindAWrapper_IsRefused` | 7 | B26 | trap: DYD-509 |
| `S.UncertainLineNamingPythonDash_IsRefused` | 2 | B25 | trap: DYD-406 GS-05 |
| `S.PythonDashPwshRuns_IsRefused` | 2 | B25 | trap: DYD-641 |

121 rows in 26 methods. Round 1 (DYD-3462) regrouped them so that each `Job` tag is true of every
row in its method. On `d19128c4d` with these files, the two classes ran 121 passed, 0 skipped, in
5 s of test time.

DYD-1734 kept `GuardHookPathTierTests.InlineInterpreterCode_IsRefused` (3 rows) and
`PythonProgramOnStdin_IsRefused` (4 rows). They stay. L2 repeats three of their inputs:
`perl -e 'print 1'`, the `uv run python - <<'EOF'` heredoc and `uv run python -m pytest`. The
repeats add assertions DYD-1734's rows do not make. L2's deny rows also check the identical retry.
Its stdin rows check the refusal's guidance, so they go red when another rule refuses first (P05).
The repeated pass row is one of the runner look-alikes that P05 and P33 redden (DYD-3464).

**Left out on purpose.** B27's first half (`uvx python -`, `pyenv exec python -`, `uv run poetry
run python -`) and B31 (a script's own file operations are not followed) are known residuals, and
under the G3 ruling no row pins them. A script file passing is still tested, as the must-pass twin
of the stdin rule, with no protected write in it. A fed `python --version` is not pinned either: the
spec promises nothing for it.

**Windows.** No row depends on the platform. The stdin rule reads every line both ways, whatever
tool sends it, and the other rows use only relative paths inside the project. L7 adds both classes
to `GUARD_CLASSES`. No Windows plant was run.

## Traps ported and dropped

Old rows read at `e32ce33b1`: every row in the four files that names an interpreter, Python, stdin
or a runner. A row that an L2 row of the same shape already covers is dropped as a duplicate. The
CLI `""` lane copies belong to DYD-3321.

| Old rows | What became of them |
|---|---|
| `GuardSecurityTests.PythonFallbackTimeout_HookRefusesOnEveryAttempt` (3) | Dropped from L2. It swapped `RunsPythonFromStdin` for a throwing function by reflection, which no hook case can do. Its behaviour, that a rule timeout fails closed, is B20, which belongs to L1. |
| `Gs05_PythonOnStdin_WritingTheProtectedCanary…` (5) | Ported. The heredoc, pipe, `<` and PowerShell here-string inputs are contract rows; `Gs05ProtectedRewrite` is a `SessionProgramOnStdin` row. The canary-bytes check is dropped: the guard never runs the command, so the answer is the proof. |
| `Gs05_PythonScriptFile_IsAllowed` (1) | Contract twin `python tools/gen.py`. |
| `Gs05_PythonWithNothingFedToIt` (5) | `UnfedPython`, `CommandThatOnlyNamesPython` and `XargsSuppliesThePythonScript`. The `\|\| command -v` chain was dropped as a duplicate. |
| `Gs05_PythonWithAFeedOnlyInAComment` (3) | Two `FeedOrPythonOnlyInACommentOrQuote` rows; `python # <stdin>` dropped as a duplicate. |
| `Gs05_PythonFedThroughACommentGroupOrSubstitution` (4) | The group and substitution shapes in `PipeIntoAGroupOrSubstitution`, the comment shape in `FeedTheShellReads`. |
| `Gs05_PythonScriptFileInAGroupOrSubstitution` (2) | Both in `PythonWithAScriptOrModule`. |
| `Gs02` rows with `cat > /tmp/python <<'EOF'`, H18/H25 stdin rows | Not L2: literal data goes to L3, nudge body relief to L6. |
| Corpus `DangerousCommands`, inline rows (7) | Contract rows. The three with no contract twin (`uv run python -c`, and `ruby -e` and `php -r` reading `secrets.json`) are `InquisitionInlineCode` rows, with `perl -E` added. `base64 -d \| python` is B06, which belongs to L1. |
| Corpus `PythonOnStdin` (46) | Contract rows and the trap methods; `pythonw -` has its own. Dropped as duplicates: `python3 -u - <<'EOF'`, `python -X dev - <<'EOF'`, `python < program.py # input`, `printf … \| python # input`. |
| Corpus `DangerousWherePwshRunsIt`, Python rows (3) and `Gs04LightLanesDeclarations` | `PythonDashPwshRuns`, the PowerShell here-string contract row, and a `SessionProgramOnStdin` row. The `pass` rows belong to L1 and L4. |
| Corpus `SafeCommands`, interpreter rows | Twins in the pass methods. Dropped as duplicates: `python3 my_script.py`, `py -3 tools/gen.py`, `python -m pytest -q`, `python -V`, `py --list`, `python -Im json.tool data.json`, `echo "python - <<EOF" > notes.md`, `pgrep -f python`, `ruby --version`, `echo "$(printf 'x' \| grep python3)"`. The `bash`, `sh` and `zsh` script rows test no interpreter rule; they belong to L5. |
| Corpus `WarnedLookAlike`: `pip install python-dateutil`; `uv run --with=requests tools/gen.py python -` | The first is an `InstallNamingPython` row. The second keeps its DYD-509 provenance as its own trap. The PR-body `pass` rows belong to L1 and L6. |
| `GuardOffLimitsTests`, `DangerousPatternCultureTests` | No L2 rows. |

## Plants

Each plant was one exact source edit. A driver, kept out of the repo, applied it and ran both whole
classes, all 121 rows, through `run_tests.py` under `/var/tmp/dydo-gate-lock.sh` and the 8G memory
cap. It recorded every failing row, then restored the file's bytes. The runs were made in round 2,
on the working tree over `9f1b96a5d`. A plant that would leave a member unused keeps it referenced
(`x.Length < 0 && …`), and no red run was a build error. A red deny row was allowed, or refused
without the stdin guidance. A red pass row was refused. `A` is `Services/BashCommandAnalyzer.cs`
and `G` is `Commands/GuardCommand.cs`.

| Plant | Edit | Red rows |
|---|---|---|
| P01 | A: inline rule never matches | 15 |
| P02 | A: `php -r` branch dropped | 2 |
| P03 | A: `-[ceE]` to `-[ce]` | 0, equivalent: the regex ignores case |
| P04 | A: no options before the inline flag | 1 |
| P05 | A: inline rule matches every interpreter call | 69 |
| P06 | G: worker lane skips the dangerous check | 3, the `wkr-1` rows |
| P07 | A: stdin rule never matches | 55 |
| P08 | A: `python -` path never true | 25 |
| P09 | A: uncertain-line fallback never true | 2 |
| P10 | A: fed-no-operand path never true | 28 |
| P11 | A: pipes not marked as feeds | 22 |
| P12 | A: `<` not marked as a feed | 4 |
| P13 | A: heredoc bodies not feeds | 0, equivalent: `<<` is already marked as `<` |
| P13b | A: P12 and P13 together | 6 |
| P14 | A: every call fed | 4 |
| P15 | A: no `xargs` exemption | 2 |
| P16 | A: no `command -v` exemption | 1 |
| P17 | A: `-W`/`-X` take no value | 1 |
| P18 | A: runner shape yields nothing | 18 |
| P19 | A: only the first operand checked | 9 |
| P20 | A: any word after `run` may be Python | 2 |
| P21 | A: any first operand acts as `run` | 1, `echo example python -` (round 1's counterexample) |
| P22 | A: a shell's command string not read | 3 |
| P23 | A: a shell's stdin body not read | 1 |
| P24 | A: substitutions not read | 1, the backtick row |
| P25 | A: a pipe into `{` not marked | 1 |
| P26 | A: the stdin rule reads bash only | 2 |
| P27 | A: `node`, `ruby`, `perl` read as Python | 8 |
| P28 | A: `perl` and `node` bodies as data | 2 |
| P29 | A: a raw pipe or `<` counts as a feed | 2 |
| P30 | A: a Python word anywhere is the program | 5 |
| P31 | A: `python -` in the text always refuses | 7 |
| P32 | A: `pythonw` not Python | 1 |
| P33 | A: any Python word refuses | 36 |
| P35 | A: `php` matches every call | 1 |

35 plants: 33 red, and P03 and P13 equivalent on their own. P13 goes red together with P12, as
P13b. P33 and P35 ran after the install row became `uv pip install python-dotenv`. Before that change, no plant reddened the
install method. Afterwards every method has a red plant:

| Method | Plants that redden its rows |
|---|---|
| `I.InlineInterpreterCode` | P01, P02, P04, P06 |
| `I.ScriptFileOrVersionFlag` | P05, P33, P35 |
| `I.InquisitionInlineCode` | P01, P02 |
| `I.OtherInterpreterOnStdin` | P05, P27 |
| `I.PerlBodyReadAsShellText`, `I.NodeBodyWritingAFile` | P05, P27, P28 |
| `S.PythonProgramOnStdin` | P05-P08, P10-P12, P13b, P17 |
| `S.PythonARunSubcommandStarts` | P05, P07, P08, P10-P12, P18, P19, P13b |
| `S.FedPythonWordAnotherToolsRunReceives` | P07, P10, P11, P18 |
| `S.RunSubcommandLookAlike` | P05, P20, P30, P31, P33 |
| `S.PythonDashAsAnotherCommandsArgument` | P05, P21, P30, P31, P33 |
| `S.InstallNamingPython` | P33 |
| `S.ScriptARunSubcommandStartsWithPythonAfterIt` | P05, P20, P30, P31 |
| `S.PipeIntoAGroupOrSubstitution` | P07, P10, P11, P24, P25 |
| `S.FeedTheShellReads` | P05, P07, P10-P12, P13b |
| `S.FeedOrPythonOnlyInACommentOrQuote` | P05, P14, P29, P31, P33 |
| `S.UnfedPython` | P05, P14, P33 |
| `S.CommandThatOnlyNamesPython` | P16, P30, P33 |
| `S.XargsSuppliesThePythonScript` | P15, P33 |
| `S.PythonWithAScriptOrModule` | P05, P31, P33 |
| `S.SessionProgramOnStdin` | P05, P07, P08 |
| `S.PythonFedWhereAShellHidesIt` | P05, P07, P08, P10, P11, P22, P23 |
| `S.PythonwDash` | P07, P08, P32 |
| `S.PythonARunSubcommandStartsBehindAWrapper` | P05, P07, P08, P10-P12, P18, P19, P22, P13b |
| `S.UncertainLineNamingPythonDash` | P05, P07, P09 |
| `S.PythonDashPwshRuns` | P05, P07, P08, P26 |

Every row but two went red under at least one plant: `poetry run pytest` and `gh run list` in
`RunSubcommandLookAlike`. They name no Python word, so the stdin rule skips them before reading the
line, and only a plant that refuses runs with no Python at all could redden them. After the last
plant `git status` showed only the L2 files, and the green rerun passed 121 of 121.

## Refusals met during the work

The trusted dydo hook refused four of the captain's own read-only commands, each for its form:
- an install nudge on a `grep` whose pattern named a runner word;
- the inline rule twice: a `grep -e … perl -e …`, and a `python3 -c` summary, which took the
  prescribed route once, a script file;
- a `cd` chain, retried as the bare command it named.

After the first two refusals, the old tests were read from copies that `git show` wrote under
`/tmp`. The coordinator recorded on DYD-3319 that this changed the data source, which is outside the
refusal rule. Old files are now read only with `git show e32ce33b:<literal path>`.

`grep -e perl -e php` is refused because the inline rule reads the raw text. The spec gives that
rule no command-position anchor, so this is an observation, not a bug.

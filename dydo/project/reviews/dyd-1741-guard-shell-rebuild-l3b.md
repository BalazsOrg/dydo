---
area: project
type: reference
---

# DYD-3482 - Guard-shell L3b: single-quoted line relief

The second half of L3 in [dyd-1741-guard-shell-rebuild.md](./dyd-1741-guard-shell-rebuild.md), for
[DYD-3482](https://linear.app/bodnar-balazs/issue/DYD-3482). L3a
([DYD-3448](https://linear.app/bodnar-balazs/issue/DYD-3448)) holds B32-B41 and B51. Base:
`dyd-3319-guard-shell` at `d19128c4d`. The trap pass read the old tests at `e32ce33b1`. By the
DYD-3319 records ruling, each leaf keeps its own file and L7 indexes them; the area record is not
edited.

**Scope:** B42-B49, the single-quoted `sed`/`printf`/`echo` line relief (bash 4), and the B50
residual for a relieved write.

## Cases

Three classes in `DynaDocs.Tests/Integration/GuardShell/`, all on `LineReliefCaseBase`, which sits on
`GuardHookCaseBase`. So every case runs in a fresh `dydo init` project with scratch homes. Every
case is a hook payload to `dydo guard`: `Bash`, `PowerShell`, or Codex's `shell_command` carrying a
`["pwsh", "-Command", …]` envelope. None uses `--command`. A deny row is refused on the first try
and again on the identical retry. An unverifiable-write row also checks that the reason names
verification and no path tier.

The relief rows are built so that only the relief decides them. Each writes `notes.md`, an ordinary
file, and holds a substitution or a variable only inside single quotes. Relieved, the line passes;
unrelieved, the bypass rule refuses the write. The pass twins use `$(…)`, because a `$HOME` inside
some quoted texts is not found even without relief, so a `$HOME` twin proved nothing (found by P01).

**Duplicated base.** `LineReliefCaseBase` repeats L3a's `LiteralDataCaseBase` refusal and allow
helpers, since L3a (https://github.com/BalazsOrg/dydo/pull/492) was not merged when this leaf
started. It adds a payload overload and `PwshEnvelope`. L7 folds the two into one base.

`R.` is `GuardShellLineReliefTests`, `C.` `GuardShellLineReliefCommandTests`, `S.`
`GuardShellLineReliefSearchTests`.

| Method | Rows | Behaviour | Job |
|---|---|---|---|
| `R.OneDataCommand_ItsSingleQuotedTextIsLiteral` | 8 | B42, every caller | contract |
| `R.OneDataCommandInAPwshEnvelope_ItsSingleQuotedTextIsLiteral` | 1 | B42 | contract |
| `R.LineThatIsMoreThanOneSimpleCommand_KeepsItsQuotesSearched` | 16 | B42, every caller | contract |
| `R.StateChangeBeforeTheDataCommand_KeepsItsQuotesSearched` | 7 | B42 | trap: DYD-422 seat 2 |
| `R.BreakCharacterOutsideSingleQuotes_KeepsThemSearched` | 10 | B43 | contract |
| `R.BreakCharacterInsideSingleQuotes_IsLiteral` | 5 | B43 twin | contract |
| `R.StatementAfterABareCarriageReturn_IsRefused` | 4 | B43 | trap: DYD-422 narrow seat |
| `R.TextEitherShellMayReadOtherwise_KeepsTheQuotesSearched` | 12 | B46 | contract |
| `R.TextAShellMayReadOtherwise_InsideSingleQuotes_IsLiteral` | 1 | B46 twin | contract |
| `R.ExpandingOptionOrOperand_KeepsTheQuotesSearched` | 4 | B46 | trap: DYD-422 seat B |
| `R.QuoteOnlyOneReadingHolds_IsSearched` | 6 | B42 both readings | contract |
| `R.PwshEnvelopeOnlyBashReadsAsData_IsRefused` | 3 | B42 both readings | trap: DYD-422 seat D |
| `C.SedOnTheClosedList_IsLiteral` | 12 | B44 | contract |
| `C.SedOffTheClosedList_KeepsItsQuotesSearched` | 13 | B44 | contract |
| `C.SedThatRunsOrRenames_IsRefused` | 8 | B44 | trap: DYD-422 seats 1 and 4 |
| `C.PrintfWithNoOptionAndNoN_IsLiteral` | 3 | B45 | contract |
| `C.PrintfWithAnOptionOrN_KeepsItsQuotesSearched` | 6 | B45 | contract |
| `C.PrintfAssigningThroughASubscript_IsRefused` | 4 | B45 | trap: DYD-422 seat 2 |
| `C.EchoWithAParameterWord_KeepsItsQuotesSearched` | 9 | B45 | contract |
| `C.OtherCommand_KeepsItsQuotesSearched` | 3 | B42 (only the three commands) | contract |
| `S.DecodeOrEncodedBreakInLiteralData_IsStillFound` | 4 | B47 | contract |
| `S.ProtectedChangeASubstitutionInLiteralDataWouldMake_IsRefused` | 4 | B47, every caller | contract |
| `S.GuardedDestinationOfALiteralLine_IsRefused` | 3 | B47 | contract |
| `S.Gs02SedWriteChainedWithGit_IsRefused` | 7 | B48 | trap: DYD-406 GS-02 |
| `S.TextOutsideARelievedLine_IsSearchedAsBefore` | 12 | B49 | contract |
| `S.CommandStringOrRunner_IsSearchedAsBefore` | 16 | B49, every caller | contract |
| `S.DataFedToAProgram_IsSearched` | 7 | B49 | contract |
| `S.EscapedApostrophesAroundASubstitution_AreRefusedForEveryCaller` | 3 | B49 | contract |
| `S.EscapedApostrophesAroundASubstitution_AreRefusedInAPwshEnvelope` | 1 | B49 | contract |

192 rows in 29 methods. The three classes ran 192 passed, 0 skipped, in 9 s of test time per run.
The whole-suite result is in the PR body.

"Every caller" means the method holds a `wkr-1` worker row beside the top-level rows. Both lanes
share `GuardCommand.AnalyzeAndCheckBashOperations`, so one set of plants covers both.

**Left out on purpose.**

- B50: a literal written by a relieved line into a file a later call runs, such as
  `printf '%s' '$(...)' > .git/hooks/pre-commit`. By the G3 ruling, no row pins a known
  pass-through; it is one line under the area record's Known residuals.
- The rows the findings below contradict. Their reproductions are on the tickets, so a fix can
  land with its own test: the `|&` row of B42 (DYD-3484), and the `sed -ni.bak`, `--in-place=.bak`,
  `--in`, `-Ei` and `-nEi` rows of B44 (DYD-3483). `C.SedOnTheClosedList` uses `-E -i` and
  `-n -E -i` in place of the clusters, and `C.SedOffTheClosedList` uses `-n -i.bak`.
- `sed -i -- 's/…/'`: the spec lists neither `--` nor its absence, so no row decides it.
- `Echo` in another case, which the guard does not relieve; the spec does not say whether case
  matters.

**Windows.** No row depends on the platform: every path is relative and inside the project. No
Windows plant was run. L7 adds the three classes to `GUARD_CLASSES`.

**Coding standards.** `dydo/guides/coding-standards.md`, a code-writer must-read, does not exist at
this base, so it could not be read (L3a found the same).

## Findings filed

| Ticket | What | Severity |
|---|---|---|
| [DYD-3483](https://linear.app/bodnar-balazs/issue/DYD-3483) | `sed -ni`, `-ni.bak`, `-Ei`, `--in` and `--in-place=SUFFIX` are not extracted as writes, so `sed -ni 's/x/y/' dydo/index.md` passes. | important (protected write passes) |
| [DYD-3484](https://linear.app/bodnar-balazs/issue/DYD-3484) | The command after bash's `\|&` is not analysed, so `echo x \|& tee dydo/index.md` passes. | important (protected write passes) |
| [DYD-3485](https://linear.app/bodnar-balazs/issue/DYD-3485) | A quoted echo operand starting with `-` (`echo a 'b' '-n $HOME' > notes.md`) takes the relief away. PowerShell reads no quoted word as a parameter. | low (false refusal) |

The `.env` destination row's reason is `BLOCKED: Command references off-limits …`, not the `Path is
off-limits` form B68 names. L5 reported the same nit, so the row checks only `off-limits`.

## Traps ported and dropped

Old rows read at `e32ce33b1` with `git show e32ce33b:<literal path>`: every row in the four files
that holds a single-quoted `sed`, `printf` or `echo` line, and the GS-02 rows L3a handed on. Rows of
one shape that another row already covers are dropped as duplicates. The CLI `""` lane copies belong
to DYD-3321.

| Old rows | What became of them |
|---|---|
| `Gs02_SingleQuotedLiteralDataWrite_IsAllowed` (3) | `R.OneDataCommand` (Bash, PowerShell). |
| `Gs02_SingleQuotedLiteralDataWrite_ToAGuardedPath_IsStillDenied` (4) | `S.GuardedDestinationOfALiteralLine` and `S.ProtectedChangeASubstitution…`. The off-limits `sed` destination was dropped as a duplicate of the `.env` row. |
| `Gs02_SingleQuotedSetContentWrite_IsDeniedAsOnMaster` | Dropped: `Set-Content` is no relief command, the same shape as `C.OtherCommand`. |
| `Gs02_SingleQuotedTextAProgramMayRun_*` inline rows (8) | `S.CommandStringOrRunner` and `S.EscapedApostrophes…`. |
| `GuardRetroCommands.Gs02SingleQuotedLiteralLines` (47) | Runners into `S.CommandStringOrRunner`; feeds and process substitution into `S.DataFedToAProgram` (re-aimed at `$(echo x > $OUT)`); `sed e/w/-f` into `C.SedThatRunsOrRenames`; `$'…'`, caret into `R.TextEitherShellMayReadOtherwise`; `<<<`, double-quoted target, `$FILE`, `$(…)` target into `S.TextOutsideARelievedLine`; groups, `&`, loops and continuation into `R.LineThatIsMoreThanOne…`. `awk system()` is covered by the `awk` row. Body rows are L3a's. |
| `GuardRetroCommands.Gs02StateChangingLines` (32) | `printf -v` rows into `C.PrintfAssigningThroughASubscript`; aliases, `enable -n`, `PS4` into `R.StateChangeBeforeTheDataCommand`; `X=1`, `$x = 1;`, `&` into `R.LineThatIsMoreThanOne…`. The other second-command rows are dropped: `;`, `&&`, `\|\|` and `\|` rows cover the shape. |
| `GuardRetroCommands.Gs02WriteThenRunLines` (33) | Dropped as a class: each is a second command after `;` or `&&`, the shape `R.LineThatIsMoreThanOne…` covers. A relieved write into `.git/hooks` alone is B50's residual. |
| `GuardRetroCommands.Gs02OptionLines` (32) | Backup-suffix rows into `C.SedThatRunsOrRenames` and `C.SedOffTheClosedList`; `--follow-symlinks`, `-l`, `-is`, `--in` into `C.SedOffTheClosedList` (`--in` left out, DYD-3483); `printf --` and `echo -x` into `C.PrintfWithAnOptionOrN` and `C.EchoWithAParameterWord`. `grep`, `head` and `git` option rows are second commands, dropped. |
| `GuardRetroCommands.Gs02OptionValueLines` (13) | Dropped: each is a second command after `;`. |
| `GuardRetroCommands.Gs02NarrowedLines` (26) | The two retro constants and five git chains are `S.Gs02SedWriteChainedWithGit`; `grep`/`head`/`git` rows into `S.TextOutsideARelievedLine`. The bare-repo and path variants are second-command duplicates, dropped. |
| `GuardRetroCommands.Gs02ExpandingWordLines` (9) | Four into `R.ExpandingOptionOrOperand`; `*`, `{a,b}`, `~`, `@a` are `R.TextEitherShellMayReadOtherwise` rows. |
| `GuardRetroCommands.Gs02BreakCharacterLines` (13) | Four CR rows into `R.StatementAfterABareCarriageReturn`; the other characters are `R.BreakCharacterOutsideSingleQuotes` rows. |
| `GuardRetroCommands.Gs02PowerShellReadingLines` (2), `Gs02_CodexPwshEnvelope_IsDenied` | `R.QuoteOnlyOneReadingHolds` and `R.PwshEnvelopeOnlyBashReadsAsData`. |
| `Gs02_TextPowerShellMayRun_IsDenied` (12) | Typographic, `--%`, `-OutVariable`, aliases, `$x = 1;`, `&` are rows in `R.` and `C.`. `Echo`'s case is left out (above). |
| `Gs02_RoundFiveApostrophes_*` command-line rows (4), `Gs02_ExpansionBetweenApostrophes` line row | `S.EscapedApostrophes…` and the `don\'t $HOME won\'t` rows of `R.QuoteOnlyOneReadingHolds`. The comment and heredoc variants are L3a's. |
| `Gs02_DynamicWrite_InAnyWordACommandRuns` (5), `Gs02_DynamicWrite_NextToLiteralData` `bash -c` and comment rows | `S.CommandStringOrRunner`, `S.DataFedToAProgram`. The multi-line comment row is a line break, L3a's B40. |
| Corpus `HiddenChangeInEveryReading` single-quoted rows (14), `LiteralDataInEveryReading` (10) | Spread over `R.`, `C.` and `S.` rows as above. `printf … 1> .git/config; git diff` is a second command, dropped. |
| `GuardOffLimitsTests`, `DangerousPatternCultureTests` | No single-quoted relief rows. |

## Plants

Each plant was one exact source edit, or two for P31 and P32, which pair two faults so rows that
one fault alone cannot redden are proved. A driver kept outside the repository applied each plant,
ran the three classes through `run_tests.py` under `/var/tmp/dydo-gate-lock.sh` and the 8G cap,
recorded every failing row, and restored the file's bytes. All 32 ran against the final 192 rows. A
plant that would leave a member unused keeps it referenced (`x.Length < 0 && …`). No red run was a
build error. `A` is `Services/BashCommandAnalyzer.cs`, `G` is `Commands/GuardCommand.cs`.

| Plant | Edit | Red rows |
|---|---|---|
| P01 | A: no line is ever relieved | 37 |
| P02 | A: relief from bash's reading alone | 11 |
| P03 | A: relief from PowerShell's reading alone | 2 |
| P04 | A: a command that pipes its output qualifies | 0, equivalent: the reading already holds two commands |
| P05 | A: heredocs and here-strings allowed on the line | 1 |
| P06 | A: substitutions and process substitutions allowed | 0, equivalent: the reading holds the inner command too |
| P07 | A: the first of several commands qualifies | 10 |
| P08 | A: `$'…'` outside quotes allowed | 1 |
| P09 | A: a lone `&` allowed | 1 |
| P10 | A: glob, brace, tilde and splat allowed | 9 |
| P11 | A: a caret allowed | 1 |
| P12 | A: `--%` allowed | 0, equivalent: pwsh's reading after `--%` holds no quote to pair |
| P13 | A: typographic quotes allowed | 1 |
| P14 | A: a bare CR outside quotes allowed | 0, equivalent: pwsh's reading splits the statement there |
| P15 | A: only a CR counts as a break character | 7 |
| P16 | A: any short sed option on the list | 8 |
| P17 | A: any long sed option on the list | 1 |
| P18 | A: sed flags `e`, `w` and others allowed | 3 |
| P19 | A: text after the `s` command allowed | 6 |
| P20 | A: printf options allowed | 6 |
| P21 | A: printf `%n` allowed | 3 |
| P22 | A: echo parameters allowed in PowerShell's reading | 8 |
| P23 | A: echo flags allowed in bash's reading | 0, equivalent: PowerShell's reading refuses the same words |
| P24 | A: any command qualifies, not only the three | 24 |
| P25 | A: every quote of a relieved sed is data, not only its script | 1 |
| P26 | A: base64 decode searched only outside literal data | 1 |
| P27 | A: `$'\n'` and `%0a` searched only outside literal data | 2 |
| P28 | A: substitutions extracted from the relieved text | 4 |
| P29 | G: the bypass block never fires | 151 |
| P30 | A: hex decode searched only outside literal data | 1 |
| P31 | P04 and P07 together | 13 |
| P32 | P03 and P28 together | 10 |

32 plants: 27 red, and P04, P06, P12, P14 and P23 equivalent by observation. Every method has a red
plant:

| Method | Plants that redden its rows |
|---|---|
| `R.OneDataCommand`, `R.OneDataCommandInAPwshEnvelope`, `R.BreakCharacterInsideSingleQuotes`, `R.TextAShellMayReadOtherwise_InsideSingleQuotes`, `C.SedOnTheClosedList`, `C.PrintfWithNoOptionAndNoN`, `S.GuardedDestinationOfALiteralLine` | P01 |
| `R.LineThatIsMoreThanOneSimpleCommand` | P05, P07, P09, P24, P29, P31 |
| `R.StateChangeBeforeTheDataCommand`, `R.StatementAfterABareCarriageReturn` | P29 |
| `R.BreakCharacterOutsideSingleQuotes` | P15, P29 |
| `R.TextEitherShellMayReadOtherwise` | P08, P10, P11, P13, P29 |
| `R.ExpandingOptionOrOperand` | P10, P29 |
| `R.QuoteOnlyOneReadingHolds` | P02, P03, P29, P32 |
| `R.PwshEnvelopeOnlyBashReadsAsData` | P02, P29 |
| `C.SedOffTheClosedList` | P16-P19, P29 |
| `C.SedThatRunsOrRenames` | P16, P18, P19, P29 |
| `C.PrintfWithAnOptionOrN` | P20, P21, P29 |
| `C.PrintfAssigningThroughASubscript` | P20, P29 |
| `C.EchoWithAParameterWord` | P02, P22, P29 |
| `C.OtherCommand` | P24, P29 |
| `S.DecodeOrEncodedBreakInLiteralData` | P26, P27, P29, P30 |
| `S.ProtectedChangeASubstitutionInLiteralDataWouldMake` | P01, P28, P32 |
| `S.Gs02SedWriteChainedWithGit` | P07, P29, P31 |
| `S.TextOutsideARelievedLine` | P24, P25, P29 |
| `S.CommandStringOrRunner` | P24, P29 |
| `S.DataFedToAProgram` | P29, P31 |
| `S.EscapedApostrophes…` (both) | P32 |

After the last plant, `git diff` of the source was empty, and the green rerun passed 192 of 192.

## Refusals met during the work

The trusted dydo hook refused two of the writer's own commands, each for its form only:

- A `cd` chain before a `grep` of a run log. Its message named the bare command, which was rerun
  once with a literal path and passed.
- An inline `python3 -c` anchor check. Its message said to write a script file, and the check ran
  once as `/tmp/l3b-plants/check_anchors.py`.

Neither changed a data source. Old tests were read only with `git show e32ce33b:<literal path>`.
No container or container network was used; every case is an in-process hook call.

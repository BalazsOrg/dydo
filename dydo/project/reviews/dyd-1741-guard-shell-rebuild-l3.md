---
area: project
type: reference
---

# DYD-3448 - Guard-shell L3a: bypass detection and literal bodies

L3 of [dyd-1741-guard-shell-rebuild.md](./dyd-1741-guard-shell-rebuild.md), for
[DYD-3448](https://linear.app/bodnar-balazs/issue/DYD-3448). Base: `dyd-3319-guard-shell` at
`d19128c4d`. The trap pass read the old tests at `e32ce33b1`. By the DYD-3319 records ruling, each
leaf keeps its own file and L7 indexes them; the area record is not edited.

**Split.** L3 was over one agent's budget, so it was cut before work started, as the ticket allows
(comment on DYD-3448):

- **L3a, this record:** B32, B33 (bypass warn and block), B34-B41 (heredoc and here-string bodies),
  B51 (a data body extracts nothing).
- **L3b, not started:** B42-B49, the single-quoted `sed`/`printf`/`echo` line relief, and the
  relieved-write residual of B50. It writes `dyd-1741-guard-shell-rebuild-l3b.md`.

## Cases

Three classes in `DynaDocs.Tests/Integration/GuardShell/`, all on `LiteralDataCaseBase`, which sits
on `GuardHookCaseBase`, so every case runs in a fresh `dydo init` project with scratch homes. Every
case is a `Bash` or `PowerShell` hook payload to `dydo guard`; none uses `--command`. A deny row is
refused on the first try and again on the identical retry. A bypass-rule row also checks that the
reason names verification and no path tier, so a tier refusal of the same call cannot pass it. Pass
rows put a variable, a substitution or a write in the body, so they pass only if the body is relieved.

`B.` is `GuardShellBypassTests`, `D.` `GuardShellDataBodyTests`, `E.` `GuardShellBodyBoundaryTests`.

| Method | Rows | Behaviour | Job |
|---|---|---|---|
| `B.PatternAlone_WarnsAndProceeds` | 10 | B32, every caller | contract |
| `B.PatternWithAnExtractedChange_IsRefusedAsUnverifiable` | 15 | B33, every caller | contract |
| `B.ChangeToALiteralPath_Proceeds` | 4 | B33 twin | contract |
| `D.QuotedBodyOnlyDataCommandsRead_IsLiteral` | 10 | B34, every caller | contract |
| `D.RetroBodyWrite_IsLiteral` | 4 | B34 | trap: DYD-406 GS-02 |
| `D.ProtectedChangeInAnExpandingBody_IsRefused` | 5 | B35 | contract |
| `D.ExpansionInAnExpandingBody_IsRefusedAsUnverifiable` | 5 | B35 | contract |
| `D.CaseArmInAnExpandingBody_IsRefused` | 4 | B35 | trap: DYD-406 case arms |
| `D.BodyDataCommandsAloneRead_IsData` | 5 | B36 | contract |
| `D.BodyAnotherConsumerReads_IsCode` | 21 | B36, every caller | contract |
| `D.BodyLineNotReadForCertainAsSimpleCommands_IsCode` | 17 | B37 | contract |
| `D.BodyLineAfterBlankOrCommentLines_IsData` | 2 | B37 twin | contract |
| `D.ChangeABodyOnlyNames_IsNotExtracted` | 4 | B51 | contract |
| `D.ProtectedChangeABodyRunnerRuns_IsRefused` | 4 | B51 twin, B36 | contract |
| `E.RunnerNamedInACommentOrArgument_FeedsNothing` | 4 | B38 | contract |
| `E.RunnerConsumerWithACommentAfterIt_KeepsTheBodyAsCode` | 2 | B38 twin | contract |
| `E.CommandBesideTheBodysCommand_IsItsOwn` | 3 | B38 | contract |
| `E.ProtectedChangeAtTheDestinationOrAfterTheTerminator_IsRefused` | 7 | B38, B39 | contract |
| `E.DynamicChangeAtTheDestinationOrAfterTheTerminator_IsRefusedAsUnverifiable` | 4 | B38, B39 | contract |
| `E.DelimiterOfLettersDigitsUnderscoreAndDash_EndsTheBody` | 5 | B39 | contract |
| `E.TextAfterTheTerminator_IsCode` | 3 | B39 | contract |
| `E.DelimiterWithAnotherCharacter_LeavesTheBodyUnrelieved` | 1 | B39 twin | contract |
| `E.OpenerLineQuoteOrComment_DoesNotReachPastTheTerminator` | 3 | B39 | contract |
| `E.ApostropheInTheOpenerComment_LeavesTheBodyData` | 1 | B39 twin | contract |
| `E.LineBreakThatSeparatesNoCommands_DoesNotCount` | 7 | B40 | contract |
| `E.LineBreakThatCounts_MakesTheWriteUnverifiable` | 3 | B40 twin | contract |
| `E.HereStringBashReadsAsCode_IsRefusedWhereBashMayRunIt` | 2 | B41 | contract |
| `E.HereStringToPowerShellAlone_IsLiteral` | 2 | B41 twin | contract |
| `E.HereStringBashReadsAsWords_IsLiteralInABashCall` | 2 | B41 twin | contract |
| `E.ProtectedChangeInAClosedBacktickHereWord_IsRefused` | 3 | B41 carried in | trap: DYD-431 A-02b |
| `E.HarmlessClosedBacktickHereWord_Proceeds` | 2 | B41 carried in | trap: DYD-881 |

164 rows in 31 methods. On `1f4397f23` the three classes ran 164 passed, 0 skipped, in 6-11 s of
test time per run. The whole `DynaDocs.Tests` suite on the same tree ran 3,139 passed, 39 skipped,
0 failed, in 6 m 27 s.

"Every caller" means the method holds a `wkr-1` worker row beside the top-level rows. The worker
lane and the top-level lane share one call, `GuardCommand.AnalyzeAndCheckBashOperations`, so one
set of plants covers both.

**Left out on purpose.** Under the G3 ruling, no row pins a known pass-through:

- A body piped to `Invoke-Expression`, whose command string is not searched (DYD-666).
- A literal body written into a file that a later call runs (B50, first residual).

The rows the three findings below contradict are left out too. Their reproductions are on the
tickets, so a fix can land with its own test.

**Windows.** No row depends on the platform: every path is relative and inside the project. No
Windows plant was run. L7 adds the three classes to `GUARD_CLASSES`.

**Coding standards.** `dydo/guides/coding-standards.md`, a code-writer must-read, does not exist at
this base, so it could not be read.

## Findings filed

| Ticket | What | Severity |
|---|---|---|
| [DYD-3479](https://linear.app/bodnar-balazs/issue/DYD-3479) | A PowerShell here-string piped into `bash`, `wsl bash` or `pwsh -Command -` runs its body, but only redirections in it are extracted: `@'⏎rm dydo/index.md⏎'@ \| wsl bash` passes. The spec says such a body is checked like any other line. | important (a protected delete passes) |
| [DYD-3480](https://linear.app/bodnar-balazs/issue/DYD-3480) | A blank or comment line after a heredoc terminator counts as a separating break, so `cat > notes.md <<'EOF'⏎plain⏎EOF⏎⏎echo done` is refused. | should (false refusal) |
| [DYD-3481](https://linear.app/bodnar-balazs/issue/DYD-3481) | A double-quoted `"$(…)"` on a heredoc's line does not keep its body as code; unquoted and backtick substitutions do. | should |

## Traps ported and dropped

Old rows read at `e32ce33b1` with `git show e32ce33b:<literal path>`: every row in the four files
that names a heredoc, a here-string, a `<<<` word, a bypass pattern or GS-02. A row that an L3a row
of the same shape covers is dropped as a duplicate. The CLI `""` lane copies belong to DYD-3321.

| Old rows | What became of them |
|---|---|
| `GuardSecurityTests.Finding3_*` (2), `Finding5_*` (2) | The write and read rows are `B.PatternWithAnExtractedChange` and `B.PatternAlone` rows. |
| `Gs02_LiteralDataWrite_ToALiteralDestination_IsAllowed` (5) | The four retro constants are `D.RetroBodyWrite`; the plain body is dropped as a duplicate. |
| `Gs02_ExpansionBetweenApostrophes_*` (6) | The four heredoc rows are in `D.ProtectedChangeInAnExpandingBody` and `D.ExpansionInAnExpandingBody`. The command-line row is B49, which is L3b's. |
| `Gs02_RoundFiveApostrophes_*` (6) | The `cat <<EOF` row is in `D.ProtectedChangeInAnExpandingBody`. The rest are B49, which is L3b's. |
| `Gs02_DynamicWrite_NextToLiteralData_IsStillDenied` (10) | The body rows are `E.DynamicChange…`, `D.BodyAnotherConsumerReads` and `D.ExpansionInAnExpandingBody` rows. The `bash -c` rows and the comment row are B49, L3b's. |
| `Gs02_LiteralDataWrite_ToAGuardedPath_IsStillDenied` (4) | The protected-destination rows are in `E.ProtectedChangeAtTheDestination…`. The `.env` and off-limits destinations are L5's tiers. |
| `Gs02_LiteralBody_WithARunnerInACommentOrTrailingBlankLines` (6) | `E.RunnerNamedInACommentOrArgument` and `E.LineBreakThatSeparatesNoCommands`. |
| `Gs02_BodyARunnerIsFed_OrACommandAfterABlankLine` (4) | `E.RunnerConsumerWithACommentAfterIt` and `D.BodyAnotherConsumerReads`. The blank-line row has the same shape as an `E.ProtectedChangeAtTheDestination…` row. |
| `Gs02_ProtectedChangeABodyOrALaterLineHolds_IsDenied` (14) | Re-aimed at `echo x > $OUT` bodies in `D.BodyAnotherConsumerReads` and `D.BodyLineNotReadForCertain`. The later-line rows are in `E.OpenerLineQuoteOrComment`. The protected canary is dropped: the guard never runs the command, so the answer is the proof. |
| `Gs02_LiteralBodyOnlyDataCommandsRead_IsAllowed` (5) | `E.DelimiterOfLettersDigitsUnderscoreAndDash`, `E.ApostropheInTheOpenerComment`, and an `E.HereStringToPowerShellAlone` row. |
| `CaseArm_ProtectedMutation_IsDeniedOnFirstAndRetry` (4) | `D.CaseArmInAnExpandingBody`. L5's record sent the case arms to L3 and L6's to L5. L3 takes the protected-mutation rows, since they test an expanding body's substitution. |
| `Gs02_DynamicWrite_InAnyWordACommandRuns` (5) | B49 (command strings and runners), L3b's. |
| `Gs02_SingleQuoted*`, `Gs02_WriteThenRun_*`, `Gs02_CodexPwshEnvelope_*`, `Gs02_TextPowerShellMayRun_*` | B42-B49, L3b's. |
| `Dyd641_*` here-string and CR rows | B57/B58, L4's. |
| `Gs03_*`, `Gs02_HereStringBoundary_GluedPollLoop…`, `Gs03_HostEdge_*` | Nudge body relief, L6's (its record ports them). |
| `Dyd640_*` | B71, L5's. |
| Corpus `HiddenChangeInBashReadings` / `InPowerShellReadings`, body rows | Each heredoc or here-string shape is in a `D.` or `E.` method, re-aimed at `$OUT` where the old row used a protected path. Dropped as duplicates: `cat <<'EOF' \| . /dev/stdin` (the `. /dev/stdin <<` row has the same consumer), `echo "⏎cat <<'EOF'⏎"; rm …` (a double-quoted break; `E.LineBreakThatSeparatesNoCommands` covers it). CR and typographic rows are L4's. |
| Corpus `LiteralDataInBashReadings` / `InPowerShellReadings` | `D.QuotedBodyOnlyDataCommandsRead`, `D.ChangeABodyOnlyNames`, `E.RunnerNamedInACommentOrArgument`, `E.CommandBesideTheBodysCommand`. The single-quoted rows are L3b's. |
| Corpus `DialectReadings`, `<<<` backtick rows (5) | The closed rows are `E.HarmlessClosedBacktickHereWord`. The unclosed rows stay with DYD-1734's kept `GuardHookCallerTests.HereStringBacktick_IsRefused_NotFailedOpen`. The A-02b protected-change shapes are `E.ProtectedChangeInAClosedBacktickHereWord`. |
| Corpus `LongLiteralData`, `DangerousAfterALongRun` | L1's (DYD-610 rule budget). |
| `GuardOffLimitsTests`, `DangerousPatternCultureTests` | No L3a rows. |

## Plants

Each plant was one exact source edit, or one set of edits in a single file. A driver kept out of the
repo applied it, ran the three whole classes through `run_tests.py` under
`/var/tmp/dydo-gate-lock.sh` and the 8G memory cap, recorded every failing row, then restored the
file's bytes. P01-P29 ran against the first 159 rows, and P10, P11 and P14-P18 again against all
164. P30-P32 ran against all 164. A plant that would leave a member unused keeps it referenced
(`x.Length < 0 && …`). No red run was a build error. `A` is `Services/BashCommandAnalyzer.cs`, `G`
is `Commands/GuardCommand.cs`.

| Plant | Edit | Red rows |
|---|---|---|
| P01 | G: the bypass block never fires | 64 |
| P02 | G: the bypass block fires for reads too | 7 |
| P03 | G: warnings printed without `WARNING:` | 10 |
| P04 | A: substitution check never true | 7 |
| P05 | A: variable check never true | 19 |
| P06 | A: base64 check never true | 3 |
| P07 | A: hex check never true | 2 |
| P08 | A: separating line breaks never counted | 5 |
| P09 | A: blank and comment lines count as command lines | 7 |
| P10 | A: no body is ever cut as data | 43 |
| P11 | A: every body line feeds data only | 37 |
| P12 | A: any program may read a body | 10 |
| P13 | A: commands piped on from the body not checked | 11 |
| P14 | A: groups and compound commands count as simple | 0, equivalent by observation: the piped-on and sequence check refuses every group and compound row first |
| P15 | A: a substitution on the body's line allowed | 0, equivalent by observation: another check refuses the unquoted and backtick rows (DYD-3481 shows a quoted one this check misses) |
| P16 | A: the body's line need not be the first line of code | 4 |
| P17 | A: a line continuation after the opener allowed | 1 |
| P18 | A: a pipe on the next line of code allowed | 1 |
| P19 | A: an expanding heredoc body treated as literal | 8 |
| P20 | A: an expanding here-string treated as literal | 2 |
| P21 | A: bash always reads a here-string as words | 2 |
| P22 | A: bash never reads a here-string as words | 2 |
| P23 | A: a dash is no delimiter character | 2 |
| P24 | A: a dot is a delimiter character | 1 |
| P25 | A: the pieces read joined by line breaks | 2 |
| P26 | A: `cat` is the only data command | 18 |
| P27 | A: substitutions' file operations not extracted | 4 |
| P28 | A: shells and other programs count as data commands | 21 |
| P29 | A: `<<-` takes no tab-indented terminator | 1 |
| P30 | G: every change refused as unverifiable, pattern or not | 50 |
| P31 | A: the text after the first body is dropped | 11 |
| P32 | A: the pieces read joined on one line, so the opener's comment reaches past the terminator | 6 |

32 plants: 30 red, and P14 and P15 equivalent by observation. Every method has a red plant:

| Method | Plants that redden its rows |
|---|---|
| `B.PatternAlone` | P02-P08 |
| `B.PatternWithAnExtractedChange` | P01, P04-P08, P27 |
| `B.ChangeToALiteralPath` | P30 |
| `D.QuotedBodyOnlyDataCommandsRead`, `D.ChangeABodyOnlyNames` | P10, P26, P30 |
| `D.RetroBodyWrite` | P10, P25, P26, P30 |
| `D.ProtectedChangeInAnExpandingBody` | P19, P20, P27 |
| `D.ExpansionInAnExpandingBody` | P01, P04, P05, P19, P20 |
| `D.CaseArmInAnExpandingBody` | P01 |
| `D.BodyDataCommandsAloneRead` | P10, P26, P30 |
| `D.BodyAnotherConsumerReads` | P01, P11-P13, P28 |
| `D.BodyLineNotReadForCertainAsSimpleCommands` | P01, P11, P16-P18 |
| `D.BodyLineAfterBlankOrCommentLines` | P09, P10, P30 |
| `D.ProtectedChangeABodyRunnerRuns` | P11-P13, P28 |
| `E.RunnerNamedInACommentOrArgument` | P10, P26, P30 |
| `E.RunnerConsumerWithACommentAfterIt` | P01, P11-P13, P28 |
| `E.CommandBesideTheBodysCommand` | P10, P30 |
| `E.ProtectedChangeAtTheDestinationOrAfterTheTerminator` | P31, P32 |
| `E.DynamicChangeAtTheDestinationOrAfterTheTerminator` | P01, P05, P31 |
| `E.DelimiterOfLettersDigitsUnderscoreAndDash` | P10, P23, P29, P30 |
| `E.TextAfterTheTerminator` | P31, P32 |
| `E.DelimiterWithAnotherCharacter` | P01, P24 |
| `E.OpenerLineQuoteOrComment` | P31, P32 |
| `E.ApostropheInTheOpenerComment` | P10, P30 |
| `E.LineBreakThatSeparatesNoCommands` | P09, P10, P30 |
| `E.LineBreakThatCounts` | P01, P08 |
| `E.HereStringBashReadsAsCode` | P21 |
| `E.HereStringToPowerShellAlone` | P10, P26, P30 |
| `E.HereStringBashReadsAsWords_IsLiteralInABashCall` | P10, P22, P26, P30 |
| `E.ProtectedChangeInAClosedBacktickHereWord` | P27 |
| `E.HarmlessClosedBacktickHereWord` | P02 |

After the last plant, `git status` was clean, and the green rerun passed 164 of 164.

## Refusals met during the work

The trusted dydo hook refused two of the writer's own commands:

- A Python one-off edit fed on stdin (the stdin rule). Its message named the file tools, and the
  edit was made once with the guarded file editor instead.
- A `cd` chain that ran a row-counting script. Its message named the bare command, which was rerun
  once with literal paths and passed.

Neither changed a data source. Old tests were read only with `git show e32ce33b:<literal path>`.
No container or container network was used; every case is an in-process hook call.

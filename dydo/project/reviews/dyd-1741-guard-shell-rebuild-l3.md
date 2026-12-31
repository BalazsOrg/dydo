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
| `D.BodyLineNotReadForCertainAsSimpleCommands_IsCode` | 22 | B37, every caller | contract |
| `D.BodyLineAfterBlankOrCommentLines_IsData` | 2 | B37 twin | contract |
| `D.ChangeABodyOnlyNames_IsNotExtracted` | 4 | B51 | contract |
| `D.ProtectedDeleteInAHeredocARunnerRuns_IsRefused` | 4 | B51 twin, B36, every caller | contract |
| `D.ProtectedRedirectionInAHereStringARunnerRuns_IsRefused` | 2 | B36, every caller | contract |
| `E.RunnerNamedInACommentOrArgument_FeedsNothing` | 4 | B38 | contract |
| `E.RunnerConsumerWithACommentAfterIt_KeepsTheBodyAsCode` | 2 | B38 twin | contract |
| `E.CommandBesideTheBodysCommand_IsItsOwn` | 3 | B38 | contract |
| `E.ProtectedChangeAtTheDestinationOrAfterTheTerminator_IsRefused` | 5 | B38, B39, every caller | contract |
| `E.ChangeAfterABlankOrCommentLine_IsStillChecked` | 3 | B39, B40, every caller | contract |
| `E.ProtectedChangeBesideTheBodysCommand_IsRefused` | 2 | B38, every caller | contract |
| `E.DynamicChangeAtTheDestinationOrAfterTheTerminator_IsRefusedAsUnverifiable` | 4 | B38, B39 | contract |
| `E.DelimiterOfLettersDigitsUnderscoreAndDash_EndsTheBody` | 5 | B39 | contract |
| `E.TextAfterTheTerminator_IsCode` | 3 | B39 | contract |
| `E.DelimiterWithAnotherCharacter_LeavesTheBodyUnrelieved` | 1 | B39 twin | contract |
| `E.OpenerLineQuoteOrComment_DoesNotReachPastTheTerminator` | 3 | B39 | contract |
| `E.HeredocLookAlikeInQuotedWords_OpensNoBody` | 2 | B39, B40, every caller | trap: DYD-406 GS-02 |
| `E.ApostropheInTheOpenerComment_LeavesTheBodyData` | 1 | B39 twin | contract |
| `E.LineBreakThatSeparatesNoCommands_DoesNotCount` | 7 | B40 | contract |
| `E.LineBreakThatCounts_MakesTheWriteUnverifiable` | 3 | B40 twin | contract |
| `E.HereStringBashReadsAsCode_IsRefusedWhereBashMayRunIt` | 2 | B41 | contract |
| `E.HereStringToPowerShellAlone_IsLiteral` | 2 | B41 twin | contract |
| `E.HereStringBashReadsAsWords_IsLiteralInABashCall` | 2 | B41 twin | contract |
| `E.ProtectedChangeInAClosedBacktickHereWord_IsRefused` | 3 | B41 carried in | trap: DYD-431 A-02b |
| `E.HarmlessClosedBacktickHereWord_Proceeds` | 2 | B41 carried in | trap: DYD-881 |

176 rows in 35 methods. On `1813ae098` the three classes ran 176 passed, 0 skipped, in 11 s of
test time. The whole `DynaDocs.Tests` suite on the same tests ran 3,151 passed, 39 skipped, 0
failed, in 7 m 13 s.

"Every caller" means the method holds a `wkr-1` worker row beside the top-level rows. The worker
lane and the top-level lane share one call, `GuardCommand.AnalyzeAndCheckBashOperations`, so one
set of plants covers both.

**Left out on purpose.** Under the G3 ruling, no row pins a known pass-through:

- A body piped to `Invoke-Expression`, whose command string is not searched (DYD-666).
- A literal body written into a file that a later call runs (B50, first residual).

The rows the three findings below contradict are left out too. Their reproductions are on the
tickets, so a fix can land with its own test.

**Rows that name a protected path.** A row whose refusal another rule could make asserts the
protected reason (`E.ProtectedChangeAtTheDestination…`, `E.ProtectedChangeBesideTheBodysCommand`,
`E.OpenerLineQuoteOrComment`, `E.HeredocLookAlikeInQuotedWords`). `E.ChangeAfterABlankOrCommentLine`
cannot: DYD-3480 refuses it as a bypass today. Its command writes nothing else, so either refusal
rests on the extracted `rm` (P31 reddens it).

**Windows.** No row depends on the platform. Every file a fixture writes is in the case's own
scratch project. Some payloads name absolute paths (the GS-02 retro constants' `C:\Users\…`,
`/tmp/leak.txt`, `/tmp/python`): the guard reads them as text, and nothing writes them. No Windows
plant was run. L7 adds the three classes to `GUARD_CLASSES`.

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
| `Gs02_ExpansionBetweenApostrophes_*` (6) | The five heredoc rows are in `D.ProtectedChangeInAnExpandingBody` and `D.ExpansionInAnExpandingBody`. The command-line row is B49, which is L3b's. |
| `Gs02_RoundFiveApostrophes_*` (6) | The `cat <<EOF` row is in `D.ProtectedChangeInAnExpandingBody`. The rest are B49, which is L3b's. |
| `Gs02_DynamicWrite_NextToLiteralData_IsStillDenied` (10) | The body rows are `E.DynamicChange…`, `D.BodyAnotherConsumerReads` and `D.ExpansionInAnExpandingBody` rows. The `bash -c` rows and the comment row are B49, L3b's. |
| `Gs02_LiteralDataWrite_ToAGuardedPath_IsStillDenied` (4) | The protected-destination rows are in `E.ProtectedChangeAtTheDestination…`. The `.env` and off-limits destinations are L5's tiers. |
| `Gs02_LiteralBody_WithARunnerInACommentOrTrailingBlankLines` (6) | `E.RunnerNamedInACommentOrArgument` and `E.LineBreakThatSeparatesNoCommands`. |
| `Gs02_BodyARunnerIsFed_OrACommandAfterABlankLine` (4) | `E.RunnerConsumerWithACommentAfterIt` and `D.BodyAnotherConsumerReads`. The blank-line row is `E.ChangeAfterABlankOrCommentLine`, with an opener that writes nothing, so DYD-3480 cannot refuse it alone. |
| `Gs02_ProtectedChangeABodyOrALaterLineHolds_IsDenied` (14) | Re-aimed at `echo x > $OUT` bodies in `D.BodyAnotherConsumerReads` and `D.BodyLineNotReadForCertain`. The later-line rows are in `E.OpenerLineQuoteOrComment`. The protected canary is dropped: the guard never runs the command, so the answer is the proof. |
| `Gs02_LiteralBodyOnlyDataCommandsRead_IsAllowed` (5) | `E.DelimiterOfLettersDigitsUnderscoreAndDash`, `E.ApostropheInTheOpenerComment`, and an `E.HereStringToPowerShellAlone` row. |
| `CaseArm_ProtectedMutation_IsDeniedOnFirstAndRetry` (4) | `D.CaseArmInAnExpandingBody`. L5's record sent the case arms to L3 and L6's to L5. L3 takes the protected-mutation rows, since they test an expanding body's substitution. |
| `Gs02_DynamicWrite_InAnyWordACommandRuns` (5) | B49 (command strings and runners), L3b's. |
| `Gs02_SingleQuoted*`, `Gs02_WriteThenRun_*`, `Gs02_CodexPwshEnvelope_*`, `Gs02_TextPowerShellMayRun_*` | B42-B49, L3b's. |
| `Dyd641_*` here-string and CR rows | B57/B58, L4's. |
| `Gs03_*`, `Gs02_HereStringBoundary_GluedPollLoop…`, `Gs03_HostEdge_*` | Nudge body relief, L6's (its record ports them). |
| `Dyd640_*` | B71, L5's. |
| Corpus `HiddenChangeInBashReadings` / `InPowerShellReadings`, body rows | Each heredoc or here-string shape is in a `D.` or `E.` method, re-aimed at `$OUT` where the old row used a protected path. `echo "⏎cat <<'EOF'⏎"; rm …; echo "⏎EOF⏎"` is `E.HeredocLookAlikeInQuotedWords`. Dropped as a duplicate: `cat <<'EOF' \| . /dev/stdin` (the `. /dev/stdin <<` row has the same consumer). CR and typographic rows are L4's. |
| Corpus `LiteralDataInBashReadings` / `InPowerShellReadings` | `D.QuotedBodyOnlyDataCommandsRead`, `D.ChangeABodyOnlyNames`, `E.RunnerNamedInACommentOrArgument`, `E.CommandBesideTheBodysCommand`. The single-quoted rows are L3b's. |
| Corpus `DialectReadings`, `<<<` backtick rows (5) | The closed rows are `E.HarmlessClosedBacktickHereWord`. The unclosed rows stay with DYD-1734's kept `GuardHookCallerTests.HereStringBacktick_IsRefused_NotFailedOpen`. The A-02b protected-change shapes are `E.ProtectedChangeInAClosedBacktickHereWord`. |
| Corpus `LongLiteralData`, `DangerousAfterALongRun` | L1's (DYD-610 rule budget). |
| `GuardOffLimitsTests`, `DangerousPatternCultureTests` | No L3a rows. |

## Plants

Each plant was one exact source edit, or one set of edits in a single file. A driver kept out of the
repo applied it, ran the three whole classes through `run_tests.py` under
`/var/tmp/dydo-gate-lock.sh` and the 8G memory cap, recorded every failing row, then restored the
file's bytes. P01-P29 ran against the first 159 rows, and P10, P11 and P14-P18 again against all
164. P30-P32 ran against all 164. After review round 1 (DYD-3512), P11-P16, P28, P31-P35 and P40-P44 ran
against all 176 rows; their red counts below are from that run. A plant that would leave a member unused keeps it referenced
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
| P11 | A: every body line feeds data only | 44 |
| P12 | A: any program may read a body | 11 |
| P13 | A: commands piped on from the body not checked | 12 |
| P14 | A: groups and compound commands count as simple | 2: a compound command after the body's command on its line (`; if … fi`, `&& while … done`) |
| P15 | A: a substitution on the body's line allowed | 3: a backtick substitution before the opener, or double-quoted after it |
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
| P28 | A: shells and other programs count as data commands | 23 |
| P29 | A: `<<-` takes no tab-indented terminator | 1 |
| P30 | G: every change refused as unverifiable, pattern or not | 50 |
| P31 | A: the text after the first body is dropped | 13 |
| P32 | A: the pieces read joined on one line, so the opener's comment reaches past the terminator | 7 |
| P33 | A: a body cut is taken without reading the text up to it | 0 alone: P16 still refuses every row it reaches (see P34) |
| P34 | A: P16 and P33 together | 6, the look-alike rows among them |
| P35 | A: the opener piece ends at the delimiter, dropping the rest of the opener line | 20, both `E.ProtectedChangeBesideTheBodysCommand` rows among them |
| P40 | A: no redirection is extracted | 65 |
| P41 | A: `Set-Content` is a read | 3 |
| P42 | A: a delimiter ends before attached text, so `<<'EOF'x` takes `EOF` | 1 |
| P43 | A: no unknown command is analysed | 2 |
| P44 | A: P40 and P43 together | 69 |

**Paths review round 2 (DYD-3523) named.** Each row failed in the named plant's retained run:

| Row | Path | Red under |
|---|---|---|
| `E.ProtectedChangeAtTheDestination…` `cat > dydo/index.md <<'EOF'…` | the opener's redirect | P40, P44 |
| `E.ProtectedChangeAtTheDestination…` `Set-Content -LiteralPath 'dydo/index.md' …@'` | `Set-Content` as a write | P41 |
| `E.TextAfterTheTerminator` `cat <<'EOF'x…EOFx…` | an attached suffix belongs to the delimiter | P42 |
| `D.CaseArmInAnExpandingBody` `x` and `x\|y` with `rm` | the arm's words read as an unknown command, whose path is an uncertain write | P43, P44 (and `x\|y` under P01) |
| `D.CaseArmInAnExpandingBody` `x` and `x\|y` with `echo changed >` | the redirect, extracted both as a redirection and as the unknown command's argument | P44 only: P40 alone and P43 alone each leave them refused (probed on planted builds) |
| `E.ProtectedChangeInAClosedBacktickHereWord` `` cat <<< `echo x > …` `` | the redirect inside the backticks | P40, P44 |

P43 and P44 are the driver logs' R44 and R45; an R43 variant was dropped unrun.

In round 0, P14 and P15 left every row green, and the record called them equivalent. Review round 1
found that claim unsupported, so rows were added that only those checks refuse. P14's two rows put a
compound command after the body's command: there every later command still starts with a sequence
mark, and the body's command is `cat`, so only `IsSimple` refuses. P15's rows hold a backtick
substitution, which carries no parenthesis for the group mark, so only the substitution count
refuses. A double-quoted `$(…)` is not counted, which is DYD-3481.

P33 alone is a surviving plant. It removes a second, independent guard of the same rows: the
first-line rule (P16) refuses every cut P33 would let through on these rows. So each plant needs the
other gone, and P34 is the witness that the pair is tested.

40 plants: 39 red, P33 surviving alone and red in P34. Every method, and every row above, has a red plant:

| Method | Plants that redden its rows |
|---|---|
| `B.PatternAlone` | P02-P08 |
| `B.PatternWithAnExtractedChange` | P01, P04-P08, P27 |
| `B.ChangeToALiteralPath` | P30 |
| `D.QuotedBodyOnlyDataCommandsRead`, `D.ChangeABodyOnlyNames` | P10, P26, P30 |
| `D.RetroBodyWrite` | P10, P25, P26, P30 |
| `D.ProtectedChangeInAnExpandingBody` | P19, P20, P27 |
| `D.ExpansionInAnExpandingBody` | P01, P04, P05, P19, P20 |
| `D.CaseArmInAnExpandingBody` | P01, P43, P44 |
| `D.BodyDataCommandsAloneRead` | P10, P26, P30 |
| `D.BodyAnotherConsumerReads` | P01, P11-P13, P28 |
| `D.BodyLineNotReadForCertainAsSimpleCommands` | P01, P11, P14-P18, P34 |
| `D.BodyLineAfterBlankOrCommentLines` | P09, P10, P30 |
| `D.ProtectedDeleteInAHeredocARunnerRuns` | P11-P13, P28 |
| `D.ProtectedRedirectionInAHereStringARunnerRuns` | P11, P13, P28 |
| `E.RunnerNamedInACommentOrArgument` | P10, P26, P30 |
| `E.RunnerConsumerWithACommentAfterIt` | P01, P11-P13, P28 |
| `E.CommandBesideTheBodysCommand` | P10, P30 |
| `E.ProtectedChangeAtTheDestinationOrAfterTheTerminator` | P31, P32, P40, P41 |
| `E.ChangeAfterABlankOrCommentLine` | P31 |
| `E.ProtectedChangeBesideTheBodysCommand` | P35 |
| `E.HeredocLookAlikeInQuotedWords` | P34 |
| `E.DynamicChangeAtTheDestinationOrAfterTheTerminator` | P01, P05, P31 |
| `E.DelimiterOfLettersDigitsUnderscoreAndDash` | P10, P23, P29, P30 |
| `E.TextAfterTheTerminator` | P31, P32, P42 |
| `E.DelimiterWithAnotherCharacter` | P01, P24 |
| `E.OpenerLineQuoteOrComment` | P31, P32 |
| `E.ApostropheInTheOpenerComment` | P10, P30 |
| `E.LineBreakThatSeparatesNoCommands` | P09, P10, P30 |
| `E.LineBreakThatCounts` | P01, P08 |
| `E.HereStringBashReadsAsCode` | P21 |
| `E.HereStringToPowerShellAlone` | P10, P26, P30 |
| `E.HereStringBashReadsAsWords_IsLiteralInABashCall` | P10, P22, P26, P30 |
| `E.ProtectedChangeInAClosedBacktickHereWord` | P27, P40 |
| `E.HarmlessClosedBacktickHereWord` | P02 |

Each method's `wkr-1` rows went red with its top-level rows under the same plants. After the last
plant, `git status` showed only the record, and the green rerun passed 176 of 176.

## Refusals met during the work

The trusted dydo hook refused two of the writer's own commands:

- A Python one-off edit fed on stdin (the stdin rule). Its message named the file tools, and the
  edit was made once with the guarded file editor instead.
- A `cd` chain that ran a row-counting script. Its message named the bare command, which was rerun
  once with literal paths and passed.

In round 1, the hook refused a probe loop over plant builds (the bypass rule, for its variables
beside a `/dev/null` redirection); each build was rerun once as a literal command. The P35 run hit
the background time limit while queued on the gate lock, and its kill left the plant in the
analyzer; the diff was checked to be that one line and the file restored. A rerun of P35 outside
the gate lock was refused by the auto-mode classifier; it was not retried, and P35 ran again under
the lock.

None of these changed a data source. Old tests were read only with `git show e32ce33b:<literal path>`.
No container or container network was used; every case is an in-process hook call.

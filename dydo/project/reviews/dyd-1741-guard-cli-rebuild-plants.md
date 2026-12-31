---
area: project
type: reference
---

# DYD-3321 - The guard command-line tests: red-check record

The plant table of [the guard command-line rebuild](./dyd-1741-guard-cli-rebuild.md). Each plant
is exact product edits that a driver, kept out of the repository, applied one plant at a time.
It ran the selection through the facade (`gap_check.py test --stack dotnet -- --filter <selection>`,
under the gate lock and the 8G cap) and restored every planted file byte for byte. Each log was
checked for a test failure, not a build error.

- **The area:** `FullyQualifiedName~DynaDocs.Tests.Integration.GuardCli|FullyQualifiedName~DynaDocs.Tests.EndToEnd.GuardPostWriteProcessTests`, 79 rows.
- **Wide:** the area plus `FullyQualifiedName~DynaDocs.Tests.Integration.GuardHook.GuardHookLift`, 245
  rows. It selects the old query traps the rebuild did not port (`D…`), and L26 and L27.

**Every plant below ran in run7, on `5c578b851`**, the round-2 fix's tests. Methods are named
without their class. Earlier runs, kept for the chronology:

| Run | Tree | Plants |
|---|---|---|
| run1 | `bba4a17a6` without the sibling theory, 72 rows | the first 55 (A01-A13, L01-L27, D01-D06, W01-W09). A06, L16 and L26 did not build: each orphaned a member (IDE0052, IDE0060, IDE0051) |
| run2 | `bba4a17a6`, 76 rows | A06, L16 and L26 again, the member kept referenced; D02-D04 with the sibling theory |
| run3 | `bba4a17a6` | D07 |
| run4 | `12aee859c` | L21, after its row gained a setup check |
| run5 | `de817cfc3`, 77 rows | A14, A15, L28, L29, W10, W11, and W01 and W02 again on the two-argv theory |
| run6 | `db2ab7883`, 77 rows | the round-1 set: 67 plants, 66 red, D02 green |
| run7 | `5c578b851`, 79 rows | every plant below |

What the review rounds changed:

- **Round 1 (DYD-3359).** A14 is withdrawn: it made a diagnostic allow print a notice, and the
  contract asks only for exit 0. New plants:
  - A16, for `HarmlessCommandText_IsAllowed`;
  - L30, the outside-git scope omitted;
  - L31, the sibling theory's control row falsely denied;
  - W12, a 2 s payload wait; W13, a 9 s deadline; W14, a 2 s deadline.
- **Round 2 (DYD-3365).** New plants:
  - W15, an 8 s payload wait;
  - L32, the report's two zone labels swapped;
  - L34 and L35, record times with no offset or with `+01:00`;
  - L33, `+00:00` in place of `Z`. This is a control that must stay green: the same instants,
    another zero-offset spelling.

`A…` plants break the argument mode, `L…` the lift, `D…` the old query traps and `W…` the
post-write process. "Rows red" counts failed rows out of the selection.

**L33 stays green, as it must.** **D02 stays green; that is the finding.** It drops the holding checkout's own `dydo/_system` check.
The asking project's built-in rule matches the same path named from the checkout's root. D07 drops
both checks, and the `dydo/_system` row of `WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed` goes red.

| Plant | Run | Verdict | Rows red | Methods red | First failure |
|---|---|---|---|---|---|
| A01-cli-refusal-becomes-a-hook-deny | run7 | RED | 29 of 79 | `CommandText_MeetsTheShellRules`, `ConfiguredBlockNudge_RefusesItsCommand`, `Lift_DoesNotHoldBeforeItWasMade`, `OffLimitsPath_IsRefusedForEveryOperation`, `OutsideGit_RecordsUnderTheProjectsSystemFolder`, `PathLift_OpensThatOneFile`, `ProtectedPath_IsReadableAndNeverWritable`, `TextStartingWithAt_GetsAVerdict`, `WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed`, `WholeLift_OpensTheProtectedTier_NotOffLimits` | expected exit 2: exit 0 |
| A02-off-limits-reads-open | run7 | RED | 2 of 79 | `OffLimitsPath_IsRefusedForEveryOperation`, `TextStartingWithAt_GetsAVerdict` | expected exit 2: exit 0 |
| A03-protected-write-unbound | run7 | RED | 9 of 79 | `Lift_DoesNotHoldBeforeItWasMade`, `PathLift_OpensThatOneFile`, `ProtectedPath_IsReadableAndNeverWritable`, `WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed` | expected exit 2: exit 0 |
| A04-protected-delete-unbound | run7 | RED | 1 of 79 | `ProtectedPath_IsReadableAndNeverWritable` | expected exit 2: exit 0 |
| A05-protected-edit-unbound | run7 | RED | 2 of 79 | `ProtectedPath_IsReadableAndNeverWritable` | expected exit 2: exit 0 |
| A06-protected-binds-reads | run7 | RED | 3 of 79 | `ProtectedPath_IsReadableAndNeverWritable` | expected an allow: exit 2 |
| A07-issue0302-command-skips-the-shell-analyzer | run7 | RED | 9 of 79 | `CommandText_MeetsTheShellRules`, `ConfiguredBlockNudge_RefusesItsCommand`, `TextStartingWithAt_GetsAVerdict` | expected exit 2: exit 0 |
| A08-dangerous-rules-off | run7 | RED | 2 of 79 | `CommandText_MeetsTheShellRules`, `TextStartingWithAt_GetsAVerdict` | expected exit 2: exit 0 |
| A09-merge-routes-off | run7 | RED | 1 of 79 | `CommandText_MeetsTheShellRules` | expected exit 2: exit 0 |
| A10-block-nudges-off | run7 | RED | 2 of 79 | `CommandText_MeetsTheShellRules`, `ConfiguredBlockNudge_RefusesItsCommand` | expected exit 2: exit 0 |
| A11-shell-off-limits-reference-passes | run7 | RED | 1 of 79 | `CommandText_MeetsTheShellRules` | expected exit 2: exit 0 |
| A12-shell-protected-op-passes | run7 | RED | 2 of 79 | `CommandText_MeetsTheShellRules` | expected exit 2: exit 0 |
| A13-DYD675-response-files | run7 | RED | 9 of 79 | `AtNamingAnExistingFile_IsNeverRead`, `TextStartingWithAt_GetsAVerdict` | Assert.DoesNotContain() Failure: Sub-string found |
| A15-every-path-protected | run7 | RED | 3 of 79 | `OrdinaryPath_IsAllowed` | expected an allow: exit 2 |
| A16-a-dangerous-rule-matches-every-command | run7 | RED | 16 of 79 | `AtNamingAnExistingFile_IsNeverRead`, `CommandText_MeetsTheShellRules`, `ConfiguredBlockNudge_RefusesItsCommand`, `HarmlessCommandText_IsAllowed`, `TextStartingWithAt_GetsAVerdict` | Assert.StartsWith() Failure: String start does not match |
| L01-zero-minutes-accepted | run7 | RED | 1 of 79 | `Minutes_NotAPositiveWholeNumber_IsRefused` | Assert.NotEqual() Failure: Values are equal |
| L02-negative-minutes-accepted | run7 | RED | 1 of 79 | `Minutes_NotAPositiveWholeNumber_IsRefused` | Assert.NotEqual() Failure: Values are equal |
| L03-fraction-truncated | run7 | RED | 1 of 79 | `Minutes_NotAPositiveWholeNumber_IsRefused` | Assert.NotEqual() Failure: Values are equal |
| L04-garbage-defaults-to-30 | run7 | RED | 2 of 79 | `Minutes_NotAPositiveWholeNumber_IsRefused` | Assert.NotEqual() Failure: Values are equal |
| L05-minutes-optional | run7 | RED | 1 of 79 | `Minutes_NotAPositiveWholeNumber_IsRefused` | Assert.NotEqual() Failure: Values are equal |
| L06-relative-path-from-the-working-directory | run7 | RED | 2 of 79 | `EachLift_AppendsOneRecordLine`, `PathLift_OpensThatOneFile` | expected an allow: exit 2 |
| L07-path-lift-opens-the-whole-tier | run7 | RED | 4 of 79 | `PathLift_OpensThatOneFile` | expected exit 2: exit 0 |
| L08-path-lift-opens-nothing | run7 | RED | 5 of 79 | `LiftInALinkedWorktree_OpensTheFileInTheMainCheckout`, `PathLift_OpensThatOneFile` | expected an allow: exit 2 |
| L09-whole-lift-opens-nothing | run7 | RED | 4 of 79 | `OutsideGit_RecordsUnderTheProjectsSystemFolder`, `WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed`, `WholeLift_OpensTheProtectedTier_NotOffLimits` | expected an allow: exit 2 |
| L10-command-lifts-off-limits | run7 | RED | 6 of 79 | `OffLimitsPath_IsRefused`, `PathAnEnclosingCheckoutMarksUnderItsSystemFolder_IsRefused` | Assert.Equal() Failure: Values differ |
| L11-record-folder-not-off-limits | run7 | RED | 2 of 79 | `OffLimitsPath_IsRefused` | Assert.Equal() Failure: Values differ |
| L12-whole-lift-opens-off-limits | run7 | RED | 6 of 79 | `OutsideGit_RecordsUnderTheProjectsSystemFolder`, `WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed`, `WholeLift_OpensTheProtectedTier_NotOffLimits` | expected exit 2: exit 0 |
| L13-record-replaced-not-appended | run7 | RED | 1 of 79 | `EachLift_AppendsOneRecordLine` | Assert.Equal() Failure: Values differ |
| L14-expiry-in-hours | run7 | RED | 3 of 79 | `EachLift_AppendsOneRecordLine`, `Report_NamesWhatOpensUntilWhenAndItsScope` | Assert.Equal() Failure: Dictionaries differ |
| L15-record-names-the-root-not-the-cwd | run7 | RED | 1 of 79 | `EachLift_AppendsOneRecordLine` | Assert.Equal() Failure: Strings differ |
| L16-report-local-time-is-utc | run7 | RED | 2 of 79 | `Report_NamesWhatOpensUntilWhenAndItsScope` | Assert.Equal() Failure: Dictionaries differ |
| L17-report-no-utc | run7 | RED | 2 of 79 | `Report_NamesWhatOpensUntilWhenAndItsScope` | System.InvalidOperationException : Sequence contains no matching element |
| L18-report-scope-unsaid | run7 | RED | 2 of 79 | `Report_NamesWhatOpensUntilWhenAndItsScope` | Assert.Contains() Failure: Sub-string not found |
| L19-report-tier-unnamed | run7 | RED | 1 of 79 | `Report_NamesWhatOpensUntilWhenAndItsScope` | Assert.Contains() Failure: Sub-string not found |
| L20-report-scope-claimed-outside-git | run7 | RED | 2 of 79 | `OutsideGit_RecordsUnderTheProjectsSystemFolder` | Assert.DoesNotContain() Failure: Sub-string found |
| L21-outside-repository-named-relatively | run7 | RED | 1 of 79 | `PathOutsideTheTier_IsRecorded` | Assert.Equal() Failure: Strings differ |
| L22-worktree-records-in-its-own-git-dir | run7 | RED | 4 of 79 | `LiftInALinkedWorktree_OpensTheFileInTheMainCheckout`, `PathAnEnclosingCheckoutMarksUnderItsSystemFolder_IsRefused`, `WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed` | System.IO.DirectoryNotFoundException : Could not find a part of the path '/tmp/dydo-integration-test-3e620f46/.git/dydo/guard-lift.log'. |
| L23-DYD2272b3-record-follows-structure-root | run7 | RED | 1 of 79 | `OutsideGit_RecordsUnderTheProjectsSystemFolder` | Expected file to exist: dydo/_system/.local/guard-lift/guard-lift.log |
| L24-DYD2261-holds-before-it-was-made | run7 | RED | 1 of 79 | `Lift_DoesNotHoldBeforeItWasMade` | expected exit 2: exit 0 |
| L25-DYD2255-dot-git-without-head | run7 | RED | 10 of 79 | `DotGitWithoutHead_IsNoRepository`, `LiftInALinkedWorktree_OpensTheFileInTheMainCheckout`, `OutsideGit_RecordsUnderTheProjectsSystemFolder`, `PathOutsideTheTier_IsRecorded`, `WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed` | a repository encloses the scratch folder; this case would write in it |
| L26-DYD2278-enclosing-checkout-rules-unread | run7 | RED | 4 of 245 | `PathAnEnclosingCheckoutMarksUnderItsSystemFolder_IsRefused`, `WholeLift_HonoursAnEnclosingCheckoutsOffLimitsRule`, `WholeLift_HonoursAnEnclosingCheckoutsRuleUnderItsSystemFolder` | Assert.Equal() Failure: Values differ |
| L27-DYD2262-record-read-once | run7 | RED | 23 of 245 | `LiftInTheMainCheckout_OpensARelativeWriteInANestedWorktree`, `LiftInTheMainCheckout_OpensTheWriteInALinkedWorktree`, `OutsideGit_WholeLiftLeavesAProjectNamedInAnotherCaseClosed`, `PathLift_OpensEveryWriteRouteToThatPath`, `PathLift_OpensThatOneFile`, `SiblingWorktree_DirectoryRuleHoldsUntilTheLiftOpensIt` | expected an allow: exit 2 |
| L28-every-path-named-absolutely | run7 | RED | 4 of 79 | `DotGitWithoutHead_IsNoRepository`, `EachLift_AppendsOneRecordLine`, `LiftInALinkedWorktree_OpensTheFileInTheMainCheckout`, `PathOutsideTheTier_IsRecorded` | Assert.Equal() Failure: Strings differ |
| L29-path-outside-the-tier-refused | run7 | RED | 2 of 79 | `PathOutsideTheTier_IsRecorded` | Expected success but got exit code 2. |
| L30-report-scope-omitted-outside-git | run7 | RED | 2 of 79 | `OutsideGit_RecordsUnderTheProjectsSystemFolder` | Assert.Contains() Failure: Sub-string not found |
| L31-protected-rules-read-as-off-limits | run7 | RED | 13 of 79 | `DotGitWithoutHead_IsNoRepository`, `EachLift_AppendsOneRecordLine`, `LiftInALinkedWorktree_OpensTheFileInTheMainCheckout`, `Lift_DoesNotHoldBeforeItWasMade`, `PathAnEnclosingCheckoutMarksUnderItsSystemFolder_IsRefused`, `PathLift_OpensThatOneFile`, `Report_NamesWhatOpensUntilWhenAndItsScope`, `WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed`, `WholeLift_OpensTheProtectedTier_NotOffLimits` | Expected success but got exit code 2. |
| L32-report-labels-swapped | run7 | RED | 2 of 79 | `Report_NamesWhatOpensUntilWhenAndItsScope` | Assert.Equal() Failure: Dictionaries differ |
| L33-record-utc-spelled-plus-zero-must-pass | run7 | GREEN | 0 of 79 | - |  |
| L34-record-times-without-offset | run7 | RED | 10 of 79 | `EachLift_AppendsOneRecordLine`, `LiftInALinkedWorktree_OpensTheFileInTheMainCheckout`, `OutsideGit_RecordsUnderTheProjectsSystemFolder`, `PathLift_OpensThatOneFile`, `WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed`, `WholeLift_OpensTheProtectedTier_NotOffLimits` | expected an allow: exit 2 |
| L35-record-times-with-a-nonzero-offset | run7 | RED | 10 of 79 | `EachLift_AppendsOneRecordLine`, `LiftInALinkedWorktree_OpensTheFileInTheMainCheckout`, `OutsideGit_RecordsUnderTheProjectsSystemFolder`, `PathLift_OpensThatOneFile`, `WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed`, `WholeLift_OpensTheProtectedTier_NotOffLimits` | expected an allow: exit 2 |
| D01-DYD2265b6-query-opens-off-limits | run7 | RED | 6 of 245 | `OutsideGit_RecordStaysOffLimitsWhateverTheDocsRoot`, `WholeLift_HonoursAnEnclosingCheckoutsOffLimitsRule`, `WholeLift_HonoursAnEnclosingCheckoutsRuleUnderItsSystemFolder`, `WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed` | expected exit 2: exit 0 |
| D02-DYD2266b6-checkout-system-folder-open | run7 | GREEN | 0 of 245 | - |  |
| D03-DYD2268b4-holding-checkout-rules-unread | run7 | RED | 1 of 245 | `WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed` | expected exit 2: exit 0 |
| D04-DYD2272-asking-project-rules-unread | run7 | RED | 1 of 245 | `WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed` | expected exit 2: exit 0 |
| D05-DYD2272b1-nested-worktree-named-from-the-outer-root | run7 | RED | 5 of 245 | `LiftInTheMainCheckout_OpensARelativeWriteInANestedWorktree`, `PathAnEnclosingCheckoutMarksUnderItsSystemFolder_IsRefused`, `WholeLift_HonoursAnEnclosingCheckoutsRuleUnderItsSystemFolder` | Assert.Equal() Failure: Values differ |
| D06-DYD2272b4-project-case-folded | run7 | RED | 1 of 245 | `OutsideGit_WholeLiftLeavesAProjectNamedInAnotherCaseClosed` | Assert.Equal() Failure: Strings differ |
| D07-DYD2266b6-both-system-folder-checks-gone | run7 | RED | 3 of 245 | `OffLimitsPath_IsRefused`, `WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed` | expected exit 2: exit 0 |
| W01-DYD1898-post-write-starts-the-full-tree | run7 | RED | 2 of 79 | `FromADeletedWorkingDirectory_ExitsZeroAndStillNudges` | exit 134 |
| W02-claude-argv-not-recognised | run7 | RED | 1 of 79 | `FromADeletedWorkingDirectory_ExitsZeroAndStillNudges` | exit 134 |
| W03-DYD1898-payload-wait-500ms | run7 | RED | 2 of 79 | `APayloadThatArrivesLate_IsStillRead` | Assert.Contains() Failure: Sub-string not found |
| W04-DYD1892-fifo-read | run7 | RED | 1 of 79 | `AFifoUnderSkills_IsNotRead` | took 00:00:05.0472567 |
| W05-no-deadline | run7 | RED | 1 of 79 | `ACheckPastItsDeadline_ShowsWhatItFound` | dotnet /tmp/dydo-test-10638675/bin/Debug/net10.0/dydo.dll guard --post-write ran past 00:00:30 |
| W06-deadline-silent | run7 | RED | 1 of 79 | `ACheckPastItsDeadline_ShowsWhatItFound` | Assert.StartsWith() Failure: String start does not match |
| W07-DYD1895-abandoned-check-shows-nothing | run7 | RED | 1 of 79 | `ACheckPastItsDeadline_ShowsWhatItFound` | Assert.Contains() Failure: Sub-string not found |
| W08-DYD1900-a-marker-fault-drops-every-notice | run7 | RED | 1 of 79 | `AMarkerThatCannotBeWritten_CostsNoOtherCommentItsNotice` | Assert.Contains() Failure: Sub-string not found |
| W09-post-write-flag-ignored | run7 | RED | 7 of 79 | `APayloadThatArrivesLate_IsStillRead`, `AnOpenStdinWithNoPayload_EndsTheWaitBeforeTheDeadline`, `ThePostWriteHook_NeverRefuses` | Assert.Equal() Failure: Strings differ |
| W10-post-write-flag-and-event-ignored | run7 | RED | 12 of 79 | `ACheckPastItsDeadline_ShowsWhatItFound`, `AMarkerThatCannotBeWritten_CostsNoOtherCommentItsNotice`, `APayloadThatArrivesLate_IsStillRead`, `AnOpenStdinWithNoPayload_EndsTheWaitBeforeTheDeadline`, `FromADeletedWorkingDirectory_ExitsZeroAndStillNudges`, `ThePostWriteHook_NeverRefuses` | Assert.StartsWith() Failure: String start does not match |
| W11-codex-argv-not-recognised | run7 | RED | 1 of 79 | `FromADeletedWorkingDirectory_ExitsZeroAndStillNudges` | exit 134 |
| W12-payload-wait-2s | run7 | RED | 2 of 79 | `APayloadThatArrivesLate_IsStillRead` | Assert.Contains() Failure: Sub-string not found |
| W13-deadline-9s | run7 | RED | 1 of 79 | `ACheckPastItsDeadline_ShowsWhatItFound` | took 00:00:09.0476088 |
| W14-deadline-2s | run7 | RED | 5 of 79 | `ACheckPastItsDeadline_ShowsWhatItFound`, `APayloadThatArrivesLate_IsStillRead`, `AnOpenStdinWithNoPayload_EndsTheWaitBeforeTheDeadline` | took 00:00:02.0409634 |
| W15-payload-wait-8s | run7 | RED | 2 of 79 | `AnOpenStdinWithNoPayload_EndsTheWaitBeforeTheDeadline` | Assert.DoesNotContain() Failure: Sub-string found |

## Review rounds

Round 1, DYD-3359, FAIL at `98fec9755`, closed in `db2ab7883`:

| Blocker | Closed by | Plants |
|---|---|---|
| A temp folder `P/a\b` put lift records in the checkout `P/a` | `LiftAsync` asks `GuardLift` for the record folder before every lift, and stops unless it lies in the case's folders | the record's H5 run |
| A 2 s payload wait and a 9 s deadline passed | Payload at 3.5 s; deadline row between 5 s and 8.5 s | W12, W13, W14 |
| The outside-git report could omit its scope | The row requires `this checkout only` | L30, L20 |
| Fields read by order; an unsourced format; silence on allows | Fields read by name; allows by exit code; A14 withdrawn | L13-L17, A15 |
| Job tags untrue of some rows | Sibling theory's control named; harmless `--command` rows split out | L31, A16 |

Its shoulds are folded in:

- **DYD-3361.** Paths compare as the platform does; no Windows run has checked it.
- **DYD-3362.** The chronology and counts are corrected.
- **DYD-3363** stays out, as a product follow-up.

Round 2, DYD-3365, FAIL at `63c1ca901`, closed in `5c578b851`:

| Blocker | Closed by | Plants |
|---|---|---|
| A longer payload wait passed | `AnOpenStdinWithNoPayload_EndsTheWaitBeforeTheDeadline` holds stdin open with no payload and requires exit 0 with no deadline warning | W15, beside W12 |
| Swapped `local` and `UTC` labels passed | `ExpiryByLabel` reads the clock time each label names | L32 |
| `+00:00` in place of `Z` failed | Each record time must end in `Z` or `±00:00`, and its instant must match | L33 stays green; L34 and L35 go red |

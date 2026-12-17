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

- **The area:** `FullyQualifiedName~DynaDocs.Tests.Integration.GuardCli|FullyQualifiedName~DynaDocs.Tests.EndToEnd.GuardPostWriteProcessTests`, 77 rows.
- **Wide:** the area plus `FullyQualifiedName~DynaDocs.Tests.Integration.GuardHook.GuardHookLift`, 243
  rows. It selects the old query traps the rebuild did not port (`D…`), and L26 and L27.

**Every plant below ran in run6, on `db2ab7883`**, the round-1 fix's tests. Earlier runs, kept for
the chronology:

| Run | Tree | Plants |
|---|---|---|
| run1 | `bba4a17a6` without the sibling theory, 72 rows | the first 55 (A01-A13, L01-L27, D01-D06, W01-W09). A06, L16 and L26 did not build: each orphaned a member (IDE0052, IDE0060, IDE0051) |
| run2 | `bba4a17a6`, 76 rows | A06, L16 and L26 again, the member kept referenced; D02-D04 with the sibling theory |
| run3 | `bba4a17a6` | D07 |
| run4 | `12aee859c` | L21, after its row gained a setup check |
| run5 | `de817cfc3`, 77 rows | A14, A15, L28, L29, W10, W11, and W01 and W02 again on the two-argv theory |
| run6 | `db2ab7883`, 77 rows | every plant below |

Round 1 (DYD-3359) changed what the plants measure:

- **A14 is withdrawn.** It made a diagnostic allow print a notice; the contract asks only for exit 0.
- **New plants:** A16 (`HarmlessCommandText_IsAllowed`), L30 (the outside-git scope omitted), L31
  (the sibling theory's control row falsely denied), W12 (a 2 s payload wait), W13 (a 9 s deadline)
  and W14 (a 2 s deadline).

`A…` plants break the argument mode, `L…` the lift, `D…` the old query traps and `W…` the
post-write process. "Rows red" counts failed rows out of the selection.

**D02 stays green; that is the finding.** It drops the holding checkout's own `dydo/_system` check.
The asking project's built-in rule matches the same path named from the checkout's root. D07 drops
both checks, and the `dydo/_system` row of `WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed` goes red.

| Plant | Run | Verdict | Rows red | Methods red | First failure |
|---|---|---|---|---|---|
| A01-cli-refusal-becomes-a-hook-deny | run6 | RED | 29 of 77 | `GuardArgumentModeTests.CommandText_MeetsTheShellRules`, `GuardArgumentModeTests.ConfiguredBlockNudge_RefusesItsCommand`, `GuardArgumentModeTests.OffLimitsPath_IsRefusedForEveryOperation`, `GuardArgumentModeTests.ProtectedPath_IsReadableAndNeverWritable`, `GuardArgumentModeTests.TextStartingWithAt_GetsAVerdict`, `GuardLiftCommandTests.Lift_DoesNotHoldBeforeItWasMade`, `GuardLiftCommandTests.OutsideGit_RecordsUnderTheProjectsSystemFolder`, `GuardLiftCommandTests.PathLift_OpensThatOneFile`, `GuardLiftCommandTests.WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed`, `GuardLiftCommandTests.WholeLift_OpensTheProtectedTier_NotOffLimits` | expected exit 2: exit 0 |
| A02-off-limits-reads-open | run6 | RED | 2 of 77 | `GuardArgumentModeTests.OffLimitsPath_IsRefusedForEveryOperation`, `GuardArgumentModeTests.TextStartingWithAt_GetsAVerdict` | expected exit 2: exit 0 |
| A03-protected-write-unbound | run6 | RED | 9 of 77 | `GuardArgumentModeTests.ProtectedPath_IsReadableAndNeverWritable`, `GuardLiftCommandTests.Lift_DoesNotHoldBeforeItWasMade`, `GuardLiftCommandTests.PathLift_OpensThatOneFile`, `GuardLiftCommandTests.WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed` | expected exit 2: exit 0 |
| A04-protected-delete-unbound | run6 | RED | 1 of 77 | `GuardArgumentModeTests.ProtectedPath_IsReadableAndNeverWritable` | expected exit 2: exit 0 |
| A05-protected-edit-unbound | run6 | RED | 2 of 77 | `GuardArgumentModeTests.ProtectedPath_IsReadableAndNeverWritable` | expected exit 2: exit 0 |
| A06-protected-binds-reads | run6 | RED | 3 of 77 | `GuardArgumentModeTests.ProtectedPath_IsReadableAndNeverWritable` | expected an allow: exit 2 |
| A07-issue0302-command-skips-the-shell-analyzer | run6 | RED | 9 of 77 | `GuardArgumentModeTests.CommandText_MeetsTheShellRules`, `GuardArgumentModeTests.ConfiguredBlockNudge_RefusesItsCommand`, `GuardArgumentModeTests.TextStartingWithAt_GetsAVerdict` | expected exit 2: exit 0 |
| A08-dangerous-rules-off | run6 | RED | 2 of 77 | `GuardArgumentModeTests.CommandText_MeetsTheShellRules`, `GuardArgumentModeTests.TextStartingWithAt_GetsAVerdict` | expected exit 2: exit 0 |
| A09-merge-routes-off | run6 | RED | 1 of 77 | `GuardArgumentModeTests.CommandText_MeetsTheShellRules` | expected exit 2: exit 0 |
| A10-block-nudges-off | run6 | RED | 2 of 77 | `GuardArgumentModeTests.CommandText_MeetsTheShellRules`, `GuardArgumentModeTests.ConfiguredBlockNudge_RefusesItsCommand` | expected exit 2: exit 0 |
| A11-shell-off-limits-reference-passes | run6 | RED | 1 of 77 | `GuardArgumentModeTests.CommandText_MeetsTheShellRules` | expected exit 2: exit 0 |
| A12-shell-protected-op-passes | run6 | RED | 2 of 77 | `GuardArgumentModeTests.CommandText_MeetsTheShellRules` | expected exit 2: exit 0 |
| A13-DYD675-response-files | run6 | RED | 9 of 77 | `GuardArgumentModeTests.AtNamingAnExistingFile_IsNeverRead`, `GuardArgumentModeTests.TextStartingWithAt_GetsAVerdict` | Assert.DoesNotContain() Failure: Sub-string found |
| A15-every-path-protected | run6 | RED | 3 of 77 | `GuardArgumentModeTests.OrdinaryPath_IsAllowed` | expected an allow: exit 2 |
| A16-a-dangerous-rule-matches-every-command | run6 | RED | 16 of 77 | `GuardArgumentModeTests.AtNamingAnExistingFile_IsNeverRead`, `GuardArgumentModeTests.CommandText_MeetsTheShellRules`, `GuardArgumentModeTests.ConfiguredBlockNudge_RefusesItsCommand`, `GuardArgumentModeTests.HarmlessCommandText_IsAllowed`, `GuardArgumentModeTests.TextStartingWithAt_GetsAVerdict` | Assert.StartsWith() Failure: String start does not match |
| L01-zero-minutes-accepted | run6 | RED | 1 of 77 | `GuardLiftCommandTests.Minutes_NotAPositiveWholeNumber_IsRefused` | Assert.NotEqual() Failure: Values are equal |
| L02-negative-minutes-accepted | run6 | RED | 1 of 77 | `GuardLiftCommandTests.Minutes_NotAPositiveWholeNumber_IsRefused` | Assert.NotEqual() Failure: Values are equal |
| L03-fraction-truncated | run6 | RED | 1 of 77 | `GuardLiftCommandTests.Minutes_NotAPositiveWholeNumber_IsRefused` | Assert.NotEqual() Failure: Values are equal |
| L04-garbage-defaults-to-30 | run6 | RED | 2 of 77 | `GuardLiftCommandTests.Minutes_NotAPositiveWholeNumber_IsRefused` | Assert.NotEqual() Failure: Values are equal |
| L05-minutes-optional | run6 | RED | 1 of 77 | `GuardLiftCommandTests.Minutes_NotAPositiveWholeNumber_IsRefused` | Assert.NotEqual() Failure: Values are equal |
| L06-relative-path-from-the-working-directory | run6 | RED | 2 of 77 | `GuardLiftCommandTests.EachLift_AppendsOneRecordLine`, `GuardLiftCommandTests.PathLift_OpensThatOneFile` | expected an allow: exit 2 |
| L07-path-lift-opens-the-whole-tier | run6 | RED | 4 of 77 | `GuardLiftCommandTests.PathLift_OpensThatOneFile` | expected exit 2: exit 0 |
| L08-path-lift-opens-nothing | run6 | RED | 5 of 77 | `GuardLiftCommandTests.LiftInALinkedWorktree_OpensTheFileInTheMainCheckout`, `GuardLiftCommandTests.PathLift_OpensThatOneFile` | expected an allow: exit 2 |
| L09-whole-lift-opens-nothing | run6 | RED | 4 of 77 | `GuardLiftCommandTests.OutsideGit_RecordsUnderTheProjectsSystemFolder`, `GuardLiftCommandTests.WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed`, `GuardLiftCommandTests.WholeLift_OpensTheProtectedTier_NotOffLimits` | expected an allow: exit 2 |
| L10-command-lifts-off-limits | run6 | RED | 6 of 77 | `GuardLiftCommandTests.OffLimitsPath_IsRefused`, `GuardLiftCommandTests.PathAnEnclosingCheckoutMarksUnderItsSystemFolder_IsRefused` | Assert.Equal() Failure: Values differ |
| L11-record-folder-not-off-limits | run6 | RED | 2 of 77 | `GuardLiftCommandTests.OffLimitsPath_IsRefused` | Assert.Equal() Failure: Values differ |
| L12-whole-lift-opens-off-limits | run6 | RED | 6 of 77 | `GuardLiftCommandTests.OutsideGit_RecordsUnderTheProjectsSystemFolder`, `GuardLiftCommandTests.WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed`, `GuardLiftCommandTests.WholeLift_OpensTheProtectedTier_NotOffLimits` | expected exit 2: exit 0 |
| L13-record-replaced-not-appended | run6 | RED | 1 of 77 | `GuardLiftCommandTests.EachLift_AppendsOneRecordLine` | Assert.Equal() Failure: Values differ |
| L14-expiry-in-hours | run6 | RED | 3 of 77 | `GuardLiftCommandTests.EachLift_AppendsOneRecordLine`, `GuardLiftCommandTests.Report_NamesWhatOpensUntilWhenAndItsScope` | Assert.Contains() Failure: Sub-string not found |
| L15-record-names-the-root-not-the-cwd | run6 | RED | 1 of 77 | `GuardLiftCommandTests.EachLift_AppendsOneRecordLine` | Assert.Equal() Failure: Strings differ |
| L16-report-local-time-is-utc | run6 | RED | 2 of 77 | `GuardLiftCommandTests.Report_NamesWhatOpensUntilWhenAndItsScope` | Assert.Contains() Failure: Sub-string not found |
| L17-report-no-utc | run6 | RED | 2 of 77 | `GuardLiftCommandTests.Report_NamesWhatOpensUntilWhenAndItsScope` | Assert.Contains() Failure: Sub-string not found |
| L18-report-scope-unsaid | run6 | RED | 2 of 77 | `GuardLiftCommandTests.Report_NamesWhatOpensUntilWhenAndItsScope` | Assert.Contains() Failure: Sub-string not found |
| L19-report-tier-unnamed | run6 | RED | 1 of 77 | `GuardLiftCommandTests.Report_NamesWhatOpensUntilWhenAndItsScope` | Assert.Contains() Failure: Sub-string not found |
| L20-report-scope-claimed-outside-git | run6 | RED | 2 of 77 | `GuardLiftCommandTests.OutsideGit_RecordsUnderTheProjectsSystemFolder` | Assert.DoesNotContain() Failure: Sub-string found |
| L21-outside-repository-named-relatively | run6 | RED | 1 of 77 | `GuardLiftCommandTests.PathOutsideTheTier_IsRecorded` | Assert.Equal() Failure: Strings differ |
| L22-worktree-records-in-its-own-git-dir | run6 | RED | 4 of 77 | `GuardLiftCommandTests.LiftInALinkedWorktree_OpensTheFileInTheMainCheckout`, `GuardLiftCommandTests.PathAnEnclosingCheckoutMarksUnderItsSystemFolder_IsRefused`, `GuardLiftCommandTests.WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed` | System.IO.DirectoryNotFoundException : Could not find a part of the path '/tmp/dydo-integration-test-e88a987a/.git/dydo/guard-lift.log'. |
| L23-DYD2272b3-record-follows-structure-root | run6 | RED | 1 of 77 | `GuardLiftCommandTests.OutsideGit_RecordsUnderTheProjectsSystemFolder` | Expected file to exist: dydo/_system/.local/guard-lift/guard-lift.log |
| L24-DYD2261-holds-before-it-was-made | run6 | RED | 1 of 77 | `GuardLiftCommandTests.Lift_DoesNotHoldBeforeItWasMade` | expected exit 2: exit 0 |
| L25-DYD2255-dot-git-without-head | run6 | RED | 10 of 77 | `GuardLiftCommandTests.DotGitWithoutHead_IsNoRepository`, `GuardLiftCommandTests.LiftInALinkedWorktree_OpensTheFileInTheMainCheckout`, `GuardLiftCommandTests.OutsideGit_RecordsUnderTheProjectsSystemFolder`, `GuardLiftCommandTests.PathOutsideTheTier_IsRecorded`, `GuardLiftCommandTests.WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed` | a repository encloses the scratch folder; this case would write in it |
| L26-DYD2278-enclosing-checkout-rules-unread | run6 | RED | 4 of 243 | `GuardHookLiftTests.WholeLift_HonoursAnEnclosingCheckoutsOffLimitsRule`, `GuardHookLiftTests.WholeLift_HonoursAnEnclosingCheckoutsRuleUnderItsSystemFolder`, `GuardLiftCommandTests.PathAnEnclosingCheckoutMarksUnderItsSystemFolder_IsRefused` | Assert.Equal() Failure: Values differ |
| L27-DYD2262-record-read-once | run6 | RED | 23 of 243 | `GuardHookLiftTests.LiftInTheMainCheckout_OpensARelativeWriteInANestedWorktree`, `GuardHookLiftTests.LiftInTheMainCheckout_OpensTheWriteInALinkedWorktree`, `GuardHookLiftTests.OutsideGit_WholeLiftLeavesAProjectNamedInAnotherCaseClosed`, `GuardHookLiftTests.PathLift_OpensEveryWriteRouteToThatPath`, `GuardHookLiftTests.SiblingWorktree_DirectoryRuleHoldsUntilTheLiftOpensIt`, `GuardLiftCommandTests.PathLift_OpensThatOneFile` | expected an allow: exit 2 |
| L28-every-path-named-absolutely | run6 | RED | 4 of 77 | `GuardLiftCommandTests.DotGitWithoutHead_IsNoRepository`, `GuardLiftCommandTests.EachLift_AppendsOneRecordLine`, `GuardLiftCommandTests.LiftInALinkedWorktree_OpensTheFileInTheMainCheckout`, `GuardLiftCommandTests.PathOutsideTheTier_IsRecorded` | Assert.Equal() Failure: Strings differ |
| L29-path-outside-the-tier-refused | run6 | RED | 2 of 77 | `GuardLiftCommandTests.PathOutsideTheTier_IsRecorded` | Expected success but got exit code 2. |
| L30-report-scope-omitted-outside-git | run6 | RED | 2 of 77 | `GuardLiftCommandTests.OutsideGit_RecordsUnderTheProjectsSystemFolder` | Assert.Contains() Failure: Sub-string not found |
| L31-protected-rules-read-as-off-limits | run6 | RED | 13 of 77 | `GuardLiftCommandTests.DotGitWithoutHead_IsNoRepository`, `GuardLiftCommandTests.EachLift_AppendsOneRecordLine`, `GuardLiftCommandTests.LiftInALinkedWorktree_OpensTheFileInTheMainCheckout`, `GuardLiftCommandTests.Lift_DoesNotHoldBeforeItWasMade`, `GuardLiftCommandTests.PathAnEnclosingCheckoutMarksUnderItsSystemFolder_IsRefused`, `GuardLiftCommandTests.PathLift_OpensThatOneFile`, `GuardLiftCommandTests.Report_NamesWhatOpensUntilWhenAndItsScope`, `GuardLiftCommandTests.WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed`, `GuardLiftCommandTests.WholeLift_OpensTheProtectedTier_NotOffLimits` | Expected success but got exit code 2. |
| D01-DYD2265b6-query-opens-off-limits | run6 | RED | 6 of 243 | `GuardHookLiftTests.OutsideGit_RecordStaysOffLimitsWhateverTheDocsRoot`, `GuardHookLiftTests.WholeLift_HonoursAnEnclosingCheckoutsOffLimitsRule`, `GuardHookLiftTests.WholeLift_HonoursAnEnclosingCheckoutsRuleUnderItsSystemFolder`, `GuardLiftCommandTests.WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed` | expected exit 2: exit 0 |
| D02-DYD2266b6-checkout-system-folder-open | run6 | GREEN | 0 of 243 | - |  |
| D03-DYD2268b4-holding-checkout-rules-unread | run6 | RED | 1 of 243 | `GuardLiftCommandTests.WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed` | expected exit 2: exit 0 |
| D04-DYD2272-asking-project-rules-unread | run6 | RED | 1 of 243 | `GuardLiftCommandTests.WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed` | expected exit 2: exit 0 |
| D05-DYD2272b1-nested-worktree-named-from-the-outer-root | run6 | RED | 5 of 243 | `GuardHookLiftTests.LiftInTheMainCheckout_OpensARelativeWriteInANestedWorktree`, `GuardHookLiftTests.WholeLift_HonoursAnEnclosingCheckoutsRuleUnderItsSystemFolder`, `GuardLiftCommandTests.PathAnEnclosingCheckoutMarksUnderItsSystemFolder_IsRefused` | Assert.Equal() Failure: Values differ |
| D06-DYD2272b4-project-case-folded | run6 | RED | 1 of 243 | `GuardHookLiftTests.OutsideGit_WholeLiftLeavesAProjectNamedInAnotherCaseClosed` | Assert.Equal() Failure: Strings differ |
| D07-DYD2266b6-both-system-folder-checks-gone | run6 | RED | 3 of 243 | `GuardLiftCommandTests.OffLimitsPath_IsRefused`, `GuardLiftCommandTests.WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed` | expected exit 2: exit 0 |
| W01-DYD1898-post-write-starts-the-full-tree | run6 | RED | 2 of 77 | `GuardPostWriteProcessTests.FromADeletedWorkingDirectory_ExitsZeroAndStillNudges` | exit 134 |
| W02-claude-argv-not-recognised | run6 | RED | 1 of 77 | `GuardPostWriteProcessTests.FromADeletedWorkingDirectory_ExitsZeroAndStillNudges` | exit 134 |
| W03-DYD1898-payload-wait-500ms | run6 | RED | 2 of 77 | `GuardPostWriteProcessTests.APayloadThatArrivesLate_IsStillRead` | Assert.Contains() Failure: Sub-string not found |
| W04-DYD1892-fifo-read | run6 | RED | 1 of 77 | `GuardPostWriteProcessTests.AFifoUnderSkills_IsNotRead` | took 00:00:05.0403548 |
| W05-no-deadline | run6 | RED | 1 of 77 | `GuardPostWriteProcessTests.ACheckPastItsDeadline_ShowsWhatItFound` | dotnet /tmp/dydo-test-8a96df94/bin/Debug/net10.0/dydo.dll guard --post-write ran past 00:00:30 |
| W06-deadline-silent | run6 | RED | 1 of 77 | `GuardPostWriteProcessTests.ACheckPastItsDeadline_ShowsWhatItFound` | Assert.StartsWith() Failure: String start does not match |
| W07-DYD1895-abandoned-check-shows-nothing | run6 | RED | 1 of 77 | `GuardPostWriteProcessTests.ACheckPastItsDeadline_ShowsWhatItFound` | Assert.Contains() Failure: Sub-string not found |
| W08-DYD1900-a-marker-fault-drops-every-notice | run6 | RED | 1 of 77 | `GuardPostWriteProcessTests.AMarkerThatCannotBeWritten_CostsNoOtherCommentItsNotice` | Assert.Contains() Failure: Sub-string not found |
| W09-post-write-flag-ignored | run6 | RED | 5 of 77 | `GuardPostWriteProcessTests.APayloadThatArrivesLate_IsStillRead`, `GuardPostWriteProcessTests.ThePostWriteHook_NeverRefuses` | Assert.Equal() Failure: Strings differ |
| W10-post-write-flag-and-event-ignored | run6 | RED | 10 of 77 | `GuardPostWriteProcessTests.ACheckPastItsDeadline_ShowsWhatItFound`, `GuardPostWriteProcessTests.AMarkerThatCannotBeWritten_CostsNoOtherCommentItsNotice`, `GuardPostWriteProcessTests.APayloadThatArrivesLate_IsStillRead`, `GuardPostWriteProcessTests.FromADeletedWorkingDirectory_ExitsZeroAndStillNudges`, `GuardPostWriteProcessTests.ThePostWriteHook_NeverRefuses` | Assert.StartsWith() Failure: String start does not match |
| W11-codex-argv-not-recognised | run6 | RED | 1 of 77 | `GuardPostWriteProcessTests.FromADeletedWorkingDirectory_ExitsZeroAndStillNudges` | exit 134 |
| W12-payload-wait-2s | run6 | RED | 2 of 77 | `GuardPostWriteProcessTests.APayloadThatArrivesLate_IsStillRead` | Assert.Contains() Failure: Sub-string not found |
| W13-deadline-9s | run6 | RED | 1 of 77 | `GuardPostWriteProcessTests.ACheckPastItsDeadline_ShowsWhatItFound` | took 00:00:09.0443847 |
| W14-deadline-2s | run6 | RED | 3 of 77 | `GuardPostWriteProcessTests.ACheckPastItsDeadline_ShowsWhatItFound`, `GuardPostWriteProcessTests.APayloadThatArrivesLate_IsStillRead` | took 00:00:02.0547026 |

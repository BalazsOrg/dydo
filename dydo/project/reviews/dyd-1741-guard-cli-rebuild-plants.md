---
area: project
type: reference
---

# DYD-3321 - The guard command-line tests: red-check record

The plant table of [the guard command-line rebuild](./dyd-1741-guard-cli-rebuild.md). Each plant
is one product break: exact source edits that a driver, kept out of the repository, applied one
plant at a time. It then ran the selection through the facade under the memory cap and restored
every planted file byte for byte. The command was `/var/tmp/dydo-gate-lock.sh systemd-run --user --scope
--slice=app-t3code-agents-cbc6c2286251.slice -p MemoryMax=8G -p MemorySwapMax=0 -p OOMPolicy=continue
timeout 3600 python3.14 DynaDocs.Tests/coverage/gap_check.py test --stack dotnet -- --filter <selection>`,
with the .NET env prefix. Two selections:

- **the area:** `FullyQualifiedName~DynaDocs.Tests.Integration.GuardCli|FullyQualifiedName~DynaDocs.Tests.EndToEnd.GuardPostWriteProcessTests`;
- **wide:** the area and `FullyQualifiedName~DynaDocs.Tests.Integration.GuardHook.GuardHookLift`, for
  the old traps the rebuild did not port (`D…`) and the lift query plants whose bug a guard-hook row
  may catch (L26, L27, D07).

Each run's tree:

| Run | The tests |
|---|---|
| run1 | `bba4a17a6` without the sibling-worktree theory: 72 area rows |
| run2, run3 | `bba4a17a6`: 76 area rows |
| run4 | `12aee859c`: 76 area rows |
| run5 | `de817cfc3`: 77 area rows |

The table lists each plant's latest run. Three plants were planted again:

- A06, L16 and L26 failed to build in run1: their plant orphaned a member (IDE0052, IDE0060,
  IDE0051 under `TreatWarningsAsErrors`). They were planted again with the member still referenced.
- L21 was planted again on `12aee859c`, whose row gained a setup check.
- W01 and W02 were planted again on `de817cfc3`, whose deleted-directory row became a theory over both
  argv forms.

Before a plant counted, its log was checked for a test failure rather than a compile error. The
green re-run after the last plant passed 77/77 (`run-1797498753228-860c1f21`).

`A…` plants break the argument mode, `L…` the lift, `D…` the old query traps the rebuild did not
port, and `W…` the post-write process. A row "red" means its selection failed at least one row.
"Rows red" counts the failed rows out of the selection.

**D02 stays green, and that is the finding.** It drops the holding checkout's own `dydo/_system`
check from the lift query. The asking project's built-in rule matches the same path named from
the checkout's root, so the behaviour holds on a second path. D07 drops both, and the
`dydo/_system` row of `WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed` goes red.

| Plant | Run | Verdict | Rows red | Methods red | First failure |
|---|---|---|---|---|---|
| A01-cli-refusal-becomes-a-hook-deny | run1 | RED | 26 of 72 | `GuardArgumentModeTests.CommandText_MeetsTheShellRules`, `GuardArgumentModeTests.ConfiguredBlockNudge_RefusesItsCommand`, `GuardArgumentModeTests.OffLimitsPath_IsRefusedForEveryOperation`, `GuardArgumentModeTests.ProtectedPath_IsReadableAndNeverWritable`, `GuardArgumentModeTests.TextStartingWithAt_GetsAVerdict`, `GuardLiftCommandTests.Lift_DoesNotHoldBeforeItWasMade`, `GuardLiftCommandTests.OutsideGit_RecordsUnderTheProjectsSystemFolder`, `GuardLiftCommandTests.PathLift_OpensThatOneFile`, `GuardLiftCommandTests.WholeLift_OpensTheProtectedTier_NotOffLimits` | expected exit 2: exit 0 |
| A02-off-limits-reads-open | run1 | RED | 2 of 72 | `GuardArgumentModeTests.OffLimitsPath_IsRefusedForEveryOperation`, `GuardArgumentModeTests.TextStartingWithAt_GetsAVerdict` | expected exit 2: exit 0 |
| A03-protected-write-unbound | run1 | RED | 6 of 72 | `GuardArgumentModeTests.ProtectedPath_IsReadableAndNeverWritable`, `GuardLiftCommandTests.Lift_DoesNotHoldBeforeItWasMade`, `GuardLiftCommandTests.PathLift_OpensThatOneFile` | expected exit 2: exit 0 |
| A04-protected-delete-unbound | run1 | RED | 1 of 72 | `GuardArgumentModeTests.ProtectedPath_IsReadableAndNeverWritable` | expected exit 2: exit 0 |
| A05-protected-edit-unbound | run1 | RED | 2 of 72 | `GuardArgumentModeTests.ProtectedPath_IsReadableAndNeverWritable` | expected exit 2: exit 0 |
| A06-protected-binds-reads | run2 | RED | 3 of 76 | `GuardArgumentModeTests.ProtectedPath_IsReadableAndNeverWritable` | expected an allow: exit 2 |
| A07-issue0302-command-skips-the-shell-analyzer | run1 | RED | 9 of 72 | `GuardArgumentModeTests.CommandText_MeetsTheShellRules`, `GuardArgumentModeTests.ConfiguredBlockNudge_RefusesItsCommand`, `GuardArgumentModeTests.TextStartingWithAt_GetsAVerdict` | expected exit 2: exit 0 |
| A08-dangerous-rules-off | run1 | RED | 2 of 72 | `GuardArgumentModeTests.CommandText_MeetsTheShellRules`, `GuardArgumentModeTests.TextStartingWithAt_GetsAVerdict` | expected exit 2: exit 0 |
| A09-merge-routes-off | run1 | RED | 1 of 72 | `GuardArgumentModeTests.CommandText_MeetsTheShellRules` | expected exit 2: exit 0 |
| A10-block-nudges-off | run1 | RED | 2 of 72 | `GuardArgumentModeTests.CommandText_MeetsTheShellRules`, `GuardArgumentModeTests.ConfiguredBlockNudge_RefusesItsCommand` | expected exit 2: exit 0 |
| A11-shell-off-limits-reference-passes | run1 | RED | 1 of 72 | `GuardArgumentModeTests.CommandText_MeetsTheShellRules` | expected exit 2: exit 0 |
| A12-shell-protected-op-passes | run1 | RED | 2 of 72 | `GuardArgumentModeTests.CommandText_MeetsTheShellRules` | expected exit 2: exit 0 |
| A13-DYD675-response-files | run1 | RED | 9 of 72 | `GuardArgumentModeTests.AtNamingAnExistingFile_IsNeverRead`, `GuardArgumentModeTests.TextStartingWithAt_GetsAVerdict` | Assert.DoesNotContain() Failure: Sub-string found |
| A14-a-diagnosed-allow-says-something | run5 | RED | 17 of 77 | `GuardArgumentModeTests.AtNamingAnExistingFile_IsNeverRead`, `GuardArgumentModeTests.CommandText_MeetsTheShellRules`, `GuardArgumentModeTests.ConfiguredBlockNudge_RefusesItsCommand`, `GuardArgumentModeTests.OrdinaryPath_IsAllowed`, `GuardArgumentModeTests.ProtectedPath_IsReadableAndNeverWritable`, `GuardArgumentModeTests.TextStartingWithAt_GetsAVerdict` | expected an allow: exit 0 |
| A15-every-path-protected | run5 | RED | 3 of 77 | `GuardArgumentModeTests.OrdinaryPath_IsAllowed` | expected an allow: exit 2 |
| L01-zero-minutes-accepted | run1 | RED | 1 of 72 | `GuardLiftCommandTests.Minutes_NotAPositiveWholeNumber_IsRefused` | Assert.NotEqual() Failure: Values are equal |
| L02-negative-minutes-accepted | run1 | RED | 1 of 72 | `GuardLiftCommandTests.Minutes_NotAPositiveWholeNumber_IsRefused` | Assert.NotEqual() Failure: Values are equal |
| L03-fraction-truncated | run1 | RED | 1 of 72 | `GuardLiftCommandTests.Minutes_NotAPositiveWholeNumber_IsRefused` | Assert.NotEqual() Failure: Values are equal |
| L04-garbage-defaults-to-30 | run1 | RED | 2 of 72 | `GuardLiftCommandTests.Minutes_NotAPositiveWholeNumber_IsRefused` | Assert.NotEqual() Failure: Values are equal |
| L05-minutes-optional | run1 | RED | 1 of 72 | `GuardLiftCommandTests.Minutes_NotAPositiveWholeNumber_IsRefused` | Assert.NotEqual() Failure: Values are equal |
| L06-relative-path-from-the-working-directory | run1 | RED | 2 of 72 | `GuardLiftCommandTests.EachLift_AppendsOneRecordLine`, `GuardLiftCommandTests.PathLift_OpensThatOneFile` | expected an allow: exit 2 |
| L07-path-lift-opens-the-whole-tier | run1 | RED | 4 of 72 | `GuardLiftCommandTests.PathLift_OpensThatOneFile` | expected exit 2: exit 0 |
| L08-path-lift-opens-nothing | run1 | RED | 5 of 72 | `GuardLiftCommandTests.LiftInALinkedWorktree_OpensTheFileInTheMainCheckout`, `GuardLiftCommandTests.PathLift_OpensThatOneFile` | expected an allow: exit 2 |
| L09-whole-lift-opens-nothing | run1 | RED | 3 of 72 | `GuardLiftCommandTests.OutsideGit_RecordsUnderTheProjectsSystemFolder`, `GuardLiftCommandTests.WholeLift_OpensTheProtectedTier_NotOffLimits` | expected an allow: exit 2 |
| L10-command-lifts-off-limits | run1 | RED | 6 of 72 | `GuardLiftCommandTests.OffLimitsPath_IsRefused`, `GuardLiftCommandTests.PathAnEnclosingCheckoutMarksUnderItsSystemFolder_IsRefused` | Assert.Equal() Failure: Values differ |
| L11-record-folder-not-off-limits | run1 | RED | 2 of 72 | `GuardLiftCommandTests.OffLimitsPath_IsRefused` | Assert.Equal() Failure: Values differ |
| L12-whole-lift-opens-off-limits | run1 | RED | 3 of 72 | `GuardLiftCommandTests.OutsideGit_RecordsUnderTheProjectsSystemFolder`, `GuardLiftCommandTests.WholeLift_OpensTheProtectedTier_NotOffLimits` | expected exit 2: exit 0 |
| L13-record-replaced-not-appended | run1 | RED | 1 of 72 | `GuardLiftCommandTests.EachLift_AppendsOneRecordLine` | Assert.Equal() Failure: Values differ |
| L14-expiry-in-hours | run1 | RED | 3 of 72 | `GuardLiftCommandTests.EachLift_AppendsOneRecordLine`, `GuardLiftCommandTests.Report_NamesWhatOpensUntilWhenAndItsScope` | Assert.Contains() Failure: Sub-string not found |
| L15-record-names-the-root-not-the-cwd | run1 | RED | 1 of 72 | `GuardLiftCommandTests.EachLift_AppendsOneRecordLine` | Assert.Equal() Failure: Collections differ |
| L16-report-local-time-is-utc | run2 | RED | 2 of 76 | `GuardLiftCommandTests.Report_NamesWhatOpensUntilWhenAndItsScope` | Assert.Contains() Failure: Sub-string not found |
| L17-report-no-utc | run1 | RED | 2 of 72 | `GuardLiftCommandTests.Report_NamesWhatOpensUntilWhenAndItsScope` | Assert.Contains() Failure: Sub-string not found |
| L18-report-scope-unsaid | run1 | RED | 2 of 72 | `GuardLiftCommandTests.Report_NamesWhatOpensUntilWhenAndItsScope` | Assert.Contains() Failure: Sub-string not found |
| L19-report-tier-unnamed | run1 | RED | 1 of 72 | `GuardLiftCommandTests.Report_NamesWhatOpensUntilWhenAndItsScope` | Assert.Contains() Failure: Sub-string not found |
| L20-report-scope-claimed-outside-git | run1 | RED | 2 of 72 | `GuardLiftCommandTests.OutsideGit_RecordsUnderTheProjectsSystemFolder` | Assert.DoesNotContain() Failure: Sub-string found |
| L21-outside-repository-named-relatively | run4 | RED | 1 of 76 | `GuardLiftCommandTests.PathOutsideTheTier_IsRecorded` | Assert.Equal() Failure: Strings differ |
| L22-worktree-records-in-its-own-git-dir | run1 | RED | 3 of 72 | `GuardLiftCommandTests.LiftInALinkedWorktree_OpensTheFileInTheMainCheckout`, `GuardLiftCommandTests.PathAnEnclosingCheckoutMarksUnderItsSystemFolder_IsRefused` | System.IO.DirectoryNotFoundException : Could not find a part of the path '/tmp/dydo-integration-test-1361bdd9/.git/dydo/guard-lift.log'. |
| L23-DYD2272b3-record-follows-structure-root | run1 | RED | 1 of 72 | `GuardLiftCommandTests.OutsideGit_RecordsUnderTheProjectsSystemFolder` | Expected file to exist: dydo/_system/.local/guard-lift/guard-lift.log |
| L24-DYD2261-holds-before-it-was-made | run1 | RED | 1 of 72 | `GuardLiftCommandTests.Lift_DoesNotHoldBeforeItWasMade` | expected exit 2: exit 0 |
| L25-DYD2255-dot-git-without-head | run1 | RED | 5 of 72 | `GuardLiftCommandTests.DotGitWithoutHead_IsNoRepository`, `GuardLiftCommandTests.LiftInALinkedWorktree_OpensTheFileInTheMainCheckout`, `GuardLiftCommandTests.OutsideGit_RecordsUnderTheProjectsSystemFolder`, `GuardLiftCommandTests.PathOutsideTheTier_IsRecorded` | a repository encloses the scratch folder; this case would write in it |
| L26-DYD2278-enclosing-checkout-rules-unread | run2 | RED | 4 of 242 | `GuardHookLiftTests.WholeLift_HonoursAnEnclosingCheckoutsOffLimitsRule`, `GuardHookLiftTests.WholeLift_HonoursAnEnclosingCheckoutsRuleUnderItsSystemFolder`, `GuardLiftCommandTests.PathAnEnclosingCheckoutMarksUnderItsSystemFolder_IsRefused` | Assert.Equal() Failure: Values differ |
| L27-DYD2262-record-read-once | run1 | RED | 23 of 238 | `GuardHookLiftTests.LiftInTheMainCheckout_OpensARelativeWriteInANestedWorktree`, `GuardHookLiftTests.LiftInTheMainCheckout_OpensTheWriteInALinkedWorktree`, `GuardHookLiftTests.OutsideGit_WholeLiftLeavesAProjectNamedInAnotherCaseClosed`, `GuardHookLiftTests.PathLift_OpensEveryWriteRouteToThatPath`, `GuardHookLiftTests.SiblingWorktree_DirectoryRuleHoldsUntilTheLiftOpensIt`, `GuardLiftCommandTests.PathLift_OpensThatOneFile` | expected an allow: exit 2 |
| L28-every-path-named-absolutely | run5 | RED | 4 of 77 | `GuardLiftCommandTests.DotGitWithoutHead_IsNoRepository`, `GuardLiftCommandTests.EachLift_AppendsOneRecordLine`, `GuardLiftCommandTests.LiftInALinkedWorktree_OpensTheFileInTheMainCheckout`, `GuardLiftCommandTests.PathOutsideTheTier_IsRecorded` | Assert.Equal() Failure: Strings differ |
| L29-path-outside-the-tier-refused | run5 | RED | 2 of 77 | `GuardLiftCommandTests.PathOutsideTheTier_IsRecorded` | Expected success but got exit code 2. |
| D01-DYD2265b6-query-opens-off-limits | run1 | RED | 3 of 238 | `GuardHookLiftTests.OutsideGit_RecordStaysOffLimitsWhateverTheDocsRoot`, `GuardHookLiftTests.WholeLift_HonoursAnEnclosingCheckoutsOffLimitsRule`, `GuardHookLiftTests.WholeLift_HonoursAnEnclosingCheckoutsRuleUnderItsSystemFolder` | Assert.Equal() Failure: Strings differ |
| D02-DYD2266b6-checkout-system-folder-open | run2 | GREEN | 0 of 242 | - |  |
| D03-DYD2268b4-holding-checkout-rules-unread | run2 | RED | 1 of 242 | `GuardLiftCommandTests.WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed` | expected exit 2: exit 0 |
| D04-DYD2272-asking-project-rules-unread | run2 | RED | 1 of 242 | `GuardLiftCommandTests.WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed` | expected exit 2: exit 0 |
| D05-DYD2272b1-nested-worktree-named-from-the-outer-root | run1 | RED | 5 of 238 | `GuardHookLiftTests.LiftInTheMainCheckout_OpensARelativeWriteInANestedWorktree`, `GuardHookLiftTests.WholeLift_HonoursAnEnclosingCheckoutsRuleUnderItsSystemFolder`, `GuardLiftCommandTests.PathAnEnclosingCheckoutMarksUnderItsSystemFolder_IsRefused` | Assert.Equal() Failure: Values differ |
| D06-DYD2272b4-project-case-folded | run1 | RED | 1 of 238 | `GuardHookLiftTests.OutsideGit_WholeLiftLeavesAProjectNamedInAnotherCaseClosed` | Assert.Equal() Failure: Strings differ |
| D07-DYD2266b6-both-system-folder-checks-gone | run3 | RED | 3 of 242 | `GuardLiftCommandTests.OffLimitsPath_IsRefused`, `GuardLiftCommandTests.WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed` | expected exit 2: exit 0 |
| W01-DYD1898-post-write-starts-the-full-tree | run5 | RED | 2 of 77 | `GuardPostWriteProcessTests.FromADeletedWorkingDirectory_ExitsZeroAndStillNudges` | exit 134 |
| W02-claude-argv-not-recognised | run5 | RED | 1 of 77 | `GuardPostWriteProcessTests.FromADeletedWorkingDirectory_ExitsZeroAndStillNudges` | exit 134 |
| W03-DYD1898-payload-wait-500ms | run1 | RED | 2 of 72 | `GuardPostWriteProcessTests.APayloadThatArrivesLate_IsStillRead` | Assert.Contains() Failure: Sub-string not found |
| W04-DYD1892-fifo-read | run1 | RED | 1 of 72 | `GuardPostWriteProcessTests.AFifoUnderSkills_IsNotRead` | took 00:00:05.0680406 |
| W05-no-deadline | run1 | RED | 1 of 72 | `GuardPostWriteProcessTests.ACheckPastItsDeadline_ShowsWhatItFound` | dotnet /tmp/dydo-test-9377d96e/bin/Debug/net10.0/dydo.dll guard --post-write ran past 00:00:30 |
| W06-deadline-silent | run1 | RED | 1 of 72 | `GuardPostWriteProcessTests.ACheckPastItsDeadline_ShowsWhatItFound` | Assert.StartsWith() Failure: String start does not match |
| W07-DYD1895-abandoned-check-shows-nothing | run1 | RED | 1 of 72 | `GuardPostWriteProcessTests.ACheckPastItsDeadline_ShowsWhatItFound` | Assert.Contains() Failure: Sub-string not found |
| W08-DYD1900-a-marker-fault-drops-every-notice | run1 | RED | 1 of 72 | `GuardPostWriteProcessTests.AMarkerThatCannotBeWritten_CostsNoOtherCommentItsNotice` | Assert.Contains() Failure: Sub-string not found |
| W09-post-write-flag-ignored | run1 | RED | 5 of 72 | `GuardPostWriteProcessTests.APayloadThatArrivesLate_IsStillRead`, `GuardPostWriteProcessTests.ThePostWriteHook_NeverRefuses` | Assert.Equal() Failure: Strings differ |
| W10-post-write-flag-and-event-ignored | run5 | RED | 10 of 77 | `GuardPostWriteProcessTests.ACheckPastItsDeadline_ShowsWhatItFound`, `GuardPostWriteProcessTests.AMarkerThatCannotBeWritten_CostsNoOtherCommentItsNotice`, `GuardPostWriteProcessTests.APayloadThatArrivesLate_IsStillRead`, `GuardPostWriteProcessTests.FromADeletedWorkingDirectory_ExitsZeroAndStillNudges`, `GuardPostWriteProcessTests.ThePostWriteHook_NeverRefuses` | Assert.StartsWith() Failure: String start does not match |
| W11-codex-argv-not-recognised | run5 | RED | 1 of 77 | `GuardPostWriteProcessTests.FromADeletedWorkingDirectory_ExitsZeroAndStillNudges` | exit 134 |

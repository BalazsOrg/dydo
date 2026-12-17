---
area: project
type: reference
---

# DYD-3323 - Setup rebuild, red-check plants

The plant table of [the setup rebuild record](./dyd-1741-setup-rebuild.md), kept apart for size.
Every row comes from one fresh run of the driver (kept out of the repo) on `a1ed5e4ea`, the round-1
candidate. P89 (a plant that did not build) and P102 (which survived, a test gap) ran again on the working
tree committed as `08731cd1f`, after P102's rows gained a write-time check (`results-r2b`). Round
2 (DYD-3349) split P84 into P84a and P84b, one per de501340 row, and added P114. All three ran on
the working tree of the round-2 fix, after merge `7403dae3` (`results-r3`). P115 guards the help
rows ported after merge `f8938888` (`results-r4`). Each plant is an exact source edit, or two for P20a/P20b. The driver applies it, runs
the named tests through `run_tests.py` under the 8G cap, keeps the raw log
(`/tmp/dyd3323-redcheck/results-r2/<plant>.log`), restores the bytes and asserts they match.
Result is failed/total of the selected rows; RED means at least one row failed on a test assertion,
not a build error. No earlier run is evidence here.

| Plant | Planted in | Tests | Result | First failure |
|---|---|---|---|---|
| P01-gitignore-agents-row | InitCommand.cs | EveryMode_WritesTheTreeTheEntryPointAndTheGitignoreRows | RED 4/4 | Assert.Contains() Failure: Item  |
| P02-none-wires-claude | InitCommand.cs | None_WiresNoRuntime | RED 1/1 | .claude/ was written by init non |
| P03-scaffold-skips-a-file | ScaffoldTree.cs | EachFrameworkDocument_IsTheScaffoldFileVerbatim | RED 1/35 | Expected file to exist: dydo/gui |
| P04-entry-placeholder | ScaffoldTree.cs | EntryPoint_IsTheTemplateWithTheProjectName | RED 1/1 | Assert.Equal() Failure: Strings  |
| P05-dydoversion-not-running | InitCommand.cs | FreshInit_RecordsTheRunningRelease_AndNoRetiredField, FreshInstall_InitsValidatesAndRecordsTheRelease | RED 2/2 | Assert.Equal() Failure: Strings  |
| P06-entry-point-overwritten | InitCommand.cs | ExistingDocumentsAndEntryPoint_AreLeftAsTheyAre | RED 1/1 | Assert.Equal() Failure: Strings  |
| P07-scaffold-overwrites-docs | ScaffoldTree.cs | ExistingDocumentsAndEntryPoint_AreLeftAsTheyAre, TypesFile_KeepsTheProjectsOwnTypes | RED 2/2 | Assert.Contains() Failure: Sub-s |
| P08-reinit-proceeds | InitCommand.cs | ExistingProject_IsNotReinitialized, ExitCodes_ReachTheShell | RED 2/2 | dydo init on an initialized proj |
| P09-principles-axiom-dropped | dydo-principles.md | PrinciplesReference_CarriesTheSkillsLaw_AndNothingPointsAtIt | RED 1/1 | Assert.All() Failure: 1 out of 7 |
| P10-principles-pointed-at | _reference.md | PrinciplesReference_CarriesTheSkillsLaw_AndNothingPointsAtIt | RED 1/1 | Scaffolded files pointing at the |
| P11-scanexclude-agents | ConfigFactory.cs | FreshInit_PassesCheck_WithAgentScratchExcluded | RED 1/2 | exit 1, expected 0 Checking /tmp |
| P12-onboarding-warning-sticks | UncustomizedDocsRule.cs | CustomizingTheFoundationDocuments_ClearsTheirWarnings | RED 1/1 | Assert.DoesNotContain() Failure: |
| P13-claude-depth | InitCommand.cs | Claude_CommitsTheGuardAndTheSettings_AndKeepsTheAllowListLocal | RED 2/2 | Assert.Equal() Failure: Strings  |
| P14-claude-allow-entry | InitCommand.cs | Claude_CommitsTheGuardAndTheSettings_AndKeepsTheAllowListLocal, ClaudeLocalSettings_AreMergedNotReplaced | RED 3/3 | Assert.All() Failure: 1 out of 6 |
| P15-claude-postwrite-matcher | InitCommand.cs | Claude_CommitsTheGuardAndTheSettings_AndKeepsTheAllowListLocal | RED 2/2 | Assert.Equal() Failure: Strings  |
| P16-claude-memory-true-kept | InitCommand.cs | NativeMemory_IsTurnedOff_OverAProjectsTrue | RED 1/1 | autoMemoryEnabled is not false |
| P17-codex-postwrite-matcher | InitCommand.cs | Codex_CommitsTheGuardTheRulesAndTheAgentSettings | RED 2/2 | Assert.Equal() Failure: Strings  |
| P18-codex-merge-rule-dydo-only | InitCommand.cs | Codex_CommitsTheGuardTheRulesAndTheAgentSettings | RED 2/2 | Assert.Matches() Failure: Patter |
| P19-codex-thread-cap | InitCommand.cs | Codex_CommitsTheGuardTheRulesAndTheAgentSettings | RED 2/2 | Assert.Matches() Failure: Patter |
| P20a-codex-memories-insert-true | InitCommand.cs | Codex_CommitsTheGuardTheRulesAndTheAgentSettings, JoinCodex_OnAFreshClone_InstallsTheCodexSettings | RED 3/3 | Assert.Matches() Failure: Patter |
| P20b-codex-memories-true-kept | InitCommand.cs | NativeMemory_IsTurnedOff_OverAProjectsTrue | RED 1/1 | Assert.Matches() Failure: Patter |
| P21-claude-wires-codex | InitCommand.cs | AHostNotSelected_GetsNoFiles | RED 1/2 | init claude wrote .codex |
| P22-stop-entry-kept | InitCommand.cs | EarlierClaudeHooks_CollapseToOneInPlace_AndForeignHooksStay | RED 2/2 | Assert.Equal() Failure: Collecti |
| P23-local-guard-kept | InitCommand.cs | EarlierClaudeHooks_CollapseToOneInPlace_AndForeignHooksStay | RED 2/2 | Assert.Equal() Failure: Collecti |
| P24a-old-guard-entries-kept | InitCommand.cs | EarlierClaudeHooks_CollapseToOneInPlace_AndForeignHooksStay | RED 2/2 | Assert.Equal() Failure: Collecti |
| P24b-guard-appended-not-in-place | InitCommand.cs | EarlierClaudeHooks_CollapseToOneInPlace_AndForeignHooksStay | RED 2/2 | Assert.Equal() Failure: Collecti |
| P25-settings-reflowed | InitCommand.cs | ClaudeSettings_KeepTheirText | RED 1/1 | the byte-order mark was dropped |
| P26-settings-bom-dropped | InitCommand.cs | ClaudeSettings_KeepTheirText | RED 1/1 | the byte-order mark was dropped |
| P27-depth-minimum-off | InitCommand.cs | AConflictingManagedValue_StopsInitBeforeAnyWrite | RED 1/4 | Assert.NotEqual() Failure: Value |
| P28a-codex-depth-minimum-off | InitCommand.cs | AConflictingManagedValue_StopsInitBeforeAnyWrite | RED 1/4 | Assert.NotEqual() Failure: Value |
| P28b-codex-cap-minimum-off | InitCommand.cs | AConflictingManagedValue_StopsInitBeforeAnyWrite | RED 1/4 | Assert.NotEqual() Failure: Value |
| P29-config-written-before-check | InitCommand.cs | AConflictingManagedValue_StopsInitBeforeAnyWrite | RED 4/4 | Expected the project unchanged;  |
| P30-generated-claude-md-kept | InitCommand.cs | AGeneratedClaudeMd_IsRemoved, Join_RemovesACopyOfTheEntryPoint | RED 2/2 | Expected file to NOT exist: CLAU |
| P31-claude-md-warning-gone | InitCommand.cs | AUserWrittenClaudeFile_IsKeptWithItsWarning | RED 1/3 | No warning names CLAUDE.md and @ |
| P32-claude-local-warning-gone | InitCommand.cs | AUserWrittenClaudeFile_IsKeptWithItsWarning | RED 1/3 | No warning names CLAUDE.local.md |
| P33-dot-claude-warning-gone | InitCommand.cs | AUserWrittenClaudeFile_IsKeptWithItsWarning | RED 1/3 | No warning names .claude/CLAUDE. |
| P34-init-completion-skipped | InitCommand.cs | Init_AppendsTheCompletionLineToTheDetectedProfile | RED 1/1 | Assert.Matches() Failure: Patter |
| P35-join-completion-skipped | InitCommand.cs | Join_AppendsTheCompletionLineToTheDetectedProfile | RED 1/1 | System.IO.FileNotFoundException  |
| P36-matcher-drops-powershell | InitCommand.cs | ClaudeGuardMatcher_NamesEveryGuardedTool | RED 1/1 | Assert.All() Failure: 1 out of 9 |
| P37-local-settings-replaced | InitCommand.cs | ClaudeLocalSettings_AreMergedNotReplaced | RED 1/1 | Assert.Equal() Failure: Strings  |
| P38a-codex-hooks-replaced | InitCommand.cs | CodexFiles_KeepTheProjectsOwnLines | RED 1/1 | Assert.Equal() Failure: Strings  |
| P38b-codex-toml-line-endings | InitCommand.cs | CodexFiles_KeepTheProjectsOwnLines | RED 1/1 | Assert.StartsWith() Failure: Str |
| P39-unknown-integration-accepted | InitCommand.cs | AnUnknownIntegration_IsRefused_AndWritesNothing | RED 1/1 | Assert.NotEqual() Failure: Value |
| P40-join-not-recorded | InitCommand.cs | Join_WiresTheHost_WithoutTouchingTheTree, JoiningASecondHost_RecordsBoth | RED 5/5 | integrations.codex not recorded: |
| P41-join-rescaffolds | InitCommand.cs | Join_WiresTheHost_WithoutTouchingTheTree | RED 3/3 | Expected file to NOT exist: dydo |
| P42-join-no-entry-point | InitCommand.cs | Join_WritesAMissingEntryPoint | RED 1/1 | Expected file to exist: AGENTS.m |
| P43-join-sets-dydoversion | InitCommand.cs | Join_LeavesDydoVersionAlone | RED 2/2 | Assert.Equal() Failure: Strings  |
| P44-malformed-json-accepted | InitCommand.cs | Join_RefusesMalformedClaudeSettings_AndLeavesThem | RED 1/4 | exit 0, expected a refusal |
| P45-non-object-accepted | InitCommand.cs | Join_RefusesMalformedClaudeSettings_AndLeavesThem | RED 1/4 | exit 0, expected a refusal |
| P46a-hooks-array-accepted | InitCommand.cs | Join_RefusesMalformedClaudeSettings_AndLeavesThem | RED 1/4 | exit 0, expected a refusal |
| P46b-pretooluse-object-accepted | InitCommand.cs | Join_RefusesMalformedClaudeSettings_AndLeavesThem | RED 1/4 | exit 0, expected a refusal |
| P47-rules-not-rewritten | InitCommand.cs | Join_RewritesTheCodexRules | RED 1/1 | Assert.Equal() Failure: Strings  |
| P48a-settings-rewritten-unchanged | InitCommand.cs | ARerunWithNothingToChange_WritesNoHostFile | RED 1/1 | Written with nothing to change:  |
| P48b-toml-rewritten-unchanged | InitCommand.cs | ARerunWithNothingToChange_WritesNoHostFile | RED 1/1 | Written with nothing to change:  |
| P49-join-gitignore-skipped | InitCommand.cs | Join_KeepsTheGitignoreRows | RED 1/1 | Assert.Contains() Failure: Item  |
| P50-join-reconcile-skipped | InitCommand.cs | Join_RemovesACopyOfTheEntryPoint | RED 1/1 | Expected file to NOT exist: CLAU |
| P51-join-outside-project-creates | InitCommand.cs | JoinOutsideAProject_IsRefused_AndWritesNothing | RED 1/1 | Assert.NotEqual() Failure: Value |
| P52-second-host-replaces-first | InitCommand.cs | JoiningASecondHost_RecordsBoth | RED 2/2 | Both hosts are not recorded: {"c |
| P53-adopt-v-kept | AdoptCommand.cs | Adopt_RecordsTheRelease | RED 1/3 | Expected success but got exit co |
| P54-adopt-any-value | AdoptCommand.cs | ANonRelease_ExitsTwo_AndLeavesTheFile, ExitCodes_ReachTheShell | RED 5/5 | exit 0, expected 2 Recorded dydo |
| P55a-config-save-reflowed | ConfigService.cs | Adopt_KeepsTheFilesText, JoinRecordingAnIntegration_KeepsTheConfigText | RED 2/2 | the byte-order mark was dropped |
| P55b-config-save-utf8 | ConfigService.cs | Adopt_KeepsAUtf16File, Adopt_KeepsTheFilesText, AdoptingAnUpgrade_KeepsTheEncodingAndUnknownKeys | RED 5/7 | the utf-16le mark is gone |
| P56-adopt-missing-exit-one | AdoptCommand.cs | AMissingOrUnparsableConfig_ExitsTwo | RED 1/2 | exit 1, expected 2 |
| P57-adopt-unparsable-overwritten | AdoptCommand.cs | AMissingOrUnparsableConfig_ExitsTwo | RED 1/2 | Expected the project unchanged;  |
| P58-empty-pattern-passes | ValidationService.cs | ABadNudgeField_IsAnError | RED 1/6 | exit 0, expected 1 Validation pa |
| P59-any-audience | ValidationService.cs | ABadNudgeField_IsAnError | RED 1/6 | exit 0, expected 1 Validation pa |
| P60a-any-match | ValidationService.cs | ABadNudgeField_IsAnError | RED 1/6 | exit 0, expected 1 Validation pa |
| P60b-new-file-refused | ValidationService.cs | AWellFormedNudge_Passes | RED 3/3 | exit 1, expected a clean pass |
| P61-bad-regex-passes | ValidationService.cs | ABadNudgeField_IsAnError | RED 1/6 | exit 0, expected 1 Validation pa |
| P62-empty-message-passes | ValidationService.cs | ABadNudgeField_IsAnError | RED 1/6 | exit 0, expected 1 Validation pa |
| P63-any-severity | ValidationService.cs | ABadNudgeField_IsAnError, ExitCodes_ReachTheShell | RED 2/7 | dydo validate with a bad nudge:  |
| P64-claude-check-always | ValidationService.cs | WithoutTheClaudeIntegration_NoSettingsAreChecked, FreshInit_Validates | RED 3/5 | exit 0, expected a clean pass |
| P65-bare-guard-counts | ClaudeGuardWiring.cs | AClaudeProjectWithoutItsCommittedGuard_GetsOneWarning | RED 1/10 | Assert.Contains() Failure: Sub-s |
| P66-local-settings-read | ClaudeGuardWiring.cs | AClaudeProjectWithoutItsCommittedGuard_GetsOneWarning | RED 5/10 | Assert.Contains() Failure: Sub-s |
| P67-unreadable-silent | ClaudeGuardWiring.cs | AClaudeProjectWithoutItsCommittedGuard_GetsOneWarning | RED 1/10 | Assert.Contains() Failure: Sub-s |
| P68-invalid-json-silent | ClaudeGuardWiring.cs | AClaudeProjectWithoutItsCommittedGuard_GetsOneWarning | RED 1/10 | Assert.Contains() Failure: Sub-s |
| P69-non-object-silent | ClaudeGuardWiring.cs | AClaudeProjectWithoutItsCommittedGuard_GetsOneWarning | RED 1/10 | Assert.Contains() Failure: Sub-s |
| P70-hooks-non-object-silent | ClaudeGuardWiring.cs | AClaudeProjectWithoutItsCommittedGuard_GetsOneWarning | RED 1/10 | Assert.Contains() Failure: Sub-s |
| P71-pretooluse-non-array-silent | ClaudeGuardWiring.cs | AClaudeProjectWithoutItsCommittedGuard_GetsOneWarning | RED 1/10 | Assert.Contains() Failure: Sub-s |
| P72-missing-silent | ClaudeGuardWiring.cs | AClaudeProjectWithoutItsCommittedGuard_GetsOneWarning | RED 1/10 | Assert.Contains() Failure: Sub-s |
| P73-matcher-required | ClaudeGuardWiring.cs | TheGuardAnywhereUnderPreToolUse_Counts | RED 1/2 | exit 0, expected a clean pass |
| P74-root-option-ignored | PathUtils.cs | Root_ValidatesTheNamedProject, TheNearestConfig_IsTheOneRead | RED 2/2 | exit 2, expected the named proje |
| P76-null-entries-accepted | ConfigService.cs | AMalformedConfig_IsAValidationError, AMalformedConfig_StopsCheck | RED 2/24 | a scanExclude entry null: exit 0 |
| P77-root-name-accepted | ConfigService.cs | AMalformedConfig_IsAValidationError, AMalformedConfig_StopsCheck | RED 2/24 | root part longer than a file nam |
| P78-root-through-file-accepted | ConfigService.cs | AMalformedConfig_IsAValidationError, AMalformedConfig_StopsCheck | RED 1/24 | root running through a file: exi |
| P79-lenient-utf8 | ConfigService.cs | AMalformedConfig_IsAValidationError, AMalformedConfig_StopsCheck | RED 1/24 | bytes not valid UTF-8: exit 0, e |
| P80a-utf8-mark-unread | ConfigService.cs | AWellFormedConfig_Validates | RED 1/7 | UTF-8 with a byte-order mark: ex |
| P80b-utf16le-mark-unread | ConfigService.cs | AWellFormedConfig_Validates | RED 1/7 | UTF-16 LE marked: exit 1 |
| P80c-utf16be-mark-unread | ConfigService.cs | AWellFormedConfig_Validates | RED 1/7 | UTF-16 BE marked: exit 1 |
| P80d-utf32le-mark-unread | ConfigService.cs | AWellFormedConfig_Validates | RED 1/7 | UTF-32 LE marked: exit 1 |
| P81-json-errors-default | ConfigService.cs | AMalformedConfig_IsAValidationError, AMalformedConfig_StopsCheck | RED 6/24 | nudges of the wrong type: exit 0 |
| P82-empty-root-malformed | ConfigService.cs | AWellFormedConfig_Validates | RED 1/7 | an empty root, meaning dydo: exi |
| P83-unknown-keys-refused | ConfigService.cs | A2xConfig_StillValidates | RED 1/1 | exit 1 |
| P85-dyd736-pattern-restored | ConfigFactory.cs | APrefixedPrCreate_MeetsTheReviewBlockNudge | RED 4/4 | System.Text.Json.JsonReaderExcep |
| P86-until-nudge-gone | ConfigFactory.cs | AnOpenEndedUntilLoop_MeetsThePollLoopNudge | RED 2/4 | System.Text.Json.JsonReaderExcep |
| P87-env-options-ambiguous | ConfigFactory.cs | ALongEnvOptionChain_IsReadWithinTheBudget | RED 1/2 | Expected an allowed call but got |
| P88-process-exit-zero | Program.cs | ExitCodes_ReachTheShell | RED 1/1 | dydo validate with a bad nudge:  |
| P89-codex-shell-names-dropped | InitCommand.cs | Codex_CommitsTheGuardTheRulesAndTheAgentSettings | RED 2/2 | Assert.All() Failure: 3 out of 9 |
| P90-hook-type-wrong | InitCommand.cs | Codex_CommitsTheGuardTheRulesAndTheAgentSettings | RED 2/2 | Assert.All() Failure: 2 out of 2 |
| P91-archive-forbidden | InitCommand.cs | Codex_CommitsTheGuardTheRulesAndTheAgentSettings | RED 2/2 | Assert.Matches() Failure: Patter |
| P92-clean-forbidden | InitCommand.cs | Codex_CommitsTheGuardTheRulesAndTheAgentSettings | RED 2/2 | Assert.Matches() Failure: Patter |
| P93-merge-forbidden | InitCommand.cs | Codex_CommitsTheGuardTheRulesAndTheAgentSettings | RED 2/2 | Assert.Matches() Failure: Patter |
| P94-archive-exe-dropped | InitCommand.cs | Codex_CommitsTheGuardTheRulesAndTheAgentSettings | RED 2/2 | Assert.Matches() Failure: Patter |
| P95-mixed-entry-dropped | InitCommand.cs | EarlierClaudeHooks_CollapseToOneInPlace_AndForeignHooksStay, EarlierCodexHooks_CollapseToOneInPlace_AndForeignHooksStay | RED 4/4 | Assert.Equal() Failure: Collecti |
| P96-local-hooks-dropped | InitCommand.cs | EarlierClaudeHooks_CollapseToOneInPlace_AndForeignHooksStay | RED 2/2 | Assert.Equal() Failure: Collecti |
| P97-local-stop-kept | InitCommand.cs | EarlierClaudeHooks_CollapseToOneInPlace_AndForeignHooksStay | RED 2/2 | Assert.Empty() Failure: Collecti |
| P98-codex-stop-kept | InitCommand.cs | EarlierCodexHooks_CollapseToOneInPlace_AndForeignHooksStay, JoinCodex_ChangesOnlyDydosLinesOfTheCodexFiles | RED 4/4 | Assert.Equal() Failure: Collecti |
| P99-committed-allow-list | InitCommand.cs | EarlierClaudeHooks_CollapseToOneInPlace_AndForeignHooksStay, JoinClaude_ChangesOnlyDydosLinesOfTheCommittedSettings | RED 4/4 | Assert.Null() Failure: Value is  |
| P100-codex-hooks-reformatted | InitCommand.cs | JoinCodex_ChangesOnlyDydosLinesOfTheCodexFiles, JoinAll_KeepsUtf16HookFiles | RED 3/3 | Assert.All() Failure: 2 out of 2 |
| P101-first-adoption-skipped | AdoptCommand.cs | FirstAdoption_InsertsTheVersion_KeepingEveryLine | RED 1/1 | Assert.Equal() Failure: Strings  |
| P102-unchanged-config-rewritten | ConfigService.cs | AdoptingTheRecordedRelease_LeavesAMarkedConfigByteIdentical, RepeatedJoinAndAdopt_LeaveEveryFileByteIdentical | RED 6/6 | dydo.json was written with nothi |
| P80e-utf32be-mark-unread | ConfigService.cs | AWellFormedConfig_Validates | RED 1/7 | UTF-32 BE marked: exit 1 |
| P105-join-entry-before-preflight | InitCommand.cs | AConflictingManagedValue_StopsJoinBeforeAnyWrite | RED 2/2 | Expected the project unchanged;  |
| P106-join-host-settings-skipped | InitCommand.cs | JoinClaude_OnAFreshClone_InstallsTheClaudeSettings, JoinCodex_OnAFreshClone_InstallsTheCodexSettings | RED 2/2 | System.IO.FileNotFoundException  |
| P108-fix-text-dropped | ClaudeGuardWiring.cs | AClaudeProjectWithoutItsCommittedGuard_GetsOneWarning, RejoiningClaude_ClearsTheWarning | RED 6/11 | Assert.Contains() Failure: Sub-s |
| P109-readable-step-dropped | ClaudeGuardWiring.cs | AClaudeProjectWithoutItsCommittedGuard_GetsOneWarning | RED 1/10 | Assert.Contains() Failure: Sub-s |
| P110-fix-json-step-dropped | ClaudeGuardWiring.cs | AClaudeProjectWithoutItsCommittedGuard_GetsOneWarning | RED 4/10 | Assert.Contains() Failure: Sub-s |
| P111a-first-entry-only | ClaudeGuardWiring.cs | TheGuardAnywhereUnderPreToolUse_Counts | RED 2/2 | exit 0, expected a clean pass |
| P111b-first-hook-only | ClaudeGuardWiring.cs | TheGuardAnywhereUnderPreToolUse_Counts | RED 2/2 | exit 0, expected a clean pass |
| P112-posttooluse-counts | ClaudeGuardWiring.cs | AClaudeProjectWithoutItsCommittedGuard_GetsOneWarning | RED 1/10 | Assert.Contains() Failure: Sub-s |
| P113-missing-config-passes | ValidationService.cs | WithoutADydoJson_ValidateReportsAnError | RED 1/1 | exit 0, expected 1 Validation pa |
| P84a-worktree-reads-main | ConfigService.cs | AWorktreeInsideTheProject_ReadsItsOwnTree | RED 1/1 | System.Text.Json.JsonReaderExcep |
| P84b-system-worktree-reads-main | ConfigService.cs | AWorktreeInTheMainProjectsSystemFolder_KeepsItsOwnWarnMarker | RED 1/1 | The main project's dydo/_system/ |
| P114-join-records-last-host-only | InitCommand.cs | JoiningAll_RecordsBothHosts | RED 1/1 | Both hosts are not recorded: {"n |
| P115-option-construction-throws | InitCommand.cs | Help_StartsAndExitsZero | RED 8/8 | dydo adopt --help: exit 134, exp |

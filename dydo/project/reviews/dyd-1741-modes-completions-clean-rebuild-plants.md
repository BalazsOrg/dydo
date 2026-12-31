---
area: project
type: reference
---

# DYD-3324 - Red-check record for the modes, completions and clean rebuild

The plant table behind [the rebuild record](./dyd-1741-modes-completions-clean-rebuild.md). Each
plant is one exact source edit that matched once. It ran `python3
DynaDocs.Tests/coverage/run_tests.py -- --filter <the tests named>` under the gate lock and the 8G
cap, and was restored by its bytes. Logs are under `/tmp/dyd3324/logs/` on the writer's host.
Test names drop the `DynaDocs.Tests.Machine.` and `Clean.` prefixes.

**Round 2, the table below.** All 121 plants ran in one pass on `3bda1f247`, the fix for review
round 1 (DYD-3366). Every one turned its tests red. The 15 new plants are A13-A14, B17-B18,
K16-K17, R14-R16, C17-C19, I15, M17 and F01. They plant what the reviewer showed survived, and F01
plants the DYD-3367 cleanup. Round 1's four green plants are red now:

- C09 and C10, now that the zsh and PowerShell argument passing is read at the output;
- B03, through the branch-description row;
- B12, through the XDG `merge=union` row.

**Round 1, on `4a4918509` to `e3457a792`.** 106 plants, 102 red. Its record claimed B03 and B12
could not be told apart by any input; review round 1 showed both claims false. Rows the red check
found green and tightened then:

- I03: one install, not two, since the second repaired the first;
- K03: the main-checkout row ran from inside main;
- K04: the current directory's tree is also the current top;
- K08: the busy process was git, which moves its own working directory.

The first tries at M14 and M15 planted a `Severity` field the mode-set path never reads.

| Plant | Planted in | Tests selected | Red rows | First failure |
|---|---|---|---|---|
| M01-default-on | `ModeState.cs` | ModeTests.Show_ | RED 1 of 1 | Assert.Equal() Failure: Strings di |
| M02-store-name | `ModeState.cs` | ModeTests.Set_IsReadBack | RED 2 of 2 | System.IO.FileNotFoundException :  |
| M03-store-per-project | `ModeState.cs` | ModeTests.Set_IsReadBack | RED 2 of 2 | System.IO.DirectoryNotFoundExcepti |
| M04-set-prints-nothing | `ModeCommand.cs` | ModeTests.Set_IsReadBack | RED 2 of 2 | Assert.Equal() Failure: Values dif |
| M05-unknown-flag-exit1 | `ModeCommand.cs` | ModeTests.Set_AnUnknown | RED 3 of 6 | Assert.Equal() Failure: Values dif |
| M06-value-any-case | `ModeCommand.cs` | ModeTests.Set_AnUnknown | RED 1 of 6 | Assert.Equal() Failure: Values dif |
| M07-flag-any-case | `ModeState.cs` | ModeTests.Set_AnUnknown | RED 1 of 6 | Assert.Equal() Failure: Values dif |
| M08-refusal-writes | `ModeCommand.cs` | ModeTests.Set_AnUnknown | RED 2 of 6 | Assert.Equal() Failure: Collection |
| M09-catch-no-ioexception | `ModeCommand.cs` | ModeTests.Set_TheStoreRefuses | RED 4 of 8 | Assert.Equal() Failure: Values dif |
| M10-catch-no-unauthorized | `ModeCommand.cs` | ModeTests.Set_TheStoreRefuses | RED 4 of 8 | Assert.Equal() Failure: Values dif |
| M11-error-no-path | `ModeCommand.cs` | ModeTests.Set_TheStoreRefuses | RED 2 of 8 | Assert.Contains() Failure: Sub-str |
| M12-error-no-cause | `ModeCommand.cs` | ModeTests.Set_TheStoreRefuses | RED 8 of 8 | Assert.Contains() Failure: Sub-str |
| M13-failure-prints-flags | `ModeCommand.cs` | ModeTests.Set_TheStoreRefuses | RED 8 of 8 | Assert.Equal() Failure: Strings di |
| M14-no-reminder | `GuardCommand.cs` | ModeTests.AGuardedModeSet | RED 2 of 2 | Assert.Contains() Failure: Sub-str |
| M15-retry-blocked | `GuardCommand.cs` | ModeTests.AGuardedModeSet | RED 2 of 2 | Assert.Equal() Failure: Values dif |
| M16-guard-sets-mode | `GuardCommand.ModeSet.cs` | ModeTests.AGuardedModeSet | RED 1 of 2 | Assert.Equal() Failure: Collection |
| C01-bash-registers-other | `CompletionsCommand.cs` | CompletionsTests.Completions_EachShell, CompletionsTests.BashScript | RED 1 of 9 | Assert.Contains() Failure: Item no |
| C02-zsh-registers-other | `CompletionsCommand.cs` | CompletionsTests.Completions_EachShell | RED 1 of 3 | Assert.Contains() Failure: Item no |
| C03-pwsh-registers-other | `CompletionsCommand.cs` | CompletionsTests.Completions_EachShell | RED 1 of 3 | Assert.Contains() Failure: Item no |
| C04-bash-calls-complete | `CompletionsCommand.cs` | CompletionsTests.Completions_EachShell, CompletionsTests.BashScript | RED 7 of 9 | Assert.Contains() Failure: Sub-str |
| C05-zsh-calls-complete | `CompletionsCommand.cs` | CompletionsTests.Completions_EachShell | RED 1 of 3 | Assert.Contains() Failure: Sub-str |
| C06-pwsh-calls-complete | `CompletionsCommand.cs` | CompletionsTests.Completions_EachShell | RED 1 of 3 | Assert.Contains() Failure: Sub-str |
| C07-bash-position | `CompletionsCommand.cs` | CompletionsTests.BashScript | RED 6 of 6 | bash exited 1: Stack Trace: |
| C08-bash-no-filter | `CompletionsCommand.cs` | CompletionsTests.BashScript | RED 5 of 6 | Assert.Equal() Failure: Collection |
| C09-zsh-position | `CompletionsCommand.cs` | CompletionsTests | RED 1 of 19 | Assert.Contains() Failure: Item no |
| C10-pwsh-position | `CompletionsCommand.cs` | CompletionsTests | RED 1 of 19 | Assert.Contains() Failure: Item no |
| C11-unknown-shell-exit0 | `CompletionsCommand.cs` | CompletionsTests.Completions_AnUnsupported | RED 1 of 1 | Assert.Equal() Failure: Values dif |
| C12-no-clean | `CompletionProvider.cs` | CompletionsTests.CompletionCommand_Offers | RED 1 of 5 | Assert.All() Failure: 1 out of 18  |
| C13-init-no-codex | `CompletionProvider.cs` | CompletionsTests.BashScript | RED 1 of 6 | Assert.Equal() Failure: Collection |
| C14-completions-no-zsh | `CompletionProvider.cs` | CompletionsTests.BashScript | RED 1 of 6 | bash exited 1: Stack Trace: |
| C15-subcommands-at-3 | `CompletionProvider.cs` | CompletionsTests.BashScript | RED 5 of 6 | bash exited 1: Stack Trace: |
| C16-top-level-at-0 | `CompletionProvider.cs` | CompletionsTests.BashScript | RED 1 of 6 | bash exited 1: Stack Trace: |
| I01-bash-line | `ShellCompletionInstaller.cs` | CompletionProfileTests.InitAndJoin | RED 2 of 4 | Assert.Equal() Failure: Collection |
| I02-zsh-line | `ShellCompletionInstaller.cs` | CompletionProfileTests.InitAndJoin | RED 2 of 4 | Assert.Equal() Failure: Collection |
| I03-pwsh-line | `ShellCompletionInstaller.cs` | CompletionProfileTests.PowerShellProfile_GetsTheLine | RED 4 of 4 | Assert.Equal() Failure: Collection |
| I04-bash-always-profile | `ShellCompletionInstaller.cs` | CompletionProfileTests.InitAndJoin | RED 1 of 4 | Assert.Equal() Failure: Collection |
| I05-bash-never-profile | `ShellCompletionInstaller.cs` | CompletionProfileTests.InitAndJoin | RED 1 of 4 | System.IO.FileNotFoundException :  |
| I06-zsh-undetected | `ShellCompletionInstaller.cs` | CompletionProfileTests.InitAndJoin | RED 2 of 4 | System.IO.FileNotFoundException :  |
| I07-posix-twice | `ShellCompletionInstaller.cs` | CompletionProfileTests.InitAndJoin | RED 4 of 4 | Assert.Equal() Failure: Collection |
| I08-pwsh-twice | `ShellCompletionInstaller.cs` | CompletionProfileTests.PowerShellProfile_GetsTheLine | RED 4 of 4 | Assert.Equal() Failure: Collection |
| I09-pwsh-utf8 | `ShellCompletionInstaller.cs` | CompletionProfileTests.PowerShellProfile_GetsTheLine | RED 2 of 4 | Assert.Equal() Failure: Collection |
| I10-no-repair | `ShellCompletionInstaller.cs` | CompletionProfileTests.PowerShellProfile_TheOldLine | RED 2 of 2 | Assert.Equal() Failure: Collection |
| I11-loose-repair | `ShellCompletionInstaller.cs` | CompletionProfileTests.PowerShellProfile_ABlock | RED 1 of 3 | Assert.Equal() Failure: Collection |
| I12-no-shell-writes | `ShellCompletionInstaller.cs` | CompletionProfileTests.Init_WithNoShell | RED 3 of 3 | Assert.Empty() Failure: Collection |
| I13-join-no-install | `InitCommand.cs` | CompletionProfileTests.InitAndJoin | RED 2 of 4 | System.IO.FileNotFoundException :  |
| I14-init-no-install | `InitCommand.cs` | CompletionProfileTests.InitAndJoin | RED 2 of 4 | System.IO.FileNotFoundException :  |
| K01-usage-none | `WorktreeCleaner.cs` | CleanTargetTests.NoTargetOrBoth | RED 2 of 3 | Assert.Equal() Failure: Values dif |
| K02-usage-both | `WorktreeCleaner.cs` | CleanTargetTests.NoTargetOrBoth | RED 1 of 3 | Assert.Equal() Failure: Values dif |
| K03-main-removed | `WorktreeCleaner.cs` | CleanTargetTests.AWorktreeItNeverTouches, CleanTargetTests.All_ | RED 1 of 9 | Assert.Equal() Failure: Values dif |
| K04-current-dir | `WorktreeCleaner.cs` | CleanTargetTests.AWorktreeItNeverTouches | RED 1 of 8 | System.IO.DirectoryNotFoundExcepti |
| K05-t3-root | `WorktreeCleaner.cs` | CleanTargetTests.AWorktreeItNeverTouches, CleanTargetTests.All_ | RED 2 of 9 | Assert.Equal() Failure: Values dif |
| K06-locked | `WorktreeCleaner.cs` | CleanTargetTests.AWorktreeItNeverTouches, CleanTargetTests.All_ | RED 3 of 9 | Assert.Equal() Failure: Values dif |
| K07-busy-unchecked | `WorktreeCleaner.cs` | CleanTargetTests.AWorktreeItNeverTouches | RED 1 of 8 | Assert.Equal() Failure: Values dif |
| K08-proc-scan-blind | `WorktreeProcessProbe.cs` | CleanTargetTests.AWorktreeItNeverTouches | RED 1 of 8 | Assert.Equal() Failure: Values dif |
| K09-head-config-unread | `ArchivePlan.cs` | CleanTargetTests.AWorktreeItNeverTouches, CleanArchiveTests.EvidenceUnderEveryDydoRoot | RED 1 of 11 | Assert.Equal() Failure: Values dif |
| K10-tree-config-unread | `ArchivePlan.cs` | CleanTargetTests.AWorktreeItNeverTouches, CleanTargetTests.ADryRun_Skips, CleanArchiveTests.EvidenceUnderEveryDydoRoot | RED 3 of 12 | Assert.Equal() Failure: Values dif |
| K11-named-skip-exit0 | `WorktreeCleaner.cs` | CleanTargetTests.AWorktreeItNeverTouches, CleanTargetTests.AnUnknown | RED 9 of 9 | Assert.Equal() Failure: Values dif |
| K12-all-skip-exit2 | `WorktreeCleaner.cs` | CleanTargetTests.All_ | RED 1 of 1 | Assert.Equal() Failure: Values dif |
| K13-no-branch-names | `WorktreeCleaner.cs` | CleanTargetTests.ANamedWorktree | RED 1 of 3 | Assert.Equal() Failure: Values dif |
| K14-relative-path | `WorktreeCleaner.cs` | CleanTargetTests.ANamedWorktree | RED 1 of 3 | Assert.Equal() Failure: Values dif |
| K15-skip-deletes-branch | `WorktreeCleaner.cs` | CleanTargetTests.AWorktreeItNeverTouches, CleanArchiveTests.AnArchiveThatCannot | RED 8 of 9 | Assert.EndsWith() Failure: String  |
| B01-no-ancestor-check | `MergedBranchJudge.cs` | CleanBranchTests.ABranchOriginHolds | RED 2 of 6 | Assert.Contains() Failure: Sub-str |
| B02-no-squash-check | `MergedBranchJudge.cs` | CleanBranchTests.ABranchOriginHolds, CleanSquashCheckTests.InASha256, CleanBranchTests.ADryRun_ | RED 6 of 9 | Assert.Contains() Failure: Sub-str |
| B03-no-branch-d | `WorktreeCleaner.cs` | CleanBranchTests, CleanTargetTests | RED 1 of 37 | Assert.False() Failure Expected: F |
| B04-no-update-ref | `WorktreeCleaner.cs` | CleanBranchTests.ABranchOriginHolds, CleanTargetTests.ANamedWorktree | RED 8 of 9 | Assert.StartsWith() Failure: Strin |
| B05-update-ref-unverified | `WorktreeCleaner.cs` | CleanBranchTests.ABranchThatMoves | RED 1 of 1 | Assert.Contains() Failure: Sub-str |
| B06-no-fetch | `MergedBranchJudge.cs` | CleanBranchTests.ABranchOriginLacks, CleanBranchTests.ADryRun_ | RED 2 of 9 | Assert.Contains() Failure: Sub-str |
| B07-stale-origin-head | `MergedBranchJudge.cs` | CleanBranchTests.ABranchOriginLacks | RED 1 of 8 | Assert.Contains() Failure: Sub-str |
| B08-no-local-head | `MergedBranchJudge.cs` | CleanBranchTests.WhenOriginCannotAnswer | RED 1 of 3 | Assert.Contains() Failure: Sub-str |
| B09-stand-in-order | `MergedBranchJudge.cs` | CleanBranchTests.WhenOriginCannotAnswer | RED 1 of 3 | Assert.Contains() Failure: Sub-str |
| B10-no-origin-remote | `MergedBranchJudge.cs` | CleanBranchTests.ABranchOriginLacks | RED 1 of 8 | Assert.Contains() Failure: Sub-str |
| B11-scratch-inherits-git-vars | `GitRunner.cs` | CleanSquashCheckTests | RED 4 of 12 | Assert.Contains() Failure: Sub-str |
| B12-scratch-global | `MergedBranchJudge.cs` | CleanSquashCheckTests | RED 1 of 12 | Assert.Contains() Failure: Sub-str |
| B13-merge-in-repository | `MergedBranchJudge.cs` | CleanSquashCheckTests, CleanBranchTests.ADryRun_ | RED 9 of 13 | Assert.Contains() Failure: Sub-str |
| B14-sha1-only | `MergedBranchJudge.cs` | CleanSquashCheckTests.InASha256 | RED 1 of 2 | Assert.Contains() Failure: Sub-str |
| B15-alternates-in-env | `MergedBranchJudge.cs` | CleanBranchTests.ABranchOriginHolds | RED 1 of 6 | Assert.Contains() Failure: Sub-str |
| B16-no-optional-locks-off | `GitRunner.cs` | CleanSubmoduleTests.ADryRun_ | RED 1 of 1 | Assert.Equal() Failure: Collection |
| A01-patch-unstaged-only | `CleanArchive.cs` | CleanArchiveTests.UncommittedWork | RED 1 of 1 | Assert.Equal() Failure: Collection |
| A02-untracked-not-copied | `CleanArchive.cs` | CleanArchiveTests.UncommittedWork | RED 1 of 1 | System.IO.DirectoryNotFoundExcepti |
| A03-evidence-not-copied | `CleanArchive.cs` | CleanArchiveTests.UncommittedWork, CleanArchiveTests.EvidenceUnderEveryDydoRoot | RED 4 of 4 | System.IO.DirectoryNotFoundExcepti |
| A04-default-root-dropped | `ArchivePlan.cs` | CleanArchiveTests.EvidenceUnderEveryDydoRoot, CleanArchiveTests.UncommittedWork | RED 1 of 4 | Assert.Equal() Failure: Collection |
| A05-build-output-case | `ArchivePlan.cs` | CleanArchiveTests.EvidenceUnderEveryDydoRoot | RED 3 of 3 | Assert.Equal() Failure: Collection |
| A06-build-output-kept | `ArchivePlan.cs` | CleanArchiveTests.EvidenceUnderEveryDydoRoot | RED 3 of 3 | Assert.Equal() Failure: Collection |
| A07-manifest-head | `CleanArchive.cs` | CleanArchiveTests.UncommittedWork | RED 1 of 1 | Assert.Equal() Failure: Values dif |
| A08-manifest-link-target | `CleanArchive.cs` | CleanArchiveTests.UncommittedWork, CleanArchiveTests.LinksInTheTree | RED 2 of 2 | Assert.Equal() Failure: Collection |
| A09-warning-drops-untracked | `WorktreeCleaner.cs` | CleanArchiveTests.UncommittedWork | RED 1 of 1 | Assert.Contains() Failure: Sub-str |
| A10-failed-archive-removes | `WorktreeCleaner.cs` | CleanArchiveTests.AnArchiveThatCannot | RED 1 of 1 | System.IO.DirectoryNotFoundExcepti |
| A11-linked-archive-followed | `CleanArchive.cs` | CleanArchiveTests.AnArchiveFolderThatIsALink | RED 2 of 2 | Assert.Equal() Failure: Values dif |
| A12-entry-line-plain | `WorktreeCleaner.cs` | CleanArchiveTests.UncommittedWork, CleanRetentionTests.ADryRun_Says | RED 2 of 2 | Assert.StartsWith() Failure: Strin |
| R01-retention-100 | `CleanArchive.cs` | CleanRetentionTests.ARun_PrunesEntriesOlder | RED 1 of 4 | Assert.Equal() Failure: Values dif |
| R02-retention-80 | `CleanArchive.cs` | CleanRetentionTests.ARun_PrunesEntriesOlder | RED 1 of 4 | Assert.Equal() Failure: Values dif |
| R03-cap-doubled | `CleanArchive.cs` | CleanRetentionTests.ARun_PrunesTheOldest | RED 1 of 1 | Assert.Equal() Failure: Collection |
| R04-same-run-pruned | `CleanArchive.cs` | CleanRetentionTests.TheEntryARunWrites | RED 1 of 1 | Assert.Single() Failure: The colle |
| R05-dry-run-prunes | `CleanArchive.cs` | CleanRetentionTests.ADryRunOrAListing, CleanRetentionTests.ADryRun_Says | RED 2 of 3 | Assert.Equal() Failure: Collection |
| R06-listing-prunes | `CleanCommand.cs` | CleanRetentionTests.ADryRunOrAListing | RED 1 of 2 | Assert.Equal() Failure: Collection |
| R07-cap-zero-ok | `WorktreeCleaner.cs` | CleanRetentionTests.ACapThatIs | RED 1 of 4 | Assert.Equal() Failure: Values dif |
| R08-cap-negative-ok | `WorktreeCleaner.cs` | CleanRetentionTests.ACapThatIs | RED 1 of 4 | Assert.Equal() Failure: Values dif |
| R09-cap-parse-error-default | `WorktreeCleaner.cs` | CleanRetentionTests.ACapThatIs | RED 2 of 4 | Assert.Equal() Failure: Values dif |
| R10-dry-run-removes | `WorktreeCleaner.cs` | CleanRetentionTests.ADryRun_Says, CleanBranchTests.ADryRun_ | RED 2 of 2 | Assert.StartsWith() Failure: Strin |
| R11-dry-run-busy-check | `WorktreeCleaner.cs` | CleanRetentionTests.ADryRun_RunsNoBusy | RED 1 of 1 | Assert.Equal() Failure: Values dif |
| R12-stranded-unlocked | `WorktreeCleaner.cs` | CleanRetentionTests.ABusyProbe | RED 1 of 2 | Assert.Contains() Failure: Sub-str |
| R13-stranded-stops-run | `WorktreeCleaner.cs` | CleanRetentionTests.ABusyProbe | RED 1 of 2 | Assert.Contains() Failure: Sub-str |
| S01-untracked-ignored | `SubmoduleWork.cs` | CleanSubmoduleTests.ASubmoduleHoldingWork | RED 1 of 7 | Assert.Equal() Failure: Values dif |
| S02-head-only | `SubmoduleWork.cs` | CleanSubmoduleTests.ASubmoduleHoldingWork | RED 3 of 7 | Assert.Equal() Failure: Values dif |
| S03-unpushed-ignored | `SubmoduleWork.cs` | CleanSubmoduleTests.ASubmoduleHoldingWork | RED 4 of 7 | Assert.Equal() Failure: Values dif |
| S04-no-submodule-check | `WorktreeCleaner.cs` | CleanSubmoduleTests.ASubmoduleHoldingWork | RED 7 of 7 | Assert.Equal() Failure: Values dif |
| A13-last-root-only | `ArchivePlan.cs` | CleanArchiveTests | RED 1 of 9 | Assert.Equal() Failure: Collection |
| A14-entry-name-wrong | `CleanArchive.cs` | CleanArchiveTests.UncommittedWork | RED 1 of 1 | entry 20261217T110618Z-feature-wro |
| B17-sha256-always-empty | `MergedBranchJudge.cs` | CleanSquashCheckTests.InASha256 | RED 1 of 2 | Assert.Contains() Failure: Sub-str |
| B18-failed-check-deletes | `MergedBranchJudge.cs` | CleanSquashCheckTests.ASquashCheckThatFails | RED 1 of 1 | Assert.Contains() Failure: Sub-str |
| K16-detached-lock-ignored | `WorktreeCleaner.cs` | CleanTargetTests.AWorktreeItNeverTouches | RED 1 of 8 | Assert.Equal() Failure: Values dif |
| K17-locked-reason | `WorktreeCleaner.cs` | CleanTargetTests.AWorktreeItNeverTouches | RED 2 of 8 | Assert.Contains() Failure: Sub-str |
| R14-one-move-back | `WorktreeProcessProbe.cs` | CleanRetentionTests.ABusyProbe | RED 1 of 2 | Assert.Equal() Failure: Values dif |
| R15-default-cap-1mb | `CleanConfig.cs` | CleanRetentionTests.WithoutACap | RED 1 of 1 | Assert.Equal() Failure: Collection |
| R16-default-cap-2048 | `CleanConfig.cs` | CleanRetentionTests.WithoutACap | RED 1 of 1 | Assert.Equal() Failure: Collection |
| C17-values-dropped | `CompletionProvider.cs` | CompletionsTests.CompletionCommand_Offers | RED 1 of 5 | Assert.All() Failure: 2 out of 18  |
| C18-init-none-dropped | `CompletionProvider.cs` | CompletionsTests.CompletionCommand_Offers | RED 1 of 5 | Assert.Equal() Failure: Collection |
| C19-powershell-dropped | `CompletionProvider.cs` | CompletionsTests.CompletionCommand_Offers | RED 1 of 5 | Assert.Equal() Failure: Collection |
| I15-new-pwsh-profile-refused | `ShellCompletionInstaller.cs` | CompletionProfileTests.PowerShellProfile_ThatDoesNot | RED 1 of 1 | System.IO.DirectoryNotFoundExcepti |
| M17-only-on-handled | `ModeCommand.cs` | ModeTests.Set_TheStoreRefuses | RED 4 of 8 | Assert.Equal() Failure: Values dif |
| F01-setup-no-cleanup | `MachineIsolation.cs` | MachineIsolationTests | RED 1 of 1 | Assert.Equal() Failure: Strings di |

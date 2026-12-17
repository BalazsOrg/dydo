---
area: project
type: reference
---

# DYD-3324 - Red-check record for the modes, completions and clean rebuild

The plant table behind [the rebuild record](./dyd-1741-modes-completions-clean-rebuild.md). Each
plant is one exact source edit that matched once. It ran `python3
DynaDocs.Tests/coverage/run_tests.py -- --filter <the tests named>` under the gate lock and the 8G
cap, and was restored by its bytes. Round 1 ran all 103 on `4a4918509`. Round 2 reran 18 after
five plants failed to build and the I03 row was tightened. Round 3 reran 12 once the K03 and K08
rows were tightened, on the tree committed as `7f89e839a`. Round 4 planted the guarded-set row
ported after the base merge (M14-M16) on `e3457a792`. The first tries at M14 and M15 planted a
`Severity` field the mode-set path never reads; they stayed green and were replaced by the gate
and the retry key. The table shows each plant's last run. Logs are under `/tmp/dyd3324/logs/` on
the writer's host. Test names drop the `DynaDocs.Tests.Machine.` and `Clean.` prefixes.

102 of 106 plants turn their tests red. The four that stay green:

- **C09, C10:** the zsh and PowerShell scripts' word positions. No zsh or pwsh is installed on this
  host, and installing one needs approval, so only bash runs its script. The zsh and PowerShell
  rows read the registration and the completion call. See Open in the rebuild record.
- **B03:** `git branch -d` removed. The verified `update-ref` that follows deletes the same branch,
  so no input can tell the two routes apart; B04 shows the `update-ref` route is held.
- **B12:** the scratch merge's `XDG_CONFIG_HOME` removed. Its `GIT_CONFIG_GLOBAL` already replaces
  the XDG git config. The XDG attributes file could only name a builtin driver, which reports a
  conflict instead of hiding a change. So the variable is defence in depth with no input that
  reaches it. B11 shows the inherited-variable route is held.

Rows the red check found green, then tightened: I03 (one install, not two, since the second
repaired the first), K03 (the main-checkout row ran from a worktree inside main), K04 (the current
directory's worktree is also the current top), K08 (the busy process was git, which moves its own
working directory to the worktree's top). The deleted-branch reason, the stand-in row with
`origin/main` present, and the init-versus-join install path were tightened before round 1.

| Plant | Planted in | Tests selected | Result | First failure |
|---|---|---|---|---|
| M01-default-on | `ModeState.cs` | ModeTests.Show_ | RED 1 of 1 red | Assert.Equal() Failure: Strings differ ↓ |
| M02-store-name | `ModeState.cs` | ModeTests.Set_IsReadBack | RED 2 of 2 red | System.IO.FileNotFoundException : Could  |
| M03-store-per-project | `ModeState.cs` | ModeTests.Set_IsReadBack | RED 2 of 2 red | System.IO.DirectoryNotFoundException : C |
| M04-set-prints-nothing | `ModeCommand.cs` | ModeTests.Set_IsReadBack | RED 2 of 2 red | Assert.Equal() Failure: Values differ Ex |
| M05-unknown-flag-exit1 | `ModeCommand.cs` | ModeTests.Set_AnUnknown | RED 3 of 6 red | Assert.Equal() Failure: Values differ Ex |
| M06-value-any-case | `ModeCommand.cs` | ModeTests.Set_AnUnknown | RED 1 of 6 red | Assert.Equal() Failure: Values differ Ex |
| M07-flag-any-case | `ModeState.cs` | ModeTests.Set_AnUnknown | RED 1 of 6 red | Assert.Equal() Failure: Values differ Ex |
| M08-refusal-writes | `ModeCommand.cs` | ModeTests.Set_AnUnknown | RED 2 of 6 red | Assert.Equal() Failure: Collections diff |
| M09-catch-no-ioexception | `ModeCommand.cs` | ModeTests.Set_TheStoreRefuses | RED 2 of 3 red | Assert.Equal() Failure: Values differ Ex |
| M10-catch-no-unauthorized | `ModeCommand.cs` | ModeTests.Set_TheStoreRefuses | RED 1 of 3 red | Assert.Equal() Failure: Values differ Ex |
| M11-error-no-path | `ModeCommand.cs` | ModeTests.Set_TheStoreRefuses | RED 1 of 3 red | Assert.Contains() Failure: Sub-string no |
| M12-error-no-cause | `ModeCommand.cs` | ModeTests.Set_TheStoreRefuses | RED 3 of 3 red | Assert.Contains() Failure: Sub-string no |
| M13-failure-prints-flags | `ModeCommand.cs` | ModeTests.Set_TheStoreRefuses | RED 3 of 3 red | Assert.Equal() Failure: Strings differ E |
| M14-no-reminder | `GuardCommand.cs` | ModeTests.AGuardedModeSet | RED 2 of 2 red | Assert.Contains() Failure: Sub-string no |
| M15-retry-blocked | `GuardCommand.cs` | ModeTests.AGuardedModeSet | RED 2 of 2 red | Assert.Equal() Failure: Values differ Ex |
| M16-guard-sets-mode | `GuardCommand.ModeSet.cs` | ModeTests.AGuardedModeSet | RED 1 of 2 red | Assert.Equal() Failure: Collections diff |
| C01-bash-registers-other | `CompletionsCommand.cs` | CompletionsTests.Completions_EachShell, CompletionsTests.BashScript | RED 1 of 9 red | Assert.Contains() Failure: Item not foun |
| C02-zsh-registers-other | `CompletionsCommand.cs` | CompletionsTests.Completions_EachShell | RED 1 of 3 red | Assert.Contains() Failure: Item not foun |
| C03-pwsh-registers-other | `CompletionsCommand.cs` | CompletionsTests.Completions_EachShell | RED 1 of 3 red | Assert.Contains() Failure: Item not foun |
| C04-bash-calls-complete | `CompletionsCommand.cs` | CompletionsTests.Completions_EachShell, CompletionsTests.BashScript | RED 7 of 9 red | Assert.Contains() Failure: Sub-string no |
| C05-zsh-calls-complete | `CompletionsCommand.cs` | CompletionsTests.Completions_EachShell | RED 1 of 3 red | Assert.Contains() Failure: Sub-string no |
| C06-pwsh-calls-complete | `CompletionsCommand.cs` | CompletionsTests.Completions_EachShell | RED 1 of 3 red | Assert.Contains() Failure: Sub-string no |
| C07-bash-position | `CompletionsCommand.cs` | CompletionsTests.BashScript | RED 6 of 6 red | bash exited 1: Stack Trace: |
| C08-bash-no-filter | `CompletionsCommand.cs` | CompletionsTests.BashScript | RED 5 of 6 red | Assert.Equal() Failure: Collections diff |
| C09-zsh-position | `CompletionsCommand.cs` | CompletionsTests | GREEN 0 of 11 red |  |
| C10-pwsh-position | `CompletionsCommand.cs` | CompletionsTests | GREEN 0 of 11 red |  |
| C11-unknown-shell-exit0 | `CompletionsCommand.cs` | CompletionsTests.Completions_AnUnsupported | RED 1 of 1 red | Assert.Equal() Failure: Values differ Ex |
| C12-no-clean | `CompletionProvider.cs` | CompletionsTests.CompletionCommand_Offers | RED 1 of 1 red | Assert.All() Failure: 1 out of 12 items  |
| C13-init-no-codex | `CompletionProvider.cs` | CompletionsTests.BashScript | RED 1 of 6 red | Assert.Equal() Failure: Collections diff |
| C14-completions-no-zsh | `CompletionProvider.cs` | CompletionsTests.BashScript | RED 1 of 6 red | bash exited 1: Stack Trace: |
| C15-subcommands-at-3 | `CompletionProvider.cs` | CompletionsTests.BashScript | RED 5 of 6 red | bash exited 1: Stack Trace: |
| C16-top-level-at-0 | `CompletionProvider.cs` | CompletionsTests.BashScript | RED 1 of 6 red | bash exited 1: Stack Trace: |
| I01-bash-line | `ShellCompletionInstaller.cs` | CompletionProfileTests.InitAndJoin | RED 2 of 4 red | Assert.Equal() Failure: Collections diff |
| I02-zsh-line | `ShellCompletionInstaller.cs` | CompletionProfileTests.InitAndJoin | RED 2 of 4 red | Assert.Equal() Failure: Collections diff |
| I03-pwsh-line | `ShellCompletionInstaller.cs` | CompletionProfileTests.PowerShellProfile_GetsTheLine | RED 4 of 4 red | Assert.Equal() Failure: Collections diff |
| I04-bash-always-profile | `ShellCompletionInstaller.cs` | CompletionProfileTests.InitAndJoin | RED 1 of 4 red | Assert.Equal() Failure: Collections diff |
| I05-bash-never-profile | `ShellCompletionInstaller.cs` | CompletionProfileTests.InitAndJoin | RED 1 of 4 red | System.IO.FileNotFoundException : Could  |
| I06-zsh-undetected | `ShellCompletionInstaller.cs` | CompletionProfileTests.InitAndJoin | RED 2 of 4 red | System.IO.FileNotFoundException : Could  |
| I07-posix-twice | `ShellCompletionInstaller.cs` | CompletionProfileTests.InitAndJoin | RED 4 of 4 red | Assert.Equal() Failure: Collections diff |
| I08-pwsh-twice | `ShellCompletionInstaller.cs` | CompletionProfileTests.PowerShellProfile_GetsTheLine | RED 4 of 4 red | Assert.Equal() Failure: Collections diff |
| I09-pwsh-utf8 | `ShellCompletionInstaller.cs` | CompletionProfileTests.PowerShellProfile_GetsTheLine | RED 2 of 4 red | Assert.Equal() Failure: Collections diff |
| I10-no-repair | `ShellCompletionInstaller.cs` | CompletionProfileTests.PowerShellProfile_TheOldLine | RED 2 of 2 red | Assert.Equal() Failure: Collections diff |
| I11-loose-repair | `ShellCompletionInstaller.cs` | CompletionProfileTests.PowerShellProfile_ABlock | RED 1 of 3 red | Assert.Equal() Failure: Collections diff |
| I12-no-shell-writes | `ShellCompletionInstaller.cs` | CompletionProfileTests.Init_WithNoShell | RED 3 of 3 red | Assert.Empty() Failure: Collection was n |
| I13-join-no-install | `InitCommand.cs` | CompletionProfileTests.InitAndJoin | RED 2 of 4 red | System.IO.FileNotFoundException : Could  |
| I14-init-no-install | `InitCommand.cs` | CompletionProfileTests.InitAndJoin | RED 2 of 4 red | System.IO.FileNotFoundException : Could  |
| K01-usage-none | `WorktreeCleaner.cs` | CleanTargetTests.NoTargetOrBoth | RED 2 of 3 red | Assert.Equal() Failure: Values differ Ex |
| K02-usage-both | `WorktreeCleaner.cs` | CleanTargetTests.NoTargetOrBoth | RED 1 of 3 red | Assert.Equal() Failure: Values differ Ex |
| K03-main-removed | `WorktreeCleaner.cs` | CleanTargetTests.AWorktreeItNeverTouches, CleanTargetTests.All_ | RED 1 of 8 red | Assert.Equal() Failure: Values differ Ex |
| K04-current-dir | `WorktreeCleaner.cs` | CleanTargetTests.AWorktreeItNeverTouches | RED 1 of 7 red | System.IO.DirectoryNotFoundException : C |
| K05-t3-root | `WorktreeCleaner.cs` | CleanTargetTests.AWorktreeItNeverTouches, CleanTargetTests.All_ | RED 2 of 8 red | Assert.Equal() Failure: Values differ Ex |
| K06-locked | `WorktreeCleaner.cs` | CleanTargetTests.AWorktreeItNeverTouches, CleanTargetTests.All_ | RED 2 of 8 red | Assert.Equal() Failure: Values differ Ex |
| K07-busy-unchecked | `WorktreeCleaner.cs` | CleanTargetTests.AWorktreeItNeverTouches | RED 1 of 7 red | Assert.Equal() Failure: Values differ Ex |
| K08-proc-scan-blind | `WorktreeProcessProbe.cs` | CleanTargetTests.AWorktreeItNeverTouches | RED 1 of 7 red | Assert.Equal() Failure: Values differ Ex |
| K09-head-config-unread | `ArchivePlan.cs` | CleanTargetTests.AWorktreeItNeverTouches, CleanArchiveTests.EvidenceUnderEveryDydoRoot | RED 1 of 10 red | Assert.Equal() Failure: Values differ Ex |
| K10-tree-config-unread | `ArchivePlan.cs` | CleanTargetTests.AWorktreeItNeverTouches, CleanTargetTests.ADryRun_Skips, CleanArchiveTests.EvidenceUnderEveryDydoRoot | RED 3 of 11 red | Assert.Equal() Failure: Values differ Ex |
| K11-named-skip-exit0 | `WorktreeCleaner.cs` | CleanTargetTests.AWorktreeItNeverTouches, CleanTargetTests.AnUnknown | RED 8 of 8 red | Assert.Equal() Failure: Values differ Ex |
| K12-all-skip-exit2 | `WorktreeCleaner.cs` | CleanTargetTests.All_ | RED 1 of 1 red | Assert.Equal() Failure: Values differ Ex |
| K13-no-branch-names | `WorktreeCleaner.cs` | CleanTargetTests.ANamedWorktree | RED 1 of 3 red | Assert.Equal() Failure: Values differ Ex |
| K14-relative-path | `WorktreeCleaner.cs` | CleanTargetTests.ANamedWorktree | RED 1 of 3 red | Assert.Equal() Failure: Values differ Ex |
| K15-skip-deletes-branch | `WorktreeCleaner.cs` | CleanTargetTests.AWorktreeItNeverTouches, CleanArchiveTests.AnArchiveThatCannot | RED 8 of 8 red | Assert.EndsWith() Failure: String end do |
| B01-no-ancestor-check | `MergedBranchJudge.cs` | CleanBranchTests.ABranchOriginHolds | RED 2 of 6 red | Assert.Contains() Failure: Sub-string no |
| B02-no-squash-check | `MergedBranchJudge.cs` | CleanBranchTests.ABranchOriginHolds, CleanBranchTests.ASquashMerged, CleanBranchTests.ADryRun_ | RED 6 of 8 red | Assert.False() Failure Expected: False |
| B03-no-branch-d | `WorktreeCleaner.cs` | CleanBranchTests, CleanTargetTests | GREEN 0 of 44 red |  |
| B04-no-update-ref | `WorktreeCleaner.cs` | CleanBranchTests.ABranchOriginHolds, CleanTargetTests.ANamedWorktree | RED 8 of 9 red | Assert.StartsWith() Failure: String star |
| B05-update-ref-unverified | `WorktreeCleaner.cs` | CleanBranchTests.ABranchThatMoves | RED 1 of 1 red | Assert.Contains() Failure: Sub-string no |
| B06-no-fetch | `MergedBranchJudge.cs` | CleanBranchTests.ABranchOriginLacks, CleanBranchTests.ADryRun_ | RED 2 of 9 red | Assert.Contains() Failure: Sub-string no |
| B07-stale-origin-head | `MergedBranchJudge.cs` | CleanBranchTests.ABranchOriginLacks | RED 1 of 8 red | Assert.Contains() Failure: Sub-string no |
| B08-no-local-head | `MergedBranchJudge.cs` | CleanBranchTests.WhenOriginCannotAnswer | RED 1 of 3 red | Assert.Contains() Failure: Sub-string no |
| B09-stand-in-order | `MergedBranchJudge.cs` | CleanBranchTests.WhenOriginCannotAnswer | RED 1 of 3 red | Assert.Contains() Failure: Sub-string no |
| B10-no-origin-remote | `MergedBranchJudge.cs` | CleanBranchTests.ABranchOriginLacks | RED 1 of 8 red | Assert.Contains() Failure: Sub-string no |
| B11-scratch-inherits-git-vars | `GitRunner.cs` | CleanBranchTests.AKeepMine | RED 4 of 8 red | Assert.Contains() Failure: Sub-string no |
| B12-scratch-global | `MergedBranchJudge.cs` | CleanBranchTests.AKeepMine | GREEN 0 of 8 red |  |
| B13-merge-in-repository | `MergedBranchJudge.cs` | CleanBranchTests.AKeepMine, CleanBranchTests.ADryRun_ | RED 8 of 9 red | Assert.Contains() Failure: Sub-string no |
| B14-sha1-only | `MergedBranchJudge.cs` | CleanBranchTests.ASquashMerged | RED 1 of 1 red | Assert.False() Failure Expected: False |
| B15-alternates-in-env | `MergedBranchJudge.cs` | CleanBranchTests.ABranchOriginHolds | RED 1 of 6 red | Assert.Contains() Failure: Sub-string no |
| B16-no-optional-locks-off | `GitRunner.cs` | CleanSubmoduleTests.ADryRun_ | RED 1 of 1 red | Assert.Equal() Failure: Collections diff |
| A01-patch-unstaged-only | `CleanArchive.cs` | CleanArchiveTests.UncommittedWork | RED 1 of 1 red | Assert.Equal() Failure: Collections diff |
| A02-untracked-not-copied | `CleanArchive.cs` | CleanArchiveTests.UncommittedWork | RED 1 of 1 red | System.IO.DirectoryNotFoundException : C |
| A03-evidence-not-copied | `CleanArchive.cs` | CleanArchiveTests.UncommittedWork, CleanArchiveTests.EvidenceUnderEveryDydoRoot | RED 4 of 4 red | System.IO.DirectoryNotFoundException : C |
| A04-default-root-dropped | `ArchivePlan.cs` | CleanArchiveTests.EvidenceUnderEveryDydoRoot, CleanArchiveTests.UncommittedWork | RED 1 of 4 red | Assert.Equal() Failure: Collections diff |
| A05-build-output-case | `ArchivePlan.cs` | CleanArchiveTests.EvidenceUnderEveryDydoRoot | RED 3 of 3 red | Assert.Equal() Failure: Collections diff |
| A06-build-output-kept | `ArchivePlan.cs` | CleanArchiveTests.EvidenceUnderEveryDydoRoot | RED 3 of 3 red | Assert.Equal() Failure: Collections diff |
| A07-manifest-head | `CleanArchive.cs` | CleanArchiveTests.UncommittedWork | RED 1 of 1 red | Assert.Equal() Failure: Values differ Ex |
| A08-manifest-link-target | `CleanArchive.cs` | CleanArchiveTests.UncommittedWork, CleanArchiveTests.LinksInTheTree | RED 2 of 2 red | Assert.Equal() Failure: Collections diff |
| A09-warning-drops-untracked | `WorktreeCleaner.cs` | CleanArchiveTests.UncommittedWork | RED 1 of 1 red | Assert.Contains() Failure: Sub-string no |
| A10-failed-archive-removes | `WorktreeCleaner.cs` | CleanArchiveTests.AnArchiveThatCannot | RED 1 of 1 red | System.IO.DirectoryNotFoundException : C |
| A11-linked-archive-followed | `CleanArchive.cs` | CleanArchiveTests.AnArchiveFolderThatIsALink | RED 2 of 2 red | Assert.Equal() Failure: Values differ Ex |
| A12-entry-line-plain | `WorktreeCleaner.cs` | CleanArchiveTests.UncommittedWork, CleanRetentionTests.ADryRun_Says | RED 2 of 2 red | Assert.StartsWith() Failure: String star |
| R01-retention-100 | `CleanArchive.cs` | CleanRetentionTests.ARun_PrunesEntriesOlder | RED 1 of 4 red | Assert.Equal() Failure: Values differ Ex |
| R02-retention-80 | `CleanArchive.cs` | CleanRetentionTests.ARun_PrunesEntriesOlder | RED 1 of 4 red | Assert.Equal() Failure: Values differ Ex |
| R03-cap-doubled | `CleanArchive.cs` | CleanRetentionTests.ARun_PrunesTheOldest | RED 1 of 1 red | Assert.Equal() Failure: Collections diff |
| R04-same-run-pruned | `CleanArchive.cs` | CleanRetentionTests.TheEntryARunWrites | RED 1 of 1 red | Assert.Single() Failure: The collection  |
| R05-dry-run-prunes | `CleanArchive.cs` | CleanRetentionTests.ADryRunOrAListing, CleanRetentionTests.ADryRun_Says | RED 2 of 3 red | Assert.Equal() Failure: Collections diff |
| R06-listing-prunes | `CleanCommand.cs` | CleanRetentionTests.ADryRunOrAListing | RED 1 of 2 red | Assert.Equal() Failure: Collections diff |
| R07-cap-zero-ok | `WorktreeCleaner.cs` | CleanRetentionTests.ACapThatIs | RED 1 of 4 red | Assert.Equal() Failure: Values differ Ex |
| R08-cap-negative-ok | `WorktreeCleaner.cs` | CleanRetentionTests.ACapThatIs | RED 1 of 4 red | Assert.Equal() Failure: Values differ Ex |
| R09-cap-parse-error-default | `WorktreeCleaner.cs` | CleanRetentionTests.ACapThatIs | RED 2 of 4 red | Assert.Equal() Failure: Values differ Ex |
| R10-dry-run-removes | `WorktreeCleaner.cs` | CleanRetentionTests.ADryRun_Says, CleanBranchTests.ADryRun_ | RED 2 of 2 red | Assert.StartsWith() Failure: String star |
| R11-dry-run-busy-check | `WorktreeCleaner.cs` | CleanRetentionTests.ADryRun_RunsNoBusy | RED 1 of 1 red | Assert.Equal() Failure: Values differ Ex |
| R12-stranded-unlocked | `WorktreeCleaner.cs` | CleanRetentionTests.ABusyProbe | RED 1 of 1 red | Assert.Contains() Failure: Sub-string no |
| R13-stranded-stops-run | `WorktreeCleaner.cs` | CleanRetentionTests.ABusyProbe | RED 1 of 1 red | Assert.Contains() Failure: Sub-string no |
| S01-untracked-ignored | `SubmoduleWork.cs` | CleanSubmoduleTests.ASubmoduleHoldingWork | RED 1 of 7 red | Assert.Equal() Failure: Values differ Ex |
| S02-head-only | `SubmoduleWork.cs` | CleanSubmoduleTests.ASubmoduleHoldingWork | RED 3 of 7 red | Assert.Equal() Failure: Values differ Ex |
| S03-unpushed-ignored | `SubmoduleWork.cs` | CleanSubmoduleTests.ASubmoduleHoldingWork | RED 4 of 7 red | Assert.Equal() Failure: Values differ Ex |
| S04-no-submodule-check | `WorktreeCleaner.cs` | CleanSubmoduleTests.ASubmoduleHoldingWork | RED 7 of 7 red | Assert.Equal() Failure: Values differ Ex |

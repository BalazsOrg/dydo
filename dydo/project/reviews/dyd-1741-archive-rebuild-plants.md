---
area: project
type: reference
---

# DYD-3322 - Archive rebuild, red-check plants

The plant table of [the archive rebuild record](./dyd-1741-archive-rebuild.md), kept apart for size.

## Part 1 (DYD-3372)

Every row comes from one fresh run of the driver, which is kept out of the repo, on the working tree
committed as `df68fea3c`. Each plant is one or more exact source edits. The driver:

- checks each anchor occurs exactly once;
- applies the edits;
- runs the named tests through `run_tests.py` under the gate lock and the 8G cap;
- keeps the raw log in `/tmp/dyd3322-redcheck/r1/<plant>.log`;
- restores the bytes and asserts their hash.

The result is failed/total of the selected rows. RED means at least one row failed on a test
assertion and the build succeeded. No plant failed to build. After the run, `git status` showed
only this record's files.

P plants break the command, G plants break the guard, and F plants break the base. A fixture plant
puts back the leak or the fallback its row exists to stop.

| Plant | Planted in | Tests | Result | First failure |
|---|---|---|---|---|
| P01-branch-loses-dry-run | ArchiveCommand.cs | Help_NamesEveryFormAndOption_AndChangesNothing | RED 2/5 | Assert.Matches() Failure: Pattern not found in value |
| P02-restore-loses-path | ArchiveCommand.cs | Help_NamesEveryFormAndOption_AndChangesNothing | RED 1/5 | Assert.Matches() Failure: Pattern not found in value |
| P03-list-not-a-subcommand | ArchiveCommand.cs | Help_…, List_WithNoArchives_SucceedsAndCreatesNothing | RED 2/6 | Expected success but got exit code 1. |
| P04-archive-alone-succeeds | ArchiveCommand.cs | UsageErrors_ExitOneAndChangeNothing | RED 1/8 | Assert.Equal() Failure: Values differ |
| P05-unknown-option-accepted | ArchiveCommand.cs | UsageErrors_ExitOneAndChangeNothing | RED 1/8 | Assert.Equal() Failure: Values differ |
| P06-tool-error-exits-1 | SafeDeleteService.cs | ToolErrors_ExitTwoAndChangeNothing, AmbiguousRemote_… | RED 8/8 | unknown archive id: exit 1 |
| P07-restore-branch-name-unchecked | SafeDeleteService.cs | ToolErrors_ExitTwoAndChangeNothing | RED 1/7 | Assert.Equal() Failure: Strings differ |
| P08-restore-id-traversal-all-layers | SafeDeletePaths.cs, SafeDeleteStore.cs | ToolErrors_ExitTwoAndChangeNothing | GREEN 0/7 | survived; see below |
| P09-ambiguous-takes-the-first | SafeDeleteRepository.cs | AmbiguousRemote_AsksForRemote_AndTheNamedRemoteIsUsed | RED 1/1 | Assert.Contains() Failure: Sub-string not found |
| P10-named-remote-ignored | SafeDeleteRepository.cs | AmbiguousRemote_AsksForRemote_AndTheNamedRemoteIsUsed | RED 1/1 | Expected success but got exit code 2. |
| P11-dry-run-archives-and-deletes | SafeDeleteService.cs | DryRun_PrintsIntentAndEstimates_AndChangesNothing, DryRun_WithARemoteAheadOfTheCheckout_FetchesNothing | RED 3/3 | Expected success but got exit code 2. |
| P12-dry-run-fetches-objects | SafeDeleteService.cs | DryRun_WithARemoteAheadOfTheCheckout_FetchesNothing | RED 1/1 | Assert.Contains() Failure: Sub-string not found |
| P13-dry-run-calls-missing-objects-known | SafeDeleteService.cs | DryRun_WithARemoteAheadOfTheCheckout_FetchesNothing | RED 1/1 | Assert.Contains() Failure: Sub-string not found |
| P14-archive-deletes-nothing | SafeDeleteService.cs | ArchiveListRestore_ExitZero_AndTheIdentityLeadsBack | RED 2/2 | Assert.Null() Failure: Value is not null |
| P15-list-omits-entries | SafeDeleteService.cs | ArchiveListRestore_ExitZero_AndTheIdentityLeadsBack | RED 2/2 | Assert.Contains() Failure: Sub-string not found |
| P16-restore-skips-the-branch | SafeDeleteService.cs | ArchiveListRestore_ExitZero_AndTheIdentityLeadsBack | RED 2/2 | Expected success but got exit code 2. |
| P17-list-creates-the-root | SafeDeleteService.cs | List_WithNoArchives_SucceedsAndCreatesNothing | RED 1/1 | Assert.Equal() Failure: Strings differ |
| G01-branch-D-unseen | BashCommandAnalyzer.cs | RawDeletion_IsRefusedWithAnArchiveHint | RED 27/171 | codex-exec: dydo archive list && git branch -D topic was allowed |
| G02-delete-with-force-unseen | BashCommandAnalyzer.cs | RawDeletion_IsRefusedWithAnArchiveHint | RED 28/171 | codex-argv: git branch -d -f topic was allowed |
| G03-flag-clusters-unread | BashCommandAnalyzer.cs | RawDeletion_IsRefusedWithAnArchiveHint | RED 7/171 | claude-bash: git branch -df topic was allowed |
| G04-update-ref-unseen | BashCommandAnalyzer.cs | RawDeletion_IsRefusedWithAnArchiveHint | RED 14/171 | claude-bash: git --git-dir repo update-ref -d refs/heads/topic was allowed |
| G05a-push-arm-off | BashCommandAnalyzer.cs | RawDeletion_IsRefusedWithAnArchiveHint | RED 41/171 | Assert.Contains() Failure: Sub-string not found |
| G05b-push-arm-and-push-regex-off | BashCommandAnalyzer.cs | RawDeletion_IsRefusedWithAnArchiveHint | RED 68/171 | codex-exec: echo done \| git push origin --delete topic was allowed |
| G06a-worktree-arm-off | BashCommandAnalyzer.cs | RawDeletion_IsRefusedWithAnArchiveHint | RED 20/171 | codex-exec: dydo archive list \|\| git worktree remove tree was allowed |
| G06b-worktree-arm-and-forced-regex-off | BashCommandAnalyzer.cs | RawDeletion_IsRefusedWithAnArchiveHint | RED 34/171 | codex-exec: dydo archive list \|\| git worktree remove tree was allowed |
| G07-global-option-values-read-as-verbs | BashCommandAnalyzer.cs | RawDeletion_IsRefusedWithAnArchiveHint | RED 21/171 | claude-bash: git --git-dir repo update-ref -d refs/heads/topic was allowed |
| G08-absolute-path-not-git | BashCommandAnalyzer.cs | RawDeletion_IsRefusedWithAnArchiveHint | RED 7/171 | codex-shell: /usr/bin/git --git-dir=repo push origin +:refs/heads/topic was allowed |
| G09-first-command-only | BashCommandAnalyzer.cs | RawDeletion_IsRefusedWithAnArchiveHint | RED 18/171 | codex-exec: dydo archive list && git branch -D topic was allowed |
| G10-worker-may-not-archive | GuardCommand.WorkerLane.cs | ArchiveCommands_Pass | RED 14/49 | claude-bash-worker: dydo archive worktree ../tree --dry-run was refused |
| G11-nonforced-delete-refused | BashCommandAnalyzer.cs | NonforcedDelete_AndTheSameVerbsWithoutDeletion_Pass | RED 21/56 | codex-exec: git -C repo branch -d topic was refused |
| G12-every-push-refused | BashCommandAnalyzer.cs | NonforcedDelete_AndTheSameVerbsWithoutDeletion_Pass | RED 14/56 | codex-exec-worker: git push origin HEAD:refs/heads/topic was refused |
| G13-every-worktree-call-refused | BashCommandAnalyzer.cs | NonforcedDelete_AndTheSameVerbsWithoutDeletion_Pass | RED 14/56 | claude-powershell: git worktree list was refused |
| G14-update-ref-refused-without-d | BashCommandAnalyzer.cs | NonforcedDelete_AndTheSameVerbsWithoutDeletion_Pass | RED 7/56 | codex-exec-worker: git update-ref refs/heads/topic HEAD was refused |
| G15-deletion-hint-dropped | BashCommandAnalyzer.cs | RawDeletion_IsRefusedWithAnArchiveHint | RED 112/171 | Assert.Contains() Failure: Sub-string not found |
| G16-worktree-hint-dropped | BashCommandAnalyzer.cs | RawDeletion_IsRefusedWithAnArchiveHint | RED 14/171 | Assert.Contains() Failure: Sub-string not found |
| G17-codex-exec-unread | GuardCommand.cs | RawDeletion_IsRefusedWithAnArchiveHint | RED 50/171 | codex-exec: dydo archive list && git branch -D topic was allowed |
| G18-codex-local-shell-unread | GuardCommand.cs | RawDeletion_IsRefusedWithAnArchiveHint | RED 21/171 | codex-argv: git branch -d -f topic was allowed |
| G19-codex-shell-command-unread | GuardCommand.cs | RawDeletion_IsRefusedWithAnArchiveHint | RED 25/171 | codex-shell: dydo archive list && git branch -D topic was allowed |
| G20-powershell-unread | GuardCommand.cs | RawDeletion_IsRefusedWithAnArchiveHint | RED 25/171 | claude-powershell: echo done \| git push origin --delete topic was allowed |
| F01-bash-env-kept | ArchiveHost.cs | HostVariable_IsCleared | RED 1/24 | BASH_ENV is left as the host set it |
| F02-https-proxy-kept | ArchiveHost.cs | HostVariable_IsCleared | RED 1/24 | HTTPS_PROXY is left as the host set it |
| F03-xdg-data-home-kept | ArchiveHost.cs | HostVariable_IsCleared | RED 1/24 | XDG_DATA_HOME is left as the host set it |
| F04-gh-token-kept | ArchiveHost.cs | HostVariable_IsCleared | RED 1/24 | GH_TOKEN is left as the host set it |
| F05-t3-home-kept | ArchiveHost.cs | HostVariable_IsCleared | RED 1/24 | T3CODE_HOME is left as the host set it |
| F06-host-path-appended | ArchiveHost.cs | FakeGh_AnswersByRequestAndPage_AndIsTheOnlyGh, GitHubRemote_IsServedFromTheCase | RED 2/2 | Assert.Equal() Failure: Strings differ |
| F07-separator-folder-accepted | ArchiveHost.cs | UnusableFixtureFolder_IsRefusedBeforeAllocating | RED 1/2 | Assert.Throws() Failure: No exception was thrown |
| F08-t3-folder-accepted | ArchiveHost.cs | UnusableFixtureFolder_IsRefusedBeforeAllocating | RED 1/2 | Assert.Throws() Failure: No exception was thrown |
| F09-remote-without-fake-ssh | ArchiveCaseBase.cs | GitHubRemote_IsServedFromTheCase, DryRun_WithARemoteAheadOfTheCheckout_FetchesNothing | RED 2/2 | git push -q origin main failed |
| F10-user-git-config-unwritten | ArchiveHost.cs | Git_ReadsTheScratchConfig | RED 1/1 | git config --global --get init.defaultBranch failed |
| F11-fake-gh-ignores-the-page | FakeGitHub.cs | FakeGh_AnswersByRequestAndPage_AndIsTheOnlyGh | RED 1/1 | Assert.Equal() Failure: Values differ |

### Notes

- **P08 survived, and the promise held.** The plant drops three layers at once: the `..` check in
  `SafeDeletePaths.Child`, the separator check in `SafeDeleteStore.Load`, and the manifest's id
  match. The row still saw exit 2 and an unchanged repository. Restore names each recovery ref
  `refs/dydo-restored/<id>/<tip>` from the id it was given. With `../` in the id, git refuses the
  ref name, and the run stops before any ref is written. No input reaches past four checks, so the
  behaviour holds and there is no row to add. Part 3 owns traversal (B37) and may plant further.
- **Masked paths are planted together.** Two rules refuse a deletion push: the push arm of
  `DestructiveGitCall` and the force-push regex. G05a drops the arm alone. It reddened
  `+:refs/heads/topic`, which the regex misses, and the `--prune` and `--mirror` rows. Those two
  then met the merge-route rule ("This git push updates master…"), which refuses them without the
  archive hint. G05b drops both rules. Forced worktree removal has the same pair (G06a, G06b).
- **Each lane is its own path.** G17–G20 each drop one shell tool name from the guard's list, and
  each reddens its own lane's rows.
- **F09 cannot reach the network.** Without the fake ssh, git looks for `ssh` on the case's PATH,
  finds none, and the push fails at setup.

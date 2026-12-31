---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4015 - dydo archive never waits long for a remote, and guesses no default branch

## Summary

A remote that never answered held `dydo archive clean` for over two minutes for each worktree, and ssh could ask for a passphrase in the middle of a run.

- A question to a remote now ends after 30 seconds and a fetch after 10 minutes. What could not be checked stays, and its line says why.
- OpenSSH runs with `BatchMode=yes`, added to your own ssh command, so it asks nothing. A refusal now carries what git or ssh said.
- While a remote does not answer, every branch is protected when its default branch was never known here, as after `git fetch upstream other` (DYD-4044).
  With origin away, `archive clean --dry-run` no longer takes `origin/main` or `origin/master` for its default.
- When `archive clean` keeps a branch because of origin's fetch setting, as since [DYD-4658](./dyd-4658-stale-default.md), its line now says what to do next: delete the branch
  yourself once origin has its commits (DYD-4092).

## Upgrade steps

1. Over SSH, `dydo archive`, and `dydo clean`, its former name, now run OpenSSH with `BatchMode=yes`, so ssh asks
   nothing: no key passphrase, no password and no question about an unknown host key. Before you run them, load a key
   that has a passphrase into an ssh agent, use a key where you logged in with a password, and connect to a new host
   once by hand.

## Files Changed

- `Services/RemoteGit.cs`, `Services/GitRunner.cs`, `Services/GitResult.cs`, `Services/MergedBranchJudge.cs`, `Services/InnerRepository.cs`, `Services/SafeDeleteRepository.cs`,
  `Services/SafeDeleteService.cs`, `Services/SafeDeleteService.Restore.cs`
- `DynaDocs.Tests/Integration/Archive/ArchiveSilentRemoteTests.cs`, and `CleanBranchTests.cs`, `CleanDefaultBranchTests.cs` and `CleanFetchTests.cs` under `DynaDocs.Tests/Machine/Clean/`
- `dydo/reference/dydo-commands-archive-clean.md`, `dydo/reference/dydo-commands-worktrees.md` and their `Scaffold/` copies

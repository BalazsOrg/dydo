---
area: project
type: changelog
date: 2026-12-25
---

# DYD-3840 - `dydo merge` sees every FAIL, and tells its own trouble from a conflict

## Summary

`dydo merge` refuses four things it used to merge:

- **A FAIL, read coarsely.** A line that opens with `FAIL` or `Verdict: FAIL`, behind any markup, rejects every commit it
  names, on the Review ticket and in each `## Independent review` section of the PR body. A Review comment whose first line
  holds the word FAIL, as in `Round 6: FAIL`, rejects every commit it names outside its PASS lines. A FAIL on the Review for a
  sync after the PASS refuses too. This can refuse too much: `FAIL on <old>, fixed in <new>` rejects both commits, and so does
  a first line on the Review that only mentions a FAIL. A fresh Review and a body without that line are the way out. In the
  PR body a line that opens with other words, such as `Round 1: FAIL on <old>, fixed in <new>`, refuses nothing.
- **A PASS that contradicts itself with a capital.** A second commit or base in a field such as `Base` makes the PASS count for
  none, as a second lower-case one did.
- **A commit status in place of an app's check.** A check that classic branch protection ties to an app now counts only when
  that app ran it, as a ruleset's already did (DYD-4064). An app that answers with a commit status and no check run no
  longer meets it.
- **A commit a leftover `.git/info/grafts` hides.** Local grafts change no answer any more (DYD-3844).

Two errors now name the cause and the way out (DYD-3857): a git older than the step needs, 2.38 for the merge and 2.40 for
the check for reverted work, and a partial clone that lacks a file the merge needs. A branch tip from GitHub that is no full SHA is an error and never reaches git (DYD-3858).

[dydo merge](../../../../reference/dydo-commands-delivery.md#dydo-merge) has the rules.

## Files Changed

- `Services/Merge/`: `IndependentReview.cs`, `ReviewVerdict.cs`, `PullRequestMerge.cs`, `PullRequestMerge.Review.cs`,
  `CommitChecks.cs`, `GitCommitGraph.cs`
- `DynaDocs.Tests/Merge/`: `RejectionTests.cs`, `CheckoutGitTests.cs`, `ProtectionAppTests.cs`, `AncestorPassTests.cs`,
  `MergeTargetTests.cs`
- `dydo/reference/dydo-commands-delivery.md` with its `Scaffold/` copy, and this entry

---
area: project
type: changelog
date: 2026-12-25
---

# DYD-3840 - `dydo merge` sees every FAIL, and tells its own trouble from a conflict

## Summary

`dydo merge` refuses three things it used to merge:

- **A FAIL in any spelling.** A line that opens with `FAIL` and names the commit refuses, on the Review ticket and in the
  PR body: with a capital `Candidate`, in a list, a quote, bold or backticks, or written as `**FAIL, 1 blocker.** Candidate
  <SHA>`. So does a Review comment that opens with a FAIL and names the candidate further down, a FAIL on the Review for a
  sync after the PASS, and a FAIL in a second `## Independent review` section. A line that only mentions a FAIL, or tells of
  one an earlier commit got, refuses nothing. A PASS counts as before, except that a second commit or base in a field with
  a capital, such as `Base`, now makes it count for none, as a second lower-case one did.
- **A commit status in place of an app's check.** A check that classic branch protection ties to an app now counts only when
  that app ran it, as a ruleset's already did (DYD-4064). An app that answers with a commit status and no check run no
  longer meets it.
- **A commit a leftover `.git/info/grafts` hides.** Local grafts change no answer any more (DYD-3844).

Two errors now name the cause and the way out (DYD-3857): a git older than 2.38, and a partial clone that lacks a file the
merge needs. A branch tip from GitHub that is no full SHA is an error and never reaches git (DYD-3858).

[dydo merge](../../../../reference/dydo-commands-delivery.md#dydo-merge) has the rules.

## Files Changed

- `Services/Merge/`: `IndependentReview.cs`, `ReviewVerdict.cs`, `PullRequestMerge.cs`, `PullRequestMerge.Review.cs`,
  `CommitChecks.cs`, `GitCommitGraph.cs`
- `DynaDocs.Tests/Merge/`: `RejectionTests.cs`, `CheckoutGitTests.cs`, `ProtectionAppTests.cs`, `AncestorPassTests.cs`,
  `MergeTargetTests.cs`
- `dydo/reference/dydo-commands-delivery.md` with its `Scaffold/` copy, and this entry

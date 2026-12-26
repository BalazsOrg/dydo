---
area: project
type: changelog
date: 2026-12-26
---

# DYD-4791 - dydo merge takes half an answer of GitHub for none

## Summary

`gh` prints GitHub's status line before it reads the rest of the answer. When the connection dropped in between, `dydo merge`
saw a `200`, found nothing in the half that was left and went on. A failed check, a failed status or a rule on the default
branch could go unseen that way, and the merge went through. No such merge is known.

Now an answer counts only when it is whole: its JSON is complete and `gh` ended without an error. Anything less stops the
command with exit `2`, before it writes, and the line says what broke off. An unreadable default branch stays a refusal, exit
`1`.

A whole answer stops it too when it lacks what the merge decides on: a list, or fewer rows than GitHub counts; a rule's type;
whether branch protection asks for checks; the PR's `state`, `draft`, `merged` or branch; the commit a short SHA stands for;
how two commits relate. An empty list, a `204` and a plan without rulesets count as before.

When the answer to the merge itself is lost or cut off and the branch does not show what became of it, the line says that the
merge may have landed and to rerun. Before, it said that GitHub had refused, or even that nothing was merged when the branch
could not be read afterwards. A move GitHub did refuse keeps its reason.

GitHub answers a comparison of two commits with `404` when it does not know both or finds no history they share. That read as
"the target does not hold this head": before the merge it went on, and after a lost answer it said "nothing merged" about a
merge that may have landed. Now it is unknown. Before the merge it stops the command; after one it says so, and to rerun.

## Files Changed

- `Services/Merge/`: `GhApi.cs`, `GitHubReply.cs`, `GitHubJson.cs`, `CommitChecks.cs`, `MergeStop.cs`, `PullRequestMerge.cs`,
  `PullRequestMerge.Landing.cs`, `PullRequestMerge.Review.cs`
- `DynaDocs.Tests/Merge/`: `CutOffAnswerTests.cs`, `FakeGitHub.cs`, `MergeLandingTests.cs`, `MergeTwoParentTests.cs`,
  `MasterRefusalTests.cs`
- `dydo/reference/dydo-commands-delivery.md` with its `Scaffold/` copy, and this entry

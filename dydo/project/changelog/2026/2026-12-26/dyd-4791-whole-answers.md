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
`1`. A list that has to be there and is not stops it too. An empty list, a `204` and a plan without rulesets count as before.

When the answer to the merge itself is lost or cut off, the line says that the merge may have landed and to rerun. Before, it
said that GitHub had refused.

## Files Changed

- `Services/Merge/`: `GhApi.cs`, `GitHubReply.cs`, `GitHubJson.cs`, `CommitChecks.cs`, `MergeStop.cs`, `PullRequestMerge.cs`,
  `PullRequestMerge.Landing.cs`
- `DynaDocs.Tests/Merge/`: `CutOffAnswerTests.cs`, `FakeGitHub.cs`, `MergeLandingTests.cs`, `MergeTwoParentTests.cs`,
  `MasterRefusalTests.cs`
- `dydo/reference/dydo-commands-delivery.md` with its `Scaffold/` copy, and this entry

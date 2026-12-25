---
area: project
type: changelog
date: 2026-12-23
---

# DYD-2536 - A PR can open before its independent review

## Summary

`dydo pr-ready --opening --body <file>` accepts a PR body whose `## Independent review` section
still says `Pending independent review.`
([reference](../../../../reference/dydo-commands-pr-ready.md#dydo-pr-ready)). Before this, the check
refused every body without a reviewer's PASS, so a writer could not open the PR before its review.
Plain `--body` and `dydo merge` are unchanged and refuse a pending body. The check compares text and
refuses anything unusual, so a body that quotes a verdict line as an example must drop it to open.

## Files Changed

- `Commands/PrReadyCommand.cs`, `Commands/HelpCommand.cs` and `Services/Merge/IndependentReview.cs`
- `DynaDocs.Tests/Merge/PrOpeningTests.cs`
- `skills/engineering/pr/SKILL.md`, `README.md`, both copies of `dydo-commands-delivery.md` and this entry

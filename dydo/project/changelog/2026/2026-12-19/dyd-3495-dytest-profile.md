---
area: project
type: changelog
date: 2026-12-19
---

# DYD-3495 - dydo has a DYTEST profile

## Summary

dydo now has its own DYTEST profile
([DYD-3495](https://linear.app/bodnar-balazs/issue/DYD-3495)). Its first owned tests run and pass
through the pinned DYTEST `v0.2.0`.

- `dytest.profile.json` (`dytest.profile/v1`) holds the feature registry (`dydo`, `dydo.test`), one
  `dotnet-xunit` route over `DynaDocs.Tests`, and a gate block with the C# producer. It sets no
  gate thresholds; those belong to DYD-971.
- `DynaDocs.Tests/DytestTags.cs` is `dytest template xunit-tags` output, kept verbatim. Its one
  path is exempt from the one-type-per-file analyzers.
- `TestPassThroughProcessTests`, the `dydo test` feature's tests, are owned by `dydo.test`. Owning
  the rest of the suite is follow-up work. The Reqnroll scenarios belong to DYD-2386.
- DYTEST evidence lives under the git-ignored `.dytest/`.

## Proof

On Linux, with DYTEST `v0.2.0` in a worktree-local venv and a private `DYTEST_HOME`,
`dydo test --feature dydo.test` and `dydo test gate --feature dydo.test` passed. The rerunnable
recipe, with its exits and the daemon teardown, is on the ticket.

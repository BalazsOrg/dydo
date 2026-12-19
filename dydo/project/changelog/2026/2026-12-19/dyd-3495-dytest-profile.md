---
area: project
type: changelog
date: 2026-12-19
---

# DYD-3495 - dydo has a DYTEST profile

## Summary

dydo now has its own DYTEST profile
([DYD-3495](https://linear.app/bodnar-balazs/issue/DYD-3495)), and the `dydo test` feature's tests
are owned so the pinned DYTEST `v0.2.0` can select them.

- `dytest.profile.json` (`dytest.profile/v1`) holds the feature registry (`dydo`, `dydo.test`), one
  `dotnet-xunit` route over `DynaDocs.Tests`, and a gate block with the C# producer. It sets no
  gate thresholds; those belong to DYD-971.
- `DynaDocs.Tests/DytestTags/` holds the eight attribute declarations from
  `dytest template xunit-tags` (v0.2.0, Git blob `482c084a8b7b717a591e7aef993f3f846489d8aa`),
  split into one file each with their text unchanged. Both one-type-per-file rules stay enforced.
- `TestPassThroughProcessTests`, the `dydo test` feature's tests, are owned by `dydo.test`. Owning
  the rest of the suite is follow-up work. The Reqnroll scenarios belong to DYD-2386.
- DYTEST evidence lives under the git-ignored `.dytest/`.

## Proof

Each result belongs to the tree it ran on. All runs used Linux, DYTEST `v0.2.0` in a worktree-local
venv and a private `DYTEST_HOME`.

- **Feature run, candidate `01b07e1d6`** (tree `7b6740ae`, clean): `dydo test --feature dydo.test`
  passed all six owned cases, exit 0 (receipt run `65cf9d0f`, kept on the proving host).
- **Gate on that candidate's real base** (`--base f98d4d465`): refused with `evidence-missing`,
  exit 2. The branch changes no owned source, and the gate does not pass an empty change. No green
  gate receipt exists for that candidate.
- **Separate gate demonstration, a different tree:** a throwaway clone with the candidate commit
  replayed onto the pin commit `49f700216` (commit `93f63e382`, tree `53bed391`), gated with
  `--base 794b50e81`, where `Commands/TestCommand.cs` really changes. It passed six of six, exit 0.
  This shows the gate and C# producer path work. It is not a receipt for the candidate or for any
  merge tree.
- **The tag-file split** (this changelog's revision) has not been run through DYTEST. Running it
  is on hold; the results above do not cover it.

The rerunnable recipe, with its exits and the daemon teardown, is on the ticket.

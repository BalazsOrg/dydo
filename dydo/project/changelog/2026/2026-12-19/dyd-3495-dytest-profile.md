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
- `TestPassThroughProcessTests` and `TestLaunchErrorProcessTests`, the `dydo test` feature's tests,
  are owned by `dydo.test`. Owning the rest of the suite is follow-up work. The Reqnroll scenarios
  belong to DYD-2386.
- DYTEST evidence lives under the git-ignored `.dytest/`.

## Proof

Each result belongs to the tree it ran on. All runs used Linux, DYTEST `v0.2.0` in a worktree-local
venv and a private `DYTEST_HOME`. "Recorded" means a kept transcript or receipt shows it; "reported"
means only the writer's command line or summary does. All evidence is kept on the proving host.

- **Feature run, the amended commit `01b07e1d6`** (tree `7b6740ae`, clean). Receipt run `65cf9d0f`
  records `status: passed`, six requested IDs equal to six observed passes, `native_exit 0` and a
  complete cleanup. The command `dydo test --feature dydo.test --json` and dydo's exit 0 are
  reported (wrapper output).
- **Gate on the real base, the pre-amend commit `30853b689`** (tree `b0a092a1`). This commit differs
  from `01b07e1d6` only by this changelog. The transcript records `Gate evidence-missing: 0 run`,
  target `f98d4d465`, tree `b0a092a1`, scope `dydo (branch-intents)`, and "no current changed
  maintained source modules". The arguments `--base f98d4d465 --feature dydo.test` and exit 2 are
  reported; the transcript does not print argv. No gate ran on `01b07e1d6` or on the split head, and
  no green gate receipt exists for this branch.
- **Separate gate demonstration, a different tree.** A throwaway clone at commit `93f63e382` (tree
  `53bed391`): the seven-file pre-amend patch `30853b689` replayed onto the pin commit `49f700216`.
  Its diff from `49f700216` is byte-identical to `f98d4d465..30853b689`. The transcript and the
  clone's receipt run `a2ab4aed` record `Gate passed: 6 run, 6 passed, 0 failed; 0 reused`, target
  `794b50e81`, tree `53bed391`, scope `dydo (explicit-features)`, with `Commands/TestCommand.cs`
  changed and native coverage missing. The command `dydo test gate --base 794b50e81 --feature
  dydo.test` and exit 0 are reported. This shows only that the gate and C# producer path work. It
  is not a receipt for this branch or for any merge tree.
- **The tag-file split and later commits.** The results above do not cover them. The runs that do
  are on [DYD-3495](https://linear.app/bodnar-balazs/issue/DYD-3495) and
  [PR 501](https://github.com/BalazsOrg/dydo/pull/501), each with its exact commit and tree.

The recipe is on the ticket, with a dated correction of these attributions.

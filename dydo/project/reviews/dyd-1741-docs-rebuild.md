---
area: project
type: reference
---

# DYD-3325 - The docs tests, rebuilt from the spec

[DYD-3325](https://linear.app/bodnar-balazs/issue/DYD-3325), the docs area of
[DYD-1741](https://linear.app/bodnar-balazs/issue/DYD-1741), on base `51d4bdaa`. It follows the
method in [the guard-hook rebuild](./dyd-1734-guard-hook-rebuild.md). This record is the author's;
it claims no independent review.

## What ran

1. **Wipe.** `1e94c222` deletes the 21 listed files, the `link-validator` fixture, `DocsProject`
   and the optional-summary steps (used only by them), and the four `check` rows of
   `CliEndToEndTests`. The trap pass read the old files at `51d4bdaa`.
2. **Boundary cases.** Eight test files under `DynaDocs.Tests/Docs/` run `dydo check`, `fix`,
   `index`, `graph`, `help` and `pr-ready` through the registered command line on a docs tree.
   Expected values come from the spec text. Messages the spec does not word are asserted by the
   field or path they name.
3. **Tags.** Each method carries one `Job`: `contract:` cites the spec source, `trap:` names the bug.
4. **Red check.** A driver kept out of the repository applies each plant, runs the tests it names
   through `gap_check.py` under the gate lock and the 8G cap, and restores the bytes. The plant
   tables are in [the red-check record](./dyd-1741-docs-rebuild-plants.md).

## Hermetic fixtures

Round 1 (DYD-3342) found that the fixtures could write outside scratch: `GitRunner.Run` inherits
`GIT_*`, so an absolute `GIT_INDEX_FILE` would take `git add`, and an in-process `dydo init`
installs shell completion into the user's profile. Now `DocsIsolation`, set up before anything
else, clears every `GIT_*` and `XDG_CONFIG_HOME`, points `HOME` and `GIT_CONFIG_GLOBAL` into
scratch, sets `GIT_CONFIG_NOSYSTEM` and `SHELL=dydo-test-no-shell`, and restores all of them on
dispose and on a failed setup. Fixture git runs through `GitRunner.RunIsolated`, the gate tests'
too. Round 2 (DYD-3347) found the gate tests still naming a fixed `GIT_CONFIG_GLOBAL` in the shared
temp folder, which a stranger's file there could fill with a `core.hooksPath`; each gate test now
writes its own empty config in a private folder. Proof: with a hostile config at that fixed path
whose hooks write a marker under `/var/tmp`, the private config left no marker, and planting the
fixed path back wrote it three times (D03 in the red-check record). `DocsCase` allocates under `FixtureRoot`, restores the working directory, deletes without
following links, and pins `core.hooksPath` in every checkout.

Proof, on `68496d70`: a hostile folder `/var/tmp/dyd3325-hostile` with a `HOME` holding `.bashrc`,
`.zshrc` and a `.gitconfig` whose `core.hooksPath` hooks write a marker, an `XDG_CONFIG_HOME` with
the same config, `SHELL=/bin/bash`, `GIT_INDEX_FILE` at a sentinel path, and `GIT_DIR` and
`GIT_WORK_TREE` naming a foreign repository, all passed to the test host through a
`.runsettings`. The area passed 240 of 242 (2 skipped), and a sha256 listing of the folder before
and after differed only by `xdg/Reqnroll/userid`, Reqnroll's telemetry id written at assembly
load, as the guard-hook record found. The same run with the isolation planted off rewrote
`home/.bashrc` and failed 27 of 28 rows against the foreign repository.

## Behaviours and where they are tested

| Spec source | Behaviour | Method |
|---|---|---|
| writing-docs.md Frontmatter | area and type required and valid; decision status and date; changelog date | `CheckDocumentTests.Frontmatter_NamesTheFieldItNeeds` |
| writing-docs.md Naming | kebab-case files and folders | `Naming_IsKebabCase` |
| writing-docs.md Title | an H1 is required; a summary is optional | `Title_IsAnH1_AndTheSummaryIsOptional` |
| writing-docs.md Links | relative, resolving, no absolute paths, no wikilinks; anchors; assets; code hides links | `Links_AreRelativeAndResolve` |
| writing-docs.md Links | an absolute path or wikilink is named as such, even to an existing doc | `ANonRelativeLink_IsNamedForWhatItIs` |
| _future-features.md | the legacy record shape, in that folder only | `FutureFeatureRecord_HasItsLegacyShape`, `ADocumentOutsideTheFutureFeaturesFolder_IsNoRecord` |
| dydo-commands-core.md check | uncustomized foundation docs warn | `AnUncustomizedFoundationDoc_IsAWarning` |
| dydo-commands-core.md check | exit 0 on a fresh init; `<path>` scope, a scoped link resolving outside it; `--root`; exit 2 for a tool error; dydo.json errors count | `CheckCommandTests` (first six methods) |
| files-off-limits.md | the off-limits file is validated; literal paths exist; a scoped check skips it | `TheOffLimitsFile_IsValidated`, `AScopedCheck_DoesNotReportTheOffLimitsFile` |
| configuration.md scanExclude | excluded folders are not docs; the internal ones apply even when dropped, and dropping one is a config error | `AnExcludedFolder_IsNotDocumentation` |
| dydo-commands-core.md fix | rename to kebab-case, wikilink conversion, scan-exclusion restore, `<path>` scope; a valid tree is left alone | `FixCommandTests` contract methods |
| DR 072 rule 7, check and pr-ready `--base` | `explains:` declarations parse and match; a stale doc warns without blocking; pr-ready defaults to origin/HEAD; an explicit base replaces it; the comparison starts at the merge base | `ExplainsTests` |
| changelog-evidence.md | tracked evidence fails check and pr-ready; every reserved folder; executable Markdown; the index, not the working tree (staged, unstaged, deleted, replaced); the configured root; a subdirectory; nested and linked roots; the allowed record | `ChangelogEvidenceTests` |
| dydo-commands-core.md index, graph | `index` regenerates a page that passes check, and `index <path>` from another project regenerates only the folder it names; graph, `--incoming`, `--degree`, `<file> --root`, stats, `--top`, stats `--root` | `IndexGraphHelpTests` |
| dydo-commands-utilities.md Exit Codes | graph on an unknown file, stats or index with no project, are exit 2 | `Graph_WithNothingToRead_IsExitTwo` |
| dydo-commands-utilities.md help, dydo-commands.md | help lists every documented command | `Help_ListsEveryDocumentedCommand` |
| DR 074, DYD-1909 | no skill file carries an HTML comment; Markdown code is an example | `RepositoryGateTests` |

## Traps ported

| Trap | Old home | New method |
|---|---|---|
| A NUL or overlong link target was a tool error | `CheckAutoGeneratedBannerTests` | `UnresolvableLinkTargets_AreBrokenLinks_AndTheCheckGoesOn` |
| A hub with the retired generated banner was skipped | `CheckAutoGeneratedBannerTests` | `AHubWithTheRetiredGeneratedBanner_IsStillChecked` |
| DYD-1580 an unclosed off-limits fence dropped patterns | `OffLimitsRuleTests` | `AnUnclosedFenceInTheOffLimitsFile_IsAnError` |
| DYD-1744, DYD-1810, DYD-1813 case twins, case folding, backslash names | `FixCommandIntegrationTests` | three check and three fix methods |
| A rename overwrote an existing file | `FixFileHandlerTests` | `ARename_NeverOverwritesAnExistingFile` |
| DYD-134 a failed fix with an exclusion to restore, or a no-op fix, rewrote dydo.json | `FixCommandIntegrationTests` | `AFixThatFailsOrChangesNothing_KeepsTheConfigBytes` |
| DYD-392 a rewrite lost encoding, BOM, line ends, members | `JsonTextTests` | `ARestoredExclusion_KeepsTheConfigsFormAndOtherMembers` |
| DYD-1743 malformed config read as absent; root through a file (fix and index) | `FixCommandIntegrationTests` | `AMalformedConfig_StopsFix_NamingIt`, `ARootThroughAFile_StopsTheCommand_NamingTheConfig` |
| DYD-1206 committed receipts and linked paths | `ChangelogEvidenceTests` | `ACommittedReceipt_IsRefusedByCheckAndPrReady` (one row per reserved folder), `ALinkedProjectPath_CannotHideEvidence` |
| #0187 check and graph resolved a link differently | `LinkResolverTests` | `CheckAndGraph_ResolveALinkToTheSameDocument` |
| DYD-1872/1875/1887/1910 the skill gate's file reading and links | `SkillTreeCommentTests` | `TheGate_ReadsEveryListedFile_InAnyTextEncoding_OnItsLine`, `TheGate_FollowsNoLink` |
| DYD-2464 notice copies drifted | `ThirdPartyNoticesLockstepTests` | kept as `TheRootAndNpmNoticeFolders_HoldTheSameFiles_ByteForByte` |

DYD-1789's reviewed revision moved the two DYD-1743 fix rows onto the registered command; the new
rows do the same. DYD-1580's dedicated unclosed-fence fact and DYD-2771's job citations are absorbed
by the new tags. DYD-1524's one assertion on `RuleBase.Description` is gone; the missing-asset
behaviour it shared a test with is a `Links_AreRelativeAndResolve` row.

## Dropped

- The Obsidian trap: nothing generates index pages any more, so the bug cannot recur.
- `FixCommandIntegrationTests.Fix_PostWorkFailure_*`: it injects a fault through an internal seam
  no input reaches.
- The fix rows for a standalone file, a file beside dydo.json and a legacy `docs/` root: no spec
  promise covers a path outside the docs tree.
- Unit rows of `LinkResolver`, `JsonText`, `SkillComments` credit wording and the rule classes:
  the boundary rows above go red for the same bugs.
- `types.json` vocabulary rows: no spec source says check reads it.
- A `mailto:` link row and a `{scratch}` ancestor scope row: the spec says nothing on either.

## Out of area

| Deleted | What it tests | Goes to |
|---|---|---|
| `PathUtilsTests` (DYD-396, DYD-547, worktree root) | guarded path reading | guard-hook (ported there), Q9 ruled out UNC, guard-routes |
| `SkillTreeCommentTests` credit classification | the post-write notice text | guard-hook (`GuardHookSkillCommentTests`) |
| `CliEndToEndTests.Subcommand_Help_DoesNotCrash("check")` | spawned CLI help | setup, which wipes that file |

## Found, not fixed

- [DYD-3335](https://linear.app/bodnar-balazs/issue/DYD-3335): check accepts a decision date that
  is not `YYYY-MM-DD`. Its row waits for the fix.
- [DYD-3346](https://linear.app/bodnar-balazs/issue/DYD-3346): dydo-commands-core.md says check
  validates "retired v2 work records". No rule implements it and the spec gives no shape, so
  nothing tests it until that ticket decides.

## Open

- **Red evidence for the case-folding traps.** `AScopeSpelledInAnotherCase_ChecksTheStoredFolder`
  and `AFileScopeSpelledInAnotherCase_SelectsTheStoredFile` skip on a case-sensitive filesystem.
  The Windows list in `DynaDocs.Tests/coverage/dotnet-platforms.json` names them, so hosted CI runs
  them green on Windows, but no plant has run there: this host is Linux, CI runs only for pull
  requests and `feature/**` pushes, and a case-folding filesystem here needs an install. Planting
  on Windows needs a runner choice outside this ticket.

## Counts and times

Same runner, `gap_check.py test --stack dotnet -- --filter <area>`, this host, 2026-12-17.

| | Methods | Rows | Test duration | Wall |
|---|---|---|---|---|
| Old area at `51d4bdaa` | 115, 3 scenarios, 4 e2e rows | 320 (318 passed, 2 skipped) | 5 s | 22 s |
| New area | 70 | 242 (240 passed, 2 skipped) | 5 s | 17 s |

The two skipped rows are the case-folding traps (see Open). The full suite on `872f76d4`:
4753 passed, 39 skipped, 0 failed, 5 m 14 s, exit 0.

## Red-check record

Round 1 ran 104 plants on `531690ef`; round 2 ran 29 on `68496d70` for DYD-3342's blockers, and round 3 ran three for DYD-3347's, recording the rows each one turned red. Every green run is explained in [the red-check record](./dyd-1741-docs-rebuild-plants.md). The hermetic proof is above.

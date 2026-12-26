---
area: project
type: reference
---

# DYD-3325 - Red-check record for the docs rebuild

The plant tables behind [the docs rebuild record](./dyd-1741-docs-rebuild.md). Each plant ran
`python3.14 DynaDocs.Tests/coverage/gap_check.py test --stack dotnet -- --filter <the tests
named>` under the gate lock and the 8G cap, and was restored by its bytes. Logs are under
`/tmp/dyd3325/plants-*` on the writer's host.

## Round 2, on `68496d70`

The repairs for DYD-3342's blockers. Each row names the rows that went red; a theory row's
arguments are cut at 70 characters. The two case-folding rows skip on this Linux host, so no plant
here reaches them (the rebuild record's Open section).

| Plant | Planted in | Result | Rows that went red |
|---|---|---|---|
| C01-dyd134-save-before-refusal | FixCommand | red, 1 of 2 | `AFixThatFailsOrChangesNothing_KeepsTheConfigBytes(fails: True)` |
| C02-evidence-reads-head | PrReadyCheck | red, 2 of 4 | `TheCheck_ReadsTheIndex(state: "staged", name: "gate.log", exit: 1)`; `TheCheck_ReadsTheIndex(state: "unstaged", name: "gate.log", exit: 0)` |
| C03-evidence-reads-working-file | PrReadyCheck | red, 1 of 4 | `TheCheck_ReadsTheIndex(state: "replaced", name: "receipt.md", exit: 1)` |
| C04-executable-allowed | PrReadyCheck | red, 1 of 1 | `AnExecutableMarkdownFile_IsRefused` |
| C05-default-root-only | PrReadyCheck | red, 1 of 1 | `TheConfiguredDocsRoot_IsChecked` |
| C06-subdirectory-root | PrReadyCheck | red, 1 of 1 | `ACommandRunFromASubdirectory_IsRefused` |
| C-reserved-artifacts | PrReadyCheck | red, 1 of 12 | `ACommittedReceipt_IsRefusedByCheckAndPrReady(name: "artifacts/report.m` |
| C-reserved-coverage | PrReadyCheck | red, 1 of 12 | `ACommittedReceipt_IsRefusedByCheckAndPrReady(name: "Coverage/report.md` |
| C-reserved-evidence | PrReadyCheck | red, 1 of 12 | `ACommittedReceipt_IsRefusedByCheckAndPrReady(name: "evidence/report.md` |
| C-reserved-logs | PrReadyCheck | red, 1 of 12 | `ACommittedReceipt_IsRefusedByCheckAndPrReady(name: "LOGS/report.md", c` |
| C-reserved-receipts | PrReadyCheck | red, 1 of 12 | `ACommittedReceipt_IsRefusedByCheckAndPrReady(name: "receipts/report.md` |
| C-reserved-testresults | PrReadyCheck | red, 1 of 12 | `ACommittedReceipt_IsRefusedByCheckAndPrReady(name: "TestResults/report` |
| C07-human-record-refused | PrReadyCheck | green, did not build |  |
| C08-no-default-base | ExplainsCheck | red, 2 of 2 | `AnExplicitBase_ReplacesTheDefault`; `PrReady_ByDefault_WarnsAgainstOriginHead` |
| C09-explicit-base-ignored | PrReadyCommand | red, 1 of 3 | `AnExplicitBase_ReplacesTheDefault` |
| C10-diff-against-tip | ExplainsCheck | red, 2 of 2 | `TheComparison_StartsAtTheMergeBase(command: "check")`; `TheComparison_StartsAtTheMergeBase(command: "pr-ready")` |
| C11-absolute-not-named | RelativeLinksRule | red, 2 of 3 | `ANonRelativeLink_IsNamedForWhatItIs(link: "[Absolute](/dydo/guides/tar`; `ANonRelativeLink_IsNamedForWhatItIs(link: "[Absolute](/guides/target.m` |
| C12-wikilink-not-named | RelativeLinksRule | red, 1 of 3 | `ANonRelativeLink_IsNamedForWhatItIs(link: "[[target]]", word: "wikilin` |
| C13-index-path-refused | IndexCommand | red, 2 of 3 | `Index_RegeneratesTheRoot_ThatPassesCheck(path:` |
| C14-graph-root-ignored | GraphCommand | red, 3 of 3 | `Graph_WithARoot_ReadsThatProject(root: "{root}")`; `Graph_WithARoot_ReadsThatProject(root: "{root}/dydo/guides")`; `Graph_WithARoot_ReadsThatProject(root: "{root}/dydo/guides/a.md")` |
| C15-help-omits-map | HelpCommand | red, 1 of 1 | `Help_ListsEveryDocumentedCommand` |
| C16-fix-adds-frontmatter | FixFileHandler | red, 1 of 1 | `ADocumentWithoutFrontmatter_IsLeftForAManualRepair` |
| C17-scope-resolves-inside-only | CheckDocValidator | red, 1 of 9 | `AScopedLink_ResolvesOutsideTheScope` |
| C18-config-invariants-unchecked | CheckConfigValidator | red, 3 of 6 | `AConfigError_IsExitOne`; `AnExcludedFolder_IsNotDocumentation(config: "{\"version\":1,\"structur` |
| C19-internal-excludes-dropped | DocScanner | red, 2 of 5 | `AnExcludedFolder_IsNotDocumentation(config: "{\"version\":1,\"structur` |
| C20-user-excludes-dropped | DocScanner | red, 1 of 5 | `AnExcludedFolder_IsNotDocumentation(config: "{\"version\":1,\"structur` |
| C21-wikilinks-off | FixFileHandler | red, 3 of 4 | `AFileScope_RepairsOnlyThatFile`; `AFolderScope_RepairsOnlyItsDocs(scope: "dydo/guides", exit: 0)`; `AResolvableWikilink_BecomesARelativeLink` |
| C22-explains-warnings-off | ExplainsCheck | red, 3 of 3 | `CheckBase_WarnsUntilTheDocIsUpdated`; `PrReady_ByDefault_WarnsAgainstOriginHead`; `PrReady_WarnsForEveryTouchedPath_WithoutBlocking` |
| C07b-human-record-refused | PrReadyCheck | red, 3 of 3 | `AHumanRecordAndIgnoredLocalOutput_AreAllowed(name: "2026/2026-11-18/re`; `AHumanRecordAndIgnoredLocalOutput_AreAllowed(name: "notes/record.md")`; `AHumanRecordAndIgnoredLocalOutput_AreAllowed(name: "record.md")` |

## Round 3, on the DYD-3347 repair

| Plant | Planted in | Result | Rows that went red |
|---|---|---|---|
| D01-md-extension-not-named | RelativeLinksRule | red, 1 of 4 | `ANonRelativeLink_IsNamedForWhatItIs(link: "[Notes](./notes)", word: ".` |
| D02-index-path-ignored | IndexCommand | red, 1 of 2 | `IndexWithAPath_RegeneratesOnlyThatFolder` |
| D03-gate-shared-gitconfig | RepositoryGateTests | external marker written | with a hostile config at `/tmp/dydo-no-global-gitconfig`, the planted shared path ran its `post-index-change` hook 3 times into `/var/tmp/dyd3325-gate/marker`; with the private config, no marker |

D03 is a hermeticity plant: the gate rows pass either way, so its red is the marker outside
scratch, not a failed row.

C07 orphaned a member and did not build; C07b is its rerun.

## Round 1, on `531690ef`

104 runs, 92 red. Five green runs were plants that did not build or did not reproduce the bug
(A23, A26, A47, B10, D05); their `b` reruns went red. Seven stayed green because the behaviour
holds on another path: a missing area, type or status is reported by the invalid-value branch
(A02, A04, A06); an absolute or extension-less link is also a broken link (A16, A16b, A17).
`ANonRelativeLink_IsNamedForWhatItIs` now tells them apart: absolute links and wikilinks in round 2
(C11, C12), and in round 3 a link to an existing extensionless file, which no broken-link finding
covers (D01, A17's rerun); fix writes a doc only
when it converted a wikilink (B08). Round 1 did not record which rows failed.

| Plant | Planted in | Tests | Result |
|---|---|---|---|
| A01-frontmatter-missing | FrontmatterRule | Frontmatter | red 1 red / 24 |
| A02-area-missing | FrontmatterRule | Frontmatter | green 0 red / 24 |
| A03-area-invalid | FrontmatterRule | Frontmatter | red 1 red / 24 |
| A04-type-missing | FrontmatterRule | Frontmatter | green 0 red / 24 |
| A05-type-invalid | FrontmatterRule | Frontmatter | red 1 red / 24 |
| A06-decision-status | FrontmatterRule | Frontmatter | green 0 red / 24 |
| A07-status-invalid | FrontmatterRule | Frontmatter | red 1 red / 24 |
| A08-decision-date | FrontmatterRule | Frontmatter | red 1 red / 24 |
| A09-changelog-date | FrontmatterRule | Frontmatter | red 1 red / 24 |
| A10-naming-file | NamingRule | Naming | red 3 red / 7 |
| A11-naming-folder | NamingRule | Naming | red 2 red / 7 |
| A12-title | TitleRule | Title | red 2 red / 6 |
| A13-broken-link | BrokenLinksRule | Links | red 5 red / 18 |
| A14-asset-existence | BrokenLinksRule | Links | red 1 red / 18 |
| A15-wikilink | RelativeLinksRule | Links | red 1 red / 18 |
| A16-absolute | RelativeLinksRule | Links | green 0 red / 18 |
| A17-md-extension | RelativeLinksRule | Links | green 0 red / 18 |
| A18-fenced-code | LinkExtractor | Links | red 1 red / 18 |
| A19-inline-code-markdown | LinkExtractor | Links | red 1 red / 18 |
| A20-inline-code-wikilink | LinkExtractor | Links | red 1 red / 18 |
| A21-unresolvable-target | BrokenLinksRule | UnresolvableLinkTargets | red 1 red / 1 |
| A22-banner-skipped | CheckDocValidator | AHubWithTheRetiredGeneratedBanner | red 1 red / 1 |
| A23-ff-linear-reference | FutureFeatureRule | FutureFeatureRecord | green no summary |
| A24-ff-delivery | FutureFeatureRule | FutureFeatureRecord | red 3 red / 20 |
| A25-ff-rationale | FutureFeatureRule | FutureFeatureRecord | red 3 red / 20 |
| A26-ff-related-missing | FutureFeatureRule | FutureFeatureRecord | green no summary |
| A27-ff-related-link | FutureFeatureRule | FutureFeatureRecord | red 2 red / 20 |
| A28-ff-status | FutureFeatureRule | FutureFeatureRecord | red 1 red / 20 |
| A29-ff-type | FutureFeatureRule | FutureFeatureRecord | red 1 red / 20 |
| A30-ff-nested-folder | FutureFeatureRule | ADocumentOutsideTheFutureFeaturesFolder | red 1 red / 2 |
| A31-uncustomized-about | UncustomizedDocsRule | AnUncustomizedFoundationDoc | red 1 red / 3 |
| A32-uncustomized-architecture | UncustomizedDocsRule | AnUncustomizedFoundationDoc | red 1 red / 3 |
| A33-warnings-fail | CheckCommand | AFreshlyInitialisedProject, AnUncustomizedFoundationDoc, TheOffLimitsFile | red 6 red / 8 |
| A34-scope-docs-ignored | CheckDocValidator | APath_ScopesTheFindings | red 4 red / 8 |
| A35-scope-folders-ignored | CheckDocValidator | AScopedCheck_DoesNotReportTheOffLimitsFile | red 1 red / 1 |
| A36-outside-tree-accepted | CheckCommand | APath_ScopesTheFindings, TheRootOption | red 2 red / 16 |
| A37-path-not-found-ignored | CheckCommand | APath_ScopesTheFindings | red 1 red / 8 |
| A38-root-ignored | CheckCommand | TheRootOption | red 7 red / 8 |
| A39-config-errors-ignored | CheckCommand | AConfigError | red 1 red / 1 |
| A40-offlimits-literal | OffLimitsRule | TheOffLimitsFile | red 1 red / 4 |
| A41-offlimits-format-warnings | OffLimitsRule | TheOffLimitsFile | red 1 red / 4 |
| A42-offlimits-missing-file | OffLimitsRule | TheOffLimitsFile | red 1 red / 4 |
| A43-unclosed-fence-warning | OffLimitsRule | AnUnclosedFenceInTheOffLimitsFile | red 1 red / 1 |
| A44-internal-excludes | DocScanner | AnExcludedFolder | red 1 red / 4 |
| A45-user-excludes | DocScanner | AnExcludedFolder | red 1 red / 4 |
| A46-case-twin-scope | PathContainment | AScope_SkipsItsCaseTwin | red 1 red / 1 |
| A47-backslash-scope | PathContainment | AScopeWithABackslashInItsName | green 0 red / 1 |
| A16b-absolute | RelativeLinksRule | Links | green 0 red / 19 |
| A23b-ff-linear-reference | FutureFeatureRule | FutureFeatureRecord | red 3 red / 20 |
| A26b-ff-related-missing | FutureFeatureRule | FutureFeatureRecord | red 1 red / 20 |
| A47b-backslash-scope | CheckCommand | AScopeWithABackslashInItsName | red 1 red / 1 |
| B01-rename-off | FixFileHandler | AFileName, AFileScope, AFolderScope, AFolderWithABackslash | red 4 red / 5 |
| B02-rename-overwrites | FixFileHandler | ARename_NeverOverwritesAnExistingFile, AFixThatFailsOrChangesNothing | red 2 red / 3 |
| B03-wikilinks-off | FixFileHandler | AResolvableWikilink, AFileScope, AFolderScope, AFileScopeSpelledInAnotherCase | red 3 red / 4 |
| B04-restore-off | FixCommand | ADroppedScanExclusion, ARestoredExclusion | red 3 red / 3 |
| B05-project-entries-dropped | FixCommand | ADroppedScanExclusion | red 1 red / 1 |
| B06-noop-rewrites-config | FixCommand | AFixThatFailsOrChangesNothing, AValidProject | red 2 red / 3 |
| B07-failed-fix-rewrites-config | FixCommand | AFixThatFailsOrChangesNothing | red 2 red / 2 |
| B08-valid-doc-rewritten | FixFileHandler | AValidProject | green 0 red / 1 |
| B09-encoding-lost | JsonText | ARestoredExclusion | red 1 red / 2 |
| B10-malformed-read-as-absent | DocsFolder | AMalformedConfig | green 0 red / 2 |
| B11-root-through-file | ConfigService | ARootThroughAFile | red 2 red / 2 |
| B12-file-scope-all | FixCommand | AFileScope | red 1 red / 1 |
| B13-folder-scope-all | FixCommand | AFolderScope, AScope_LeavesItsCaseTwinAlone, AFolderWithABackslash | red 3 red / 5 |
| B14-folder-outside-accepted | FixCommand | AFolderScope | red 1 red / 2 |
| B15-fix-user-excludes | DocScanner | AFolderScope, AMalformedConfig | red 1 red / 4 |
| B16-fix-case-twin | PathContainment | AScope_LeavesItsCaseTwinAlone | red 2 red / 2 |
| B17b-fix-backslash | FixCommand | AFolderWithABackslash | red 1 red / 1 |
| C01-malformed-declaration | ExplainsCheck | AMalformedDeclaration | red 9 red / 9 |
| C02-unmatched-glob | ExplainsCheck | AGlobMatchingNoFile | red 3 red / 3 |
| C03-block-list-dropped | ExplainsDeclaration | AValidDeclaration | red 1 red / 4 |
| C04-warnings-off | ExplainsCheck | CheckBase, PrReady_WarnsForEveryTouchedPath | red 2 red / 2 |
| C05-updated-doc-ignored | ExplainsCheck | CheckBase, PrReady_IsQuietWhenNothingExplainedIsStale | red 2 red / 3 |
| C06-renames-hidden | ExplainsCheck | PrReady_WarnsForEveryTouchedPath | red 1 red / 1 |
| C07-missing-base-silent | ExplainsCheck | AMissingBase | red 2 red / 2 |
| C08-check-warning-blocks | CheckDocValidator | AMissingBase, CheckBase | red 2 red / 3 |
| C09-prready-warning-blocks | PrReadyCommand | AMissingBase, PrReady_WarnsForEveryTouchedPath | red 2 red / 3 |
| D01-evidence-off | PrReadyCheck | ACommittedReceipt, ADeletedWorkingFile, ALinkedProjectPath | red 9 red / 11 |
| D02-reserved-folders | PrReadyCheck | ACommittedReceipt | red 2 red / 8 |
| D03-binary-markdown | PrReadyCheck | ACommittedReceipt | red 2 red / 8 |
| D04-working-tree-hides | PrReadyCheck | ADeletedWorkingFile | red 1 red / 1 |
| D05-link-prefix | PrReadyCheck | ALinkedProjectPath | green no summary |
| D06-nested-outer-config | PrReadyCheck | ANestedRepository | red 2 red / 2 |
| D07-linked-docs-accepted | PrReadyCheck | OwnDocsLinkedIntoAnotherRepository | red 1 red / 1 |
| D08-check-ignores-evidence | CheckCommand | ACommittedReceipt, ADeletedWorkingFile | red 9 red / 9 |
| E01-incoming-off | GraphCommand | Graph_ShowsTheLinkedDocuments, CheckAndGraph | red 8 red / 11 |
| E02-degree-ignored | GraphCommand | Graph_ShowsTheLinkedDocuments | red 3 red / 5 |
| E03-unknown-file-ok | GraphCommand | Graph_WithNothingToRead | red 1 red / 3 |
| E04-stats-no-project-ok | GraphCommand | Graph_WithNothingToRead | red 1 red / 3 |
| E05-top-ignored | GraphCommand | GraphStats | red 1 red / 1 |
| E06-stats-root-ignored | GraphCommand | GraphStats | red 1 red / 1 |
| E07-graph-resolver-diverges | DocGraph | CheckAndGraph | red 6 red / 6 |
| E08-index-keeps-old | IndexCommand | Index_RegeneratesTheRoot | red 1 red / 1 |
| E09-index-links-missing-page | IndexGenerator | Index_LinksNoMissingNavigationPage | red 1 red / 1 |
| E10-help-omits-graph | HelpCommand | Help | red 1 red / 1 |
| E11-skill-examples-counted | SkillComments | TheGate_FailsOnAComment, TheGate_ReadsEveryListedFile | red 9 red / 21 |
| E12-skill-html-as-markdown | SkillComments | TheGate_FailsOnAComment | red 1 red / 20 |
| E13-skill-cr-lines | SkillComments | TheGate_ReadsEveryListedFile | red 1 red / 1 |
| E14-skill-byte-order | SkillComments | TheGate_ReadsEveryListedFile | red 1 red / 1 |
| E15-gate-follows-links | RepositoryGateTests | TheGate_FollowsNoLink | red 3 red / 3 |
| E16-skill-comment-landed | SKILL | NoSkillFileCarriesAComment | red 1 red / 1 |
| E17-notice-copies-drift | README | TheRootAndNpmNoticeFolders | red 1 red / 1 |
| B10b-malformed-read-as-absent | ConfigService, DocsFolder | AMalformedConfig | red 2 red / 2 |
| D05b-link-prefix | PrReadyCheck | ALinkedProjectPath | red 2 red / 2 |

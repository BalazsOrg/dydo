---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4509 - dydo check survives a doc it cannot parse, and hostile records

## Summary

A doc nested too deep to parse used to stop `dydo check`, `dydo fix`, `dydo graph` and `dydo index`
with exit `2`, and `dydo pr-ready` with a stack trace. The error named no file (DYD-4509). Now:

- `dydo check` reports an error on that doc and checks every other one. A link to a heading in that
  doc is not called broken, and a principle it may declare is a warning, never an error.
- `dydo fix` leaves the doc as it is, its name included, and lists it for a manual fix.
- `dydo graph` warns that the doc's links are missing.
- `dydo index` writes the index as usual, with that doc's links unknown.
- `dydo pr-ready` prints its usual `ready:` or `not ready:` lines and none about that doc.

Quotes around `area`, `type` and `status` no longer fail a correct doc. The citations of a record with
`type: "decision"` are now checked, so an unknown slug in one can be an error. In a legacy
FutureFeature record, `linear-reference` may be quoted or followed by a YAML comment. One with
nothing after it, or only a comment, counts as absent, unless its value stands on the lines below
(DYD-4641). A `date` with a stray, unpaired or doubled quote, such as `2025-01-15"` or `""2025-01-15""`, is now an error
(DYD-4587).

A very large decision record no longer costs time with the square of its size (DYD-3929), nor memory
for each part of each slug (DYD-3908). A record of 100,000 long slugs used to run out of memory at
4 GB; it now takes about two seconds. The findings are the same.

## Files Changed

- `Services/MarkdownParser.cs`, `Models/DocFile.cs`, `Services/LinkResolver.cs` and `Services/PrincipleList.cs`
- `Commands/FixFileHandler.cs` and `Commands/GraphCommand.cs`
- `Rules/BrokenLinksRule.cs`, `Rules/FrontmatterRule.cs` and `Rules/FutureFeatureRule.cs`
- `Utils/FrontmatterParser.cs`, `Services/DecisionCitation.cs` and `Services/DecisionCitationCheck.cs`
- `DynaDocs.Tests/Docs/UnparsableDocumentTests.cs`, `DynaDocs.Tests/Docs/CheckDocumentTests.cs`,
  `DynaDocs.Tests/Commands/DecisionCitationTests.cs` and
  `DynaDocs.Tests/Commands/DecisionCitationCostTests.cs`
- `Scaffold/dydo/reference/dydo-commands-core.md`, `dydo/reference/dydo-commands-core.md` and this entry

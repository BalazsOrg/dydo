---
area: project
type: changelog
date: 2026-12-25
---

# DYD-3853 - dydo check reads more citations, and checks the date

## Summary

`dydo check` now fails a decision or changelog doc whose `date` is not a real day written `YYYY-MM-DD`
(DYD-3335). A date such as `15/01/2025` used to pass. Quotes around the date are allowed, and so is a
YAML comment after it. A comment after `area`, `type` or `status` no longer fails the doc (DYD-4532).

In a decision record's `applies:` and `weighed:`, a `#` inside quotes is part of the reason. It used to
cut the entry off, so a correct entry warned and an unknown slug in it was never named. The check also
reads these forms now, so an unknown slug in one can be an error (DYD-3855):

- a value on the line below the field, or below a lone `-`
- a folded or literal block (`>-`, `|-`)
- a comment inside or before a `[ ]` list

A `weighed:` entry that goes on after its second slug with anything but `, because <reason>` is now an
entry dydo cannot read, and warns. A third slug there used to be ignored without a word (DYD-3854). A
second pair on a line of its own, without a dash, warns too (DYD-4528).

The warnings about a principle dydo cannot confirm no longer call an entry absent when it is there in a
form dydo does not read, and name the form it reads (DYD-3906). An index nested too deep to parse, or
without an end, gives such a warning where it stopped the check with exit `2`. dydo reads the first
1,048,576 characters of an index, so a longer one gives the warning too (DYD-3909).

The command reference names all four conditions that make an unknown slug an error: a
`resources/<slug>.md` beside the index also makes it a warning (DYD-3907). It no longer promises a check
of retired v2 work records, which dydo does not have (DYD-3346).

## Files Changed

- `Services/DecisionCitation.cs`, `Services/PrincipleList.cs` and `Rules/FrontmatterRule.cs`
- `Utils/FrontmatterParser.cs` and `Services/ExplainsDeclaration.cs`
- `DynaDocs.Tests/Commands/DecisionCitationTests.cs` and `DynaDocs.Tests/Docs/CheckDocumentTests.cs`
- `Scaffold/dydo/reference/dydo-commands-core.md`, `dydo/reference/dydo-commands-core.md` and this entry

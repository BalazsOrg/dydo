---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4707, DYD-3713 - The delivery and core command pages are split in two

## Summary

Two pages of the command reference were full. Each is now two:

| Before | Stays on the old page | Moved to a new page |
|---|---|---|
| `dydo-commands-delivery.md` | `dydo merge` | `pr-ready` and `token-limit`: [PR Readiness](../../../../reference/dydo-commands-pr-ready.md) |
| `dydo-commands-core.md` | setup and documentation commands | `guard` and `guard lift`: [Guard](../../../../reference/dydo-commands-guard.md) |

No rule is dropped. Sentences that had been shortened to fit now say their rule in full: the two FAIL rules of
`dydo merge` stand side by side, for one. The `--body` rules of `pr-ready` stand under `pr-ready` again, not under
`token-limit`, and say that `--opening` asks for no PASS. They no longer read as if a command looked for a pending line
left beside a PASS (DYD-3713). No command changed.

## Upgrade steps

1. A project that has these pages gets `dydo-commands-pr-ready.md` and `dydo-commands-guard.md` as new pages in
   `reference/`. `dydo init --join` adds neither; they come with the update's merge. A page the project never edited
   updates cleanly.
2. Before you resolve the merge of `dydo-commands-delivery.md` or `dydo-commands-core.md`, look up each edit the project
   made in a section that moved, removals included, and make it in the page the section moved to. The three-way merge
   shows such an edit as a conflict in the old page and carries nothing to the new one, and a line the project removed
   can leave no trace in the result. The updater has no rule of its own for a split page yet (DYD-4200).
3. A link or a note of the project's own that sends a reader to `pr-ready` or the guard on the old page: point it at the
   new page. `dydo check` reports a link to a heading that is gone.

## Files Changed

- `dydo/reference/`: `dydo-commands-delivery.md`, `dydo-commands-core.md`, the new `dydo-commands-pr-ready.md` and
  `dydo-commands-guard.md`, `dydo-commands.md`, `_reference.md`, `configuration.md`, `dydo-merge-into-master.md` and
  `dydo-merge-dytest.md`
- The `Scaffold/dydo/reference/` copies of all of these but `configuration.md`
- `dydo/glossary-guard.md`, `dydo/understand/guard-system-enforcement.md` and the links of older records that pointed at
  a moved section
- The tests under `DynaDocs.Tests/` that cite a moved rule, and this entry

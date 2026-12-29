---
area: project
type: changelog
date: 2026-12-29
---

# DYD-5214 - Only outcomes stand at the top of a Project

## Summary

Agents that followed the skills to the letter filled a Project's top level with hundreds of tickets, and its map showed no way through.
Now the top level holds a Project's few outcomes, in the order they build on each other, and everything else has a parent.

- **Charting:** the outcomes come first, contracts go below them, even a single one. A Milestone groups outcomes and is no parent. (DYD-5217)
- **The landing** is created before a Project's first other ticket, with its Walkthrough, and closes last. What serves the whole Project goes
  under it. (DYD-5225)
- **Who holds an outcome:** a captain, when it has several parts. The coordinator holds the landing and any outcome with one part. Whoever
  holds it closes it. (DYD-5224)
- **Reviews, blockers and fixes** stay inside the outcome of the work they belong to.
- **A should stays under the ticket where it was found,** also when that ticket closes. A batch is a ticket below an outcome that names the
  shoulds it fixes. The `Shoulds batch N` ticket at the top level is gone. (DYD-5218)
- **A ticket that moves to another Project** gets a parent there in the same step, the outcome it serves or else the landing, and a link to
  the parent it leaves. (DYD-5216, DYD-5226)
- **`/to-spec`** files a fix below the outcome it serves, not at the top. (DYD-5227)
- **Who closes what:** the writer moves a blocker's Bug to In Progress and to Done. The officer who merges a change closes it.
  (DYD-2886, DYD-4385)

The [Linear Workspace Standard](../../../../reference/linear-workspace-standard.md) holds the rule, under Tickets and Statuses.
[Decision 070](../../../decisions/070-statuses-as-sub-tickets-shoulds-and-the-map.md), rule 11, records why the batch at the top level goes.

## Files Changed

- `dydo/reference/linear-workspace-standard.md` and `dydo-glossary.md`, with their `Scaffold/` copies
- `dydo/project/decisions/070-statuses-as-sub-tickets-shoulds-and-the-map.md` and `statechart/captain/register-intake.md`
- `skills/roles/officers/`: `coordinator` and `chief-of-staff` with their resources, and `ticket-captain` with `change.md`, `cut.md` and `roster.md`
- `skills/productivity/`: `wayfinder`, `to-ticket`, `to-spec`, `co-thinker` and `walkthrough`, and `dydo/understand/work-model.md`

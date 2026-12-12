---
name: walkthrough
description: Show me the product as it stands - what changed since the last walkthrough, where to look first, and how to try it. Load only when the user asks, or at the map holder's Milestone or landing step.
---

# Walkthrough

Give the user the tour of the whole product as it stands, so it makes sense to him when not close in.

A Project has one Walkthrough Ticket per Milestone, the landing's last. At a Milestone, walk the
feature branch at the SHA its last merge left; at the landing, walk the feature branch with master
merged in, the exact tree master will get, before it merges. The map
holder runs the ticket with the user; he walks it, or skips it, and a skip is his verdict to go on.
The argument names what to walk - a Milestone, a Project's landing, a feature branch, a ticket, a
diff range. Ask which one when it is missing.

Walk it yourself first: the whole state at that SHA, the diff since the last walkthrough and its
commits, the tickets it closed with their review blocks, the DRs and applicable spec sections those
tickets cite, the returns their captains posted. Then brief the user in four parts, the newest changes
first, and mark the ones that need his careful look: where a drift from his intent would cost most,
or a review left doubt.

- **What changed and why** - the current state in one paragraph, then what changed since the last
  walkthrough, each part traced to the ticket that carried it and the DR that decided it, with the
  shape drawn by `show-me` where a tree or a diff says it faster than prose.
- **Where to look first** - a route for his own file-by-file pass: the parts marked for a careful
  look, the files that drew findings, then the ones a captain left an open doubt on, then the
  seams the change moved.
- **How to try it** - the exact commands to build it and see the new behaviour, in order, each one
  run once by you so it is true when he types it.
- **What reviewers flagged or deferred** - in the severities the **Severity** entry of
  `dydo/reference/dydo-glossary.md` defines: each `should` deferred and the ticket where it now
  lives, reported as it stands. At the landing, also every `nit` that needs no fix, with its ruling
  and its ticket record, and every open inquisition nit ticket, each nit with its ruling.

Bring him only rulings reviewers made and calls truly his: no agent's job, and left open by his
recorded words, the project's truth documents, the statechart, where the project has one, the spec
and the decision records. Return an unruled finding to its independent reviewer. If none owns it,
the ticket's officer arranges a Review for a fresh independent reviewer to rule on that finding alone.

Only the authorised dispatch owner sends a captain, including the reviewer. If that is not you,
pass the need and the following instruction to the ticket's officer. For each dispatch, follow Brief
(`skills/roles/officers/ticket-captain/resources/brief.md`) and copy the hold instructions from
“One dispatcher” in `/wayfinder` into the brief.

Wait for the ruling before the tour. Never put an unruled finding to the user.
State each item you put to him in plain words, what it does or what it changes.
A DR's number, a rule ID, a state name, a finding number or a ticket key
may follow, never stand in its place. Restate a finding he rules on as what is wrong and what the
fix would change, never only its number or a quote from the review record.

The tour ends when the user has inspected the files and tried the behavior, or skipped it. Record
his verdict on the Walkthrough Ticket in his own words, or the skip. Other tours route findings
through ordinary tickets. A Milestone's or a landing's findings become tickets in the same Project as
they arrive; at the landing, the map holder commissions a captain to re-cut its feature branch
from main for the fixes, and another landing/walkthrough follows. An empty landing walkthrough lets the
Project close; the map holder commissions spec retirement by
`dydo/reference/feature-spec-convention.md`, read from the repository root.

Keep the brief in the terminal, or in a scratch file when the user wants it beside the diff. The
durable record stays in the tickets, the review blocks and the DRs the tour points at.

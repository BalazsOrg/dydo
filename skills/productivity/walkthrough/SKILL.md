---
name: walkthrough
description: Show me the product as it stands - what changed since the last walkthrough, where to look first, and how to try it. Load only when the user asks, or at the map holder's Milestone or landing step.
---

# Walkthrough

Give the user the tour of the whole product as it stands, so it makes sense to him when not close in.

A Project has one Walkthrough ticket per Milestone, the landing's last. The coordinator
queues each for a fresh envoy. For ordinary tours, prefer master when its tree matches
the intended tree. Otherwise use the intended SHA, the last feature merge for a Milestone.
Honour a requested feature pin even if master matches. An ordinary Milestone skip lets
that Milestone proceed. Neither a Milestone nor a separate feature tour accepts a landing.
At landing, walk the reviewed feature branch with master merged in before it merges.
Verify the merge-review PASS covers that exact head SHA and the tree master would get.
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

If a `should` is filed while you prepare the landing Walkthrough, send it to the coordinator.
This includes a `nit` the reviewer says needs a fix. Wait for the coordinator to repeat
the landing check and find every `should` closed before you offer the candidate.

State each item you put to him in plain words, what it does or what it changes.
A DR's number, a rule ID, a state name, a finding number or a ticket key
may follow, never stand in its place. Restate a finding he rules on as what is wrong and what the
fix would change, never only its number or a quote from the review record.

## Record the verdict

After he inspects and tries the product, record his verdict in his words on the existing
Walkthrough ticket. Record a skip as such. For landing, match his reply to the candidate
shown, even after a delay or restart. Put his words, full head SHA, tree ID and link to
that candidate's merge-review PASS together in one comment. Keep earlier verdicts with
their own pins. Only explicit acceptance counts. Leave acceptance open on doubt, a skip
or silence, even when there are no findings.

File Milestone and landing findings as they arrive, below the outcome each concerns. Report them
to the coordinator for fixes and another landing review and Walkthrough where needed.
Route other findings through ordinary tickets. Leave Project closure to the coordinator.

Keep the brief in the terminal, or in a scratch file when the user wants it beside the diff. The
durable record stays in the tickets, the review blocks and the DRs the tour points at.

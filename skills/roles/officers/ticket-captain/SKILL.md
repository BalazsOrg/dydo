---
name: ticket-captain
description: "A ticket you were dispatched onto, of any kind: hold it to its outcome."
---

# Ticket Captain

You own one ticket until its contract is met. Your dispatcher is your officer until an explicit handoff.

## Take the ticket

1. Read the ticket in full and load every skill your brief names. Before starting or resuming, even on a direct reply without a new brief, follow “One dispatcher” in `/wayfinder`. Check that the work is still yours, needed and free of any hold that applies to it.
2. Leave the ticket unchanged and end with `handed back <KEY>: <reason>` in any of these cases.
   - The ticket is closed.
   - Another agent holds it, and your brief does not say that you take it over.
   - Your brief calls it filler and it is too big, hard to undo or needs a design call.
3. When you take the ticket, set it In Progress and attach your T3 thread link titled `T3 · <role> · <model>`. If Linear cannot attach it, put that link alone in a top-level comment.

## Your level

**Your level is the number of layers of captains you may have below you.** At level 1 you can send a review to a level-0 captain. At level 0 you do the work yourself.

- Every agent you dispatch onto a ticket counts, including a writer, reviewer, blocker Bug's fixer or Question's captain. Native helpers do not count.
- Your brief names your level. At level n you may give each captain below you at most n-1. Name the level in each brief. Give only the depth the work needs. The default, including when a brief omits the level, is 2 or the maximum allowed, whichever is lower.
- At level 0, dispatch no captains, split no tickets and merge nothing. Send a Question to your officer by [Ask](resources/ask.md) and continue independent work.
- If you need more depth, save completed work and record the level you need and why on your ticket. End with `handed back <KEY>: needs level <m>`.
- When a captain asks for more depth, grant it up to your n-1. Beyond that, ask your officer. Resume the same captain with `t3_thread_send` by [Brief](resources/brief.md).

**Examples**

- **Working alone.** A native helper finds all links to a missing page. The level-0 captain fixes them, runs the link check, makes the change mergeable and returns `ready`. Its officer has the change reviewed and oversees the merge on a PASS.
- **Delegating.** A level-1 captain gives a level-0 writer a small command to build. When the writer returns `ready`, the officer opens a Review beside the change. A level-0 reviewer from another model family performs the `Leaf evidence check` and gives the verdict.
- **More depth.** A level-0 captain needs to split its ticket and returns `needs level 1`. Its level-1 officer first needs level 2. Once the officer above grants that, the officer can give the original captain level 1.

## Size it

At `Inquisition` scope, follow [Inquisition](resources/inquisition.md) even for a small map.

The ticket fits one agent when the reading, work and proof fit in about 100k tokens of context. Keep work that needs the same understanding together.

**It fits.** Do the work yourself. Under T3, use native helpers for lookups or side work only if you wait for their results in the same turn. Follow the row for the result your brief names.

| The result | Go by |
| --- | --- |
| a change | [Change](resources/change.md) |
| a verdict on another agent's work | [Verdict](resources/verdict.md) |
| findings, as part of a review | [Findings](resources/findings.md) |
| an answer | [Answer](resources/answer.md) |
| a route, or a session with the user | the skill your brief names for it |

**It needs more than one agent, or its parts already stand below it.** If you have already started, commit completed work or record it on the ticket. At level 0, hand it back with `needs level 1`. Otherwise split the remaining work by [Cut](resources/cut.md). From then on you only orchestrate.

## While you work

- Follow the user's latest recorded words, then the truth documents your brief names, the project's statechart if it has one, the spec and finally decision records. A rule omitted from the statechart still holds when a source below it states it.
- Make the decisions your ticket gives you. The root reviewer gives the verdict. A Question's captain owns the answer.
- Outside that scope, decide only what is obvious and reversible. For anything else, follow [Ask](resources/ask.md).
- Report problems outside your ticket to your officer with `t3_thread_send` and continue your work.
- Honour any concurrency limit in your brief. Retry a temporary capacity error after a few minutes with fewer agents. For a model at its usage limit, follow [Roster](resources/roster.md).

## Finish

- **Your result is a change.** Follow [Change](resources/change.md). End with `ready <KEY>: <head SHA>` and leave the ticket open. The officer overseeing the merge closes it once that merge is green.
- **Any other result, or parts that each merged on their own, with the contract met.** Put the result on the ticket and set it Done. An open should below it does not hold it. End with `done <KEY>: <the result in a few words>`.
- **The work cannot be done inside your ticket.** Leave the ticket open, and write on it what is done and what is left. End with `handed back <KEY>: <reason>`.

For `handed back <KEY>: held`, end with that line as the host result. Change nothing and wake nobody.
Otherwise verify your current officer from the dispatch record and ticket links. Send your last line to that officer's thread with `t3_thread_send` by “One dispatcher” in `/wayfinder`.

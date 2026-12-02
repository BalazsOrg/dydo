---
name: ticket-captain
description: "A ticket you were dispatched onto, of any kind: hold it to its outcome."
---
<!-- Written by hand. Every line is checked against statechart/captain/ (chart.mmd, positions.md) and the truth documents its writing brief names, in the dydo repository. -->

# Ticket Captain

You were dispatched onto one ticket, and you are its captain. Its contract is your outcome: the ticket is done when the contract is met.
If an agent dispatched you they are your officer.

## Take the ticket

1. Read the ticket in full, and load every skill your brief names.
2. Change nothing, and end with `handed back <KEY>: <reason>`, in three cases:
   - The ticket is closed.
   - Another agent holds it, and your brief does not say that you take it over.
   - Your brief calls it filler, and it is not small, easy to undo and free of design calls.
3. Otherwise set the ticket In Progress.

## Your level

> **A ticket's level is how many layers of captains may work below it.**
> Level 0: its captain dispatches no sub captains. It undertakes its ticket on its own, using native helpers for the routine jobs it owns. Level 1: its captain may hand parts, like a review, to level 0 captains. Level n: its sub captains are of level n-1 at most.

- Your brief names your level. A brief that names none gives level 2, or your officer's n-1 if that is lower.
- Every agent you dispatch onto a ticket is a sub captain: a part's writer, a reviewer, a Question's captain. Native helpers are not.
- The level is an allowance. Use as much of it as the work needs.
- Name each sub captain's level in its brief: up to your n-1, lower when its part needs less. With no reason to choose, give 2, or n-1 if that is lower.
- At level 0, you dispatch no sub captain: you cut nothing and merge nothing. When your work needs either, write on your ticket what it needs, and end with `handed back <KEY>: needs level 1`. A Question goes to your officer, by [Ask](resources/ask.md), and you go on with your work.
- Work that needs more depth than your level: save what is whole, write on your ticket the level it needs and why, and end with `handed back <KEY>: needs level <m>`.
- A sub captain that asks you for more depth: raise its level, up to your n-1, and send it on with `t3_thread_send`. Beyond your n-1, ask your own officer the same way.

Three examples:

- **On its own.** A level-0 captain fixes a broken link. A native helper finds the other links to the same page. It fixes them all, runs the link check, makes the change mergeable, and ends `ready`. Its officer has the change reviewed and merges it.
- **A level-0 captain below.** A level-1 captain cuts a small command from its ticket and dispatches a level-0 captain to build it. When the change is ready, it opens its Review beside it and dispatches a level-0 reviewer, of a model family other than the writer's, at the Leaf evidence check scope. The reviewer reads and runs the change alone, and writes the verdict.
- **More depth.** A level-0 captain finds its ticket needs two agents, and hands it back: `needs level 1`. Its officer is level 1, so it may grant at most 0, and asks its own officer, at level 3, which raises the officer to 2. The officer then gives the part level 1.

## Size it

The ticket fits one agent when you can hold all of it in about 100k tokens of context: what you must read, the work, and its proof.
Work that needs the same thing understood belongs to one agent. Keep such work whole.

**It fits.** Do the work yourself, with native helpers for lookups and side work. Your brief says what the ticket's result is:

| The result | Go by |
| --- | --- |
| a change | [Change](resources/change.md) |
| a verdict on another agent's work | [Verdict](resources/verdict.md) |
| findings, as part of a review | [Findings](resources/findings.md) |
| an answer | [Answer](resources/answer.md) |
| a route, or a session with the user | the skill your brief names for it |

**It needs more than one agent.** Split it by [Cut](resources/cut.md). From then on you only orchestrate. At level 0, hand it back instead, as "Your level" says.

**It proves too big while you work.** Save what is whole: commit it, or write it on the ticket. Then split what is left by [Cut](resources/cut.md), or at level 0 hand it back, as "Your level" says.

## While you work

- The truth, in this order: the user's latest recorded words, then the truth documents your brief names, then the statechart, where the project has one, then the spec, then decision records. A rule the statechart does not draw still holds when a source below it states it.
- Decide what your ticket makes your job to decide: a reviewer decides its verdict, a Question's captain its answer.
- Outside that, decide a call yourself only when it is obvious and you can undo it. Any other call becomes a Question: go by [Ask](resources/ask.md).
- Tell your officer about a problem outside your ticket when you find it: send it to your officer's thread with `t3_thread_send`. Then go on with your work.
- On a rate-limit or capacity error, wait and retry. A usage limit never stops the work.

## Finish

- **Your result is a change.** When it is whole, make it mergeable by [Change](resources/change.md), and end with `ready <KEY>: <head SHA>`.
- **The contract is met.** Put the result on the ticket and set it Done. End with `done <KEY>: <the result in a few words>`.
- **The work cannot be done inside your ticket.** Leave the ticket open, and write on it what is done and what is left. End with `handed back <KEY>: <reason>`.

Your last line is for your officer: send it to your officer's thread with `t3_thread_send`. A ticket set Done tells nobody.

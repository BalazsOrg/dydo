---
area: general
type: reference
---

# dydo: the core

Every line here comes from Balazs's recorded words. Every skill file is checked against this page, together with the statechart.

This page serves the dydo 4.0.0 Project (P-DYD-51) and retires when that Project lands; the Project's landing ticket lists the citations of this page to repoint before it goes.

## The truth, in order

The [Axioms](law/dydo/axioms.md) and principles (the `dydo-principles` skill, `skills/engineering/dydo-principles/SKILL.md`) are always a good source. When records disagree, this order wins:

1. His latest recorded words: grilling transcripts and DECIDED comments. When two of his records conflict, the later one wins.
2. The Project's spec.
3. The decision records.

A stale record is a weed. When you find one that a later record contradicts, fix or retire it in the same piece of work.

## A ticket

- A ticket is one thing, done exceptionally. Its holder owns its outcome, and it is done when its contract is met.
- A ticket is the right size when one agent can hold it: about 100k tokens of context. Work that needs the same thing understood belongs to one agent.
- Every agent dispatched onto a ticket is its captain. It either does the work itself, with native helpers, or splits the ticket and only orchestrates.
- A captain that cannot see the route to the spec finds it one manageable part at a time. It does not cut the whole at once.

## A ticket's level

> **A ticket's level is how many layers of captains may work below it.**
> Level 0: its captain dispatches no sub captains. It undertakes its ticket on its own, using native helpers for the routine jobs it owns. Level 1: its captain may hand parts, like a review, to level 0 captains. Level n: its sub captains are of level n-1 at most.

- Every captain counts toward the level, a reviewer and a fix holder included. Native helpers never do.
- A level is an allowance, not a requirement to use it up. A captain chooses each child's level when it dispatches it, up to n-1. A child dispatched without a named level gets 2, or n-1 if that is lower.
- A child that needs more depth asks its owner for an extension. The owner may raise it, never past its own n-1; beyond that, the request goes up the chain.
- A review is a ticket like any other. Its scope (Leaf evidence check, Ticket review, Feature / Milestone, Inquisition) is what it judges; each scope has a minimum level: 0, 0, 1 and 2, and an Inquisition gets 3 when the work is big.
- A level-0 review goes to a model family other than the author's.

## Who decides what

- An agent decides what its ticket makes its job to decide: a reviewer its verdict, a Wayfinding captain the cut, a Question captain its answer.
- Outside its job, a captain decides only obvious, reversible calls. For any other call it first looks for the answer where it may already be written. Failing that, the call becomes a Question: a sub-ticket of the raiser's ticket. A raiser at level 1 or more opens it and dispatches a fresh captain onto it. A level-0 raiser sends it to its officer and goes on with its work; the officer opens it, writes the answer there when it knows it, and otherwise dispatches a fresh captain onto it. Only a call nothing written answers reaches Balazs, passed up one officer at a time.
- The coordinator decides mechanically only: it sequences, restarts dead lanes, paces merges and opens the tickets the plan names. It makes no judgement calls.
- An agent verifies its own work wherever it can: it runs it, drives it, shows the receipts. It never judges its own work: the verdict is another agent's.
- Balazs decides: anything one-way (a merge that a revert cannot undo), release tags, the model roster, and every call that is his to make. An agent brings him a question with every option, each option's trade-off, and its recommendation.

## Review severities

- A **blocker** is a problem so bad that it needs fixing now.
- A **should** is a problem that needs a fix, but the fix can wait. It may be better fixed with other work, or a later refactor may solve it.
- A **nit** is an observation that gets a ruling. It may need no fix at all.

A review's verdict is FAIL when it has at least one blocker. A verdict is not reviewed again.

## How the process must feel

- Mechanical: easy to follow, hard to get wrong, and when it does go wrong it heals itself or does little harm.
- Each agent gets only the skills and context its position needs. The dispatching agent names those skills in the brief.
- Review where it has high impact: early enough that wrong work is not built on, late enough that the system can be observed.
- A problem outside your ticket goes to your officer. What matters is that it surfaces.
- The work never stops for usage limits.

## The statechart

The statechart is the digital twin of the process the role skills describe. It is written by hand. Every skill file is checked against it, and it shows exactly who sees what: which skills and context each position gets.

The chart for a captain and its ticket is in `statechart/captain/`, read from the repository root: `chart.mmd` is the chart, and `positions.md` beside it says who sees what.

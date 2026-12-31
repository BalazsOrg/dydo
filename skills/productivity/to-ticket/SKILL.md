---
name: to-ticket
description: Break a plan, spec, or this conversation into pickable Linear tickets, tracer-bullet slices wired with native blocking relations. Load only when the user asks.
---

# To Ticket

Break a plan, spec, or conversation into a set of **tickets**: tracer-bullet vertical slices, each declaring the tickets that **block** it.

The tracker is Linear. From the repository root, read the Ticket labels and Tickets sections of `dydo/reference/linear-workspace-standard.md`: they own the vocabulary and the place of each ticket.

Every ticket carries exactly one Type:

- `Feature`: add, improve, refactor or document; an outcome to build.
- `Bug`: restore intended behaviour.
- `Review`: a verdict or findings on another agent's work, at one Scope: `Leaf evidence check`, `Ticket review`, `Feature / Milestone` or `Inquisition`. An Inquisition is one round of audit of the integrated feature, area by area through Read, Break and Drive; its parts are Reviews.
- `Enablement`: access, environment, credentials or material other work needs.
- `Prototype`: a design question raised to fidelity the user can react to.
- `Question`: one prepared, discrete question whose answer blocks named work.
- `Research`: a factual answer whose investigation needs its own owner, status or evidence.
- `Grilling`: a tree of intent or specification choices resolved with the user.
- `Walkthrough`: the user walks the product as it stands, at a Milestone or the landing.
- `Wayfinding`: fog in a map or a ticket, charted until the next route is in sight.

A Review carries exactly one Scope label beside its Type. A part carries its parent's Type, and no Type names a step of the work: a merge is part of its change, and a review blocker is a `Bug` under the ticket the Review judged, never under the Review.

Every Type a captain holds also carries one Mode: `AFK`, the captain reaches reviewed completion without a live conversation; `HITL`, the user and the captain work the ticket together in its own top-level thread.

## Must-Reads

For Exact gates, start with `dydo/guides/testing-strategy.md` at the repository root.
Look for “Feature proof and gate placement” and “Evidence and inherited failures”.
Whatever the heading, cite the authoritative local source and passage establishing each applicable requirement.
Record and return each missing fact or conflict to the responsible captain.
Keep dependent proof outstanding.
Continue independent work under all gates and safety rules.

## Process

### 1. Gather context

Read the supplied intent and relevant references; fetch comments only for a named missing fact.
For shared behavior or decisions needing one current anchor, read
`dydo/reference/feature-spec-convention.md` from the repository root
and use the map holder's chosen anchor: the governing spec or one of its linked feature specs. Read its relevant
sections and derive the affected outcomes and acceptance criteria from them. If a needed anchor is
missing, return that gap to the map holder before publishing affected delivery tickets. Atomic intent
stays in its ticket.

### 2. Explore the codebase (optional)

If you have not already explored the codebase, do so to understand the current state of the code. Ticket titles and descriptions should use the project's domain glossary vocabulary, and respect Decision Records in the area you're touching.

Look for opportunities to prefactor the code to make the implementation easier. "Make the change easy, then make the easy change."

### 3. Draft vertical slices

Break the work into **tracer bullet** tickets.

<vertical-slice-rules>

- Each slice cuts a narrow but COMPLETE path through every layer (schema, API, UI, tests): vertical, NOT a horizontal slice of one layer
- A completed slice is demoable or verifiable on its own
- Each slice is sized to fit in a single fresh context window
- Any prefactoring should be done first

</vertical-slice-rules>

In a Project, only its outcomes stand at the top level. Every slice goes below one. Group outcomes into a few meaningful Milestones, walking skeleton first and landing last, each with its Walkthrough. Apply the walking skeleton's blocking rule in “Tickets”.

Give each ticket its Type, its Mode where a captain holds the Type, and its **blocking edges**: the other tickets that must complete before it can start. A ticket with no blockers can start immediately.

**Wide refactors are the exception to vertical slicing.** A **wide refactor** is one mechanical change (rename a column, retype a shared symbol) whose **blast radius** fans across the whole codebase, so a single edit breaks thousands of call sites at once and no vertical slice can land green. Don't force it into a tracer bullet; sequence it as **expand–contract**. First expand: add the new form beside the old so nothing breaks. Then migrate the call sites over in batches sized by blast radius (per package, per directory), each batch its own ticket blocked by the expand, keeping CI green batch to batch because the old form still exists. Finally contract: delete the old form once no caller remains, in a ticket blocked by every migrate batch. Regroup any batch that cannot pass alone until each batch does.

### 4. Quiz the user

Present the proposed breakdown as a numbered list. For each ticket, show:

- **Title**: short descriptive name
- **Type and Mode**
- **Parent** and **Milestone**, in a Project: the outcome it serves, and the Milestone of that outcome
- **Blocked by**: which other tickets (if any) must complete first
- **What it delivers**: the end-to-end behaviour this ticket makes work

Ask the user:

- Does the granularity feel right? (too coarse / too fine)
- Are the blocking edges correct: does each ticket only depend on tickets that genuinely gate it?
- Should any tickets be merged or split further?

Iterate until the user approves the breakdown.

### 5. Publish the tickets to Linear

Publish one ticket per approved slice in dependency order (blockers first), so each ticket's blocking edges can reference real keys, and wire every edge as Linear's native blocked-by relation. Each slice is a native sub-ticket of one parent: the source, when that is a ticket; otherwise, in a Project, the outcome it serves. Publish the outcomes and Walkthroughs the Project still lacks first. Two exceptions. A Bug found by a Review goes under the ticket that Review judged, never under the Review. A Review of a ticket's work is not published here: the work's officer opens it beside that work when it dispatches the reviewer, and a sub-review goes under its Review, with its Review's Scope. Create each ticket in `Todo` unless a status rule says otherwise, unassigned, with its Type label, its Scope label on a Review, its Mode label where a captain holds the Type, its Milestone in a Project, and settled owned paths: pickable by construction once in `Todo`.

The coordinator opens the root Review at Inquisition scope, under the landing.
For the first round only, that Review starts in `Backlog` if unconfirmed.
The user confirms it by moving it to `Todo`.

Set priority, per the standard's Priority section in `dydo/reference/linear-workspace-standard.md`, on each HITL ticket it creates; leave every AFK ticket, an AFK `Question` included, without one.

Work the **frontier**: the open, unblocked, unassigned map tickets, as `dydo/reference/dydo-glossary.md` defines it. For a purely linear chain that means top to bottom.

Do NOT close or modify any parent ticket.

The `ticket-captain` that claims a ticket sharpens its contract, and asks a Question, or for a Grilling when the work is complex.

<ticket-template>

## Parent

The parent ticket's title followed by its key, such as `Checkout redesign (ABC-12)`, so the ticket says what it belongs to without a click (if the ticket is created as a sub-ticket, otherwise omit this section).

## Outcome

The end-to-end behaviour this ticket makes work, from the user's perspective, not layer-by-layer implementation.

- [ ] Acceptance criterion 1
- [ ] Acceptance criterion 2

## Spec

The sections of the governing spec, or of one of its linked feature specs, that this ticket
implements, quoted and linked, when applicable; otherwise omit. The frozen quote replaces pinning a
commit.

## Owned paths

The paths this ticket may change, once settled.

## Exact gates

List supported project commands, selection of own and reached features, test levels and prerequisites.
Separate each commit's own proof from final Heavy and required integration and release gates.
State when evidence reuse is allowed and how to handle failures, including inherited failures.
Name missing support and any active gates needing explicit reconciliation.

## Base branch

The branch it starts from: the Project's feature branch, or the default branch for an atomic ticket.

</ticket-template>

The blocking edges live only as native relations, so the description repeats none of them.

Name paths only as settled owned paths, and avoid code snippets: they go stale fast. Exception: if a prototype produced a snippet that encodes a decision more precisely than prose can (state machine, reducer, schema, type shape), inline it and note briefly that it came from a prototype. Trim to the decision-rich parts, not a working demo, just the important bits.

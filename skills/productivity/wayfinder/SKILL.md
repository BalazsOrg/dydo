---
name: wayfinder
description: Fog in a Project map or inside one ticket. Chart the visible route as Wayfinding Tickets and resolve them one at a time until the destination is reached.
---

# Wayfinder

The destination is known, but the route is wrapped in **fog**. Wayfinding finds that route; it does
not charge at the destination. The map holds the low-resolution view, and its **Wayfinding Tickets**
clear one part of the route at a time.

The **map holder** charts and grills. A Project's map holder is two agents: its coordinator, which
keeps the work on track mechanically, and a ticket captain on a Wayfinding ticket, which loads this
skill and does the deciding (H4, S14, S15; DYD-1195 b46e8343). The coordinator only sequences what
the Wayfinding captain files. A Ticket Captain may chart local fog inside one approved delivery outcome.

For a communication protocol, from the repository root read only the Communication and evidence section in `dydo/reference/linear-workspace-standard.md`, not the whole workspace standard.

## Chart as you go

Wayfinder advances large work one manageable step at a time.
Ticket Captains deliver clear Tasks; Wayfinding Tickets clear the fog blocking what comes next.
Defer later decisions until delivery reveals the facts they need.
The map is complete at the destination, with no open Tasks or unresolved fog.

## Refer by name

In everything the user reads, name every Project and ticket by its title, with its Linear key and URL
inside that name. Titles scan; walls of bare keys do not.

## The map

At Project scale, the Linear Project description is the whole map at low resolution. It indexes; each
Wayfinding Ticket stores its own context and resolution. Link shared feature anchors following
`dydo/reference/feature-spec-convention.md`, read from the repository root when creating or changing one.
Open tickets are found through Linear queries.

```markdown
**Map holder:** <the coordinator, and the captain on the current Wayfinding ticket; rewritten when either changes>

## Destination

<what will exist or work differently when this Project is complete; one or two lines>

## Notes

<domain, methods each session should reach for, standing preferences>

## Resolutions so far

- [<closed ticket title and key>](Linear URL): <one-line gist of the resolution>

## Not yet specified

<in-scope fog you cannot ticket yet ("Fog of war"); it graduates as the frontier advances>

## Out of scope

<work ruled beyond the destination ("Out of scope"); closed, never graduates>
```

At delivery scale, the parent Task is the local map. Record local fog and its resolution
on a direct Wayfinding Sub-ticket. Escalate effects on other tickets, shared contracts
or the Project map to the Project's map holder.

**Level 0.** Open no tickets and dispatch no subcaptains. Pass needs to your officer
by Ask in `/ticket-captain`. Link the keys your officer returns.

## Tickets

The map contains both Tasks and Wayfinding Tickets. Tasks are the route someone builds; a Ticket
Captain owns each one end to end. Wayfinding Tickets clear the fog around that route.

Each ticket has a name, Linear key and URL. Its body gives one session's outcome
and a level by “Your level” in `/ticket-captain`.
Use Linear's native dependencies. The **frontier** is open, unassigned work ready to start.

**Holds.** At selection, immediately before claim or dispatch and on every resume, re-read the
Linear ticket and, for reviews, the ticket judged. Skip work under any applicable hold by “One dispatcher”.
Check readiness by [Waiting work](resources/waiting-work.md), even for `pickable` tickets.
Before pickup check for held returns and unfinished recovery, even in Todo. Leave both to the immediate officer by
“One dispatcher” and “Recover a ticket” in `/coordinator`. If you cannot load that skill, read only that
section of `skills/roles/officers/coordinator/SKILL.md` from the repository root.

Claim an eligible ticket by assignment before starting work.

The resolution is recorded as a named evidence comment using the `DECIDED` form in the communication
protocol. Assets created while resolving a ticket are linked from it, not pasted in.

For the Project's map holder, contracts are tickets under the Project; for a captain they are
Sub-tickets under its ticket. The same Types, statuses and chain hold. The captain specifies its parent before naming
disjoint parallel lanes; no ticket stands for a merge, and its officer merges each lane on a PASS.
The standard owns the full Type set and status/priority rules: from the repository root, read
`dydo/reference/linear-workspace-standard.md`.

## Ticket Types

Each captain-held ticket is **AFK** (agent alone) or **HITL** (human in the loop).
Only a live exchange resolves HITL work. Never answer for the user.

- **Task** (HITL or AFK): the role a captain-held ticket plays on the map, as the standard defines
  it. Its Ticket Captain, and the captains it dispatches, carry it through its contract, production,
  review, and its merge.
- **Research**: When authoritative sources can settle a fact, the map holder sends a fresh
  `/ticket-captain` by “One dispatcher” to answer it by `/research`.
  At level 0 pass the need to your officer by Ask instead.
- **Prototype** (HITL): Raise the fidelity of the discussion by making a cheap, rough, concrete
  artifact to react to (throwaway UI or logic code) by calling the Skill tool with "prototype". Links
  the prototype as an asset. Use when "how should it look" or "how should it behave" is the key
  question.
- **Grilling**: Conversation. The default case. Its envoy loads `/grilling` and `/domain-modeling`.
- **Question**: one call. Label it `research` (AFK) or `his-call` (HITL). Follow [Question stages](resources/questions.md)
  at opening, research and handoff, including level 0. Old `council` tickets are for recovery only.
- **Enablement** (HITL or AFK): supply the access, environment, credentials or material
  other work needs. The work waits until the need is met.

Name `/wizard` in every Enablement brief. The captain works alone where it can (AFK) and uses
`/wizard` only for setup the user runs in a top-level HITL session. For permission, follow “One dispatcher”.
Prototype also has a captain. Record completed Enablement work on its ticket with the facts
later tickets need, such as credentials location, new URLs and row counts.

Above level 0, dispatch AFK captains by “One dispatcher” within your authority.

**HITL queue.** Check [council readiness](resources/council-readiness.md) for `his-call`.
Pass eligible `his-call` Questions, Grillings, Walkthroughs and HITL Wayfinding and
Enablement tickets to the Project coordinator's queue by existing key. Only the coordinator
reserves its one turn and dispatches a fresh envoy by “4. Route out every judgement”
in `/coordinator`, including `/co-thinker` for `his-call`.

## Fog of war

The map is _deliberately_ incomplete: don't chart what you can't yet see. Beyond the live tickets lies
the **fog of war**: the dim view of decisions and investigations you can tell are coming but can't yet
pin down, because they hang on questions still open. Resolving a ticket clears the fog ahead of it,
graduating whatever's now specifiable into fresh tickets, one at a time, until the way to the
destination is clear and no tickets remain.

The map's **Not yet specified** section is where that dim view is written down: the suspected
question, the area to revisit later. It's the undiscovered frontier _toward_ the destination:
everything here is in scope, just not sharp enough to become a ticket. Write as loosely or as fully
as the view allows; it doubles as a signpost for collaborators reading where the effort is headed.

**Fog or ticket?** The test is whether you can state the question precisely now, _not_ whether you can
answer it now.

- **Ticket when** the question is already sharp, even if it's blocked and you can't act on it yet.
- **Not yet specified when** you can't yet phrase it that sharply. Don't pre-slice the fog into
  ticket-sized pieces: it's coarser than a ticket, and one patch may graduate into several tickets, or
  none, once the frontier reaches it.

**Not yet specified** excludes what is already resolved (Resolutions so far), what is already a live
ticket, and what is out of scope.

## Who decides

Check each item at intake and before asking or forwarding, even after preparation.

1. Check the user's latest recorded words, the brief's truth documents, statechart, spec and
   decision records in order. Verify Question answers by “One dispatcher”. Apply and cite the first
   answer that settles the call.
2. Route another agent's work to that agent. Within your authority settle reversible calls with one clear answer.
   For competing options with trade-offs require [preparation](resources/chair.md) before asking.
   Independent reviewers rule on findings, including nits. If none owns an unruled finding,
   ask the officer for a review of that finding alone.
3. If the call stays open and no agent owns it, finish this sentence privately before asking the user.
   “Only the user can decide this because…”
   Name the consequence only they can accept or the authority reserved to them.
   If you cannot, keep the work with the agents. For permissions, follow “One dispatcher”.
4. Say what each item means in plain words before its identifier. For a choice, explain what
   changes, the credible alternatives and their costs, and which you recommend and why.

## One dispatcher

Apply “Holds” and recheck scope, owner and work before asking, acting or resuming, even after
delays or restarts. Record only non-sensitive references.

At startup and on every wake, first reconcile [launches and wakes](resources/dispatch.md),
[deliveries](resources/delivery.md) and [liveness findings](resources/findings.md),
including past handoffs with no outcome, even with no new message or survey finding.

**Held returns come first.** Handle `handed back <KEY>: held` before the ordinary Wait and Ask
branches, including an unanswered Question. Preserve the assignment and thread. Skip the held
work without recutting, replacing, resetting or escalating it. Continue unaffected work.

On each wake and before pickup check the ticket, dispatch record and host for held returns,
even without a finding or claim. Match the original launch. A held return does not count as a stop.
After all applicable holds are validly released the immediate officer follows [Dispatch](resources/dispatch.md).
Check results below, follow active work or resume the same assignment if still needed.
Leave uncertain work pending. Skip ordinary handback even if release preceded the reply.

Before Wait, Ask or using any answer, follow [Question returns](resources/question-return.md).
Stop for answers with unverified FAIL evidence. On receipt, release, transfer, restart and every wake reconcile
[Questions](resources/questions.md) and [Enablements](resources/waiting-work.md) by member,
even in closed wrappers or without a message.

**Sender.** Use [Dispatch](resources/dispatch.md) for permissions, launches and wakes,
[Delivery](resources/delivery.md) for results and [Liveness findings](resources/findings.md) for handoffs.
Name each Question's stage. Include this in research briefs and wakes, even old council resumes.

> Read `skills/productivity/wayfinder/resources/questions.md` from the repository root.
> Prepare trade-offs by “As council chair”. At level 0 open no tickets, send no subcaptains
> and pass remaining calls and evidence to your officer by Ask.

Copy the whole block below into every `/ticket-captain` brief and explicit wake, including
leaves, replacements, same-thread resumes with old briefs and level raises. Give the dispatch
reference, Project, ticket and scope. For a review name the judged ticket, candidate, round and role.

> Re-read your Linear ticket before pickup, on every wake (late reply, restart or level raise
> included) and before assignment, work, sends or status and record changes.
> Reviewers also re-read the ticket judged each time. Apply only holds covering your work.
> An activation-only hold allows source review. Each applicable hold lasts until its authorised
> owner records release there after its condition is met. While held, do no work, change
> nothing and return `handed back <KEY>: held` to your officer.
>
> Before pickup and on every wake, verify your current ownership and scope against Linear and
> the host. Check pending, active and completed work for this Project, ticket and candidate.
> For a wrapper, match each assigned member and need. Prior reports cover only handled needs.
> Across Reviews match Project, ticket judged, candidate, round and role. Identify your own
> accepted assignment by its reference. Continue it only if still yours and needed. A different
> required role is separate work. If superseded, already done, duplicated or uncertain, stop
> and report to your officer without repeating work or delivery.
> Before Wait, Ask or using any answer follow “One dispatcher” in `/wayfinder`,
> even as a leaf on restart without a new brief. Stop for answers with unverified FAIL evidence.
> Check Waiting work there before pickup, on each wake and before continuing after Wait or Ask.
> If you oversee parts, reconcile wakes, findings and results there on receipt, startup and every wake.

## Discovery before Question

Apply “Who decides” first. Check the plan, documentation, standards, code, tests and prior answers.
Use Research, Prototype, Grilling, or Enablement where they can clear the fog.

Route remaining calls by “Ticket Types”. At level 0 use Ask.

Fog can surface through several hands:

| Found by | Recording path |
|---|---|
| Project's map holder | create and wire it while charting, or as delivery clears Project fog |
| A native helper | return it to the captain that started it |
| Ticket Captain | at level 0 use Ask, otherwise create a local Sub-ticket or pass Project needs up to the coordinator by “Ticket Types” |

An answer graduates to a Decision Record only when it is hard to reverse, surprising later, and the
result of a real trade-off. The ticket carries the question and its working resolution; the Decision
Record carries the durable decision. Link them rather than copying them.

## Out of scope

Fog only ever gathers _toward_ the destination. The destination fixes the scope, so work beyond it is
**out of scope**: it isn't fog, and it doesn't belong in **Not yet specified**. It gets its own
**Out of scope** section on the map: work you've consciously ruled out of _this_ effort. Scope, not
sharpness, lands it here.

Out-of-scope work never graduates (the frontier stops at the destination), so it returns only if the
destination is redrawn, and then as a fresh effort, not a resumption.

Ruling something out of scope is a scoping act, not a step on the route. When a ticket that already
exists turns out to sit past the destination (mis-scoped while charting, or exposed by a resolution),
mark it `Canceled` and leave one line in the **Out of scope** section: the gist plus why it's out of
scope, linking the ticket. It stays out of **Resolutions so far**, which records the route actually
walked; a scope boundary isn't a step on it.

## Invocation

Two modes. Either way, a session the user drives never resolves more than one Wayfinding Ticket,
with the exception of Research Tickets: one ticket is sized to one session. Tasks may run concurrently under separate Ticket Captains.

### Chart the map

Charting starts from a Linear Project and a loose destination.

1. **Name the destination.** Use `grilling` and `domain-modeling` to pin down what this map is
   finding its way to: the spec, Decision Record, or change. The destination fixes the scope, so it
   is settled first.
2. **Map the frontier.** Grill again, **breadth-first** this time: fan out across the whole space
   rather than deep on any one thread, surfacing the open questions and the first steps takeable now.
   **If this surfaces no fog** (the way to the destination is already clear, the whole journey small
   enough for one session), no map is needed.
3. **Write the map:** Destination and Notes filled in, Resolutions so far empty, the fog sketched into
   **Not yet specified**. A Project's own spec is its `Spec: <Project>` Linear document (S14); this step covers feature specs inside it. For shared behavior or decisions needing one current anchor, choose
   the governing spec or one of its linked feature specs, creating a feature spec where needed under
   `dydo/reference/feature-spec-convention.md`. Commit a new spec under the map holder's custody and
   make that commit reachable to recipients before relying on its Project-map link; otherwise record
   the anchor as unresolved. Atomic intent stays in its ticket.
   A spec you write or refine may get one scout pass, when its risk is worth it, and never a
   second (R4). A native helper runs it with the helper prompt under “Native helpers” in
   `/research` (`skills/engineering/research/SKILL.md`), the whole of it, the spec as its source and
   "which choices does this spec leave open to the agent who must build it?" as its question. One
   difference: it returns each open choice as a Question, with the options it sees and its
   citation, and never PASS or FAIL. Answer or escalate each Question like any
   other fog.
4. **Create the tickets you can specify now** (at level 0 use Ask), then wire blocking
   edges in a **second pass** (tickets need keys before they can reference each other). Derive affected
   Tasks from the anchor's relevant sections and link those sections in their bounded contracts. Wiring sorts
   them into the frontier and the blocked; everything you cannot yet specify stays in the fog. At
   Project scale, group the Tasks into the Project's Milestones in Linear: few and meaningful, the
   walking skeleton first, the landing last.
5. **Dispatch the Research captains.** Skip this step at level 0. Apply “One dispatcher” to each new `Todo` Research Ticket
   on the frontier. Skip held tickets. Dispatch a fresh `/ticket-captain` per eligible ticket in
   parallel by `delegate_task`. Each records its cited answer on its ticket.
6. Stop: charting is one session's work; it resolves nothing itself.

### Work through the map

1. Start with the **map** of the Project or parent delivery ticket.
2. Apply “Holds” within your brief. If a ticket was named, consider only that ticket. Stop if it is held or otherwise ineligible.
   With none named, take the first eligible, pickable `Todo` frontier ticket in scope.
   Skip ineligible tickets even after selection. Stop if none qualify.
   At level 0, pass dispatch needs to your officer by Ask. Otherwise route envoy jobs by
   “HITL queue”. After either handoff, stop for a named job or continue in scope.
   For other captain-held work apply “One dispatcher” and follow “Ticket Types”. Its captain claims it.
3. Resolve a Wayfinding Ticket. **Zoom as needed**: fetch the full body of any related or closed ticket
   on demand; use whichever methods the `## Notes` block names. Follow the ticket Type above.
4. Record the resolution when the Type's outcome is reached: post the answer as a **resolution
   comment**, mark the ticket `Done`, and
   append a context pointer to the map's Resolutions so far. For local fog, link the resolution from
   the parent delivery ticket instead; the record is the whole report.
5. Add newly surfaced tickets. At level 0 use Ask. Otherwise create then wire them,
   putting each Project Task in its Milestone. Graduate any fog the answer has made specifiable,
   clearing each graduated patch from **Not yet specified** so it lives only as its new ticket. If the
   answer reveals that a ticket sits beyond the destination, rule it out of scope. If the resolution
   invalidates other parts of the map, update or cancel those tickets.

Re-read Linear before every map mutation.

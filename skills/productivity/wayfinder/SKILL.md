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

At delivery scale, the parent Task is the local map; the Project's map holder should already have
cleared most of its fog. If delivery reveals more, the Captain creates a direct Wayfinding Sub-ticket
and records its resolution on it. Anything that could affect another ticket, a shared
contract, or the Project map is escalated to the Project's map holder instead.

## Tickets

The map contains both Tasks and Wayfinding Tickets. Tasks are the route someone builds; a Ticket
Captain owns each one end to end. Wayfinding Tickets clear the fog around that route.

Each ticket has a name, Linear key, and URL. Its body carries one outcome sized to one agent session, and its level, as "Your level" in the
`ticket-captain` skill defines it.
Use Linear's native dependencies. A ticket is **unblocked** when all its blockers are closed.
Open, unblocked, unassigned tickets form the **frontier**.

**Holds.** Re-read the Linear ticket at selection, immediately before claim or dispatch and on every resume.
Skip held work until the authorised owner of each hold records its release there after its condition is met.

Claim an eligible ticket by assignment before starting work.

The resolution is recorded as a named evidence comment using the `DECIDED` form in the communication
protocol. Assets created while resolving a ticket are linked from it, not pasted in.

For the Project's map holder, contracts are tickets under the Project; for a captain they are
Sub-tickets under its ticket. The same Types, statuses and chain hold. The captain specifies its parent before naming
disjoint parallel lanes; no ticket stands for a merge, and its officer merges each lane on a PASS.
The standard owns the full Type set and status/priority rules: from the repository root, read
`dydo/reference/linear-workspace-standard.md`.

## Ticket Types

Every captain-held ticket carries Mode **HITL** (human in the loop, worked _with_ a human who speaks for themselves)
or **AFK**, driven by the agent alone. A HITL ticket only resolves through that live exchange; the
agent never stands in for the user's side of it (a grilling agent that answers its own questions has
broken this).

- **Task** (HITL or AFK): the role a captain-held ticket plays on the map, as the standard defines
  it. Its Ticket Captain, and the captains it dispatches, carry it through its contract, production,
  review, and its merge.
- **Research**: When authoritative sources can settle a fact, the map holder sends a fresh
  `/ticket-captain` by “One dispatcher” to answer it by its Research resource.
  At level 0 pass the need to your officer by Ask instead.
- **Prototype** (HITL): Raise the fidelity of the discussion by making a cheap, rough, concrete
  artifact to react to (throwaway UI or logic code) by calling the Skill tool with "prototype". Links
  the prototype as an asset. Use when "how should it look" or "how should it behave" is the key
  question.
- **Grilling**: Conversation. The default case. Always call the Skill tool twice, for
  "grilling" and "domain-modeling".
- **Question** (Mode set by its stage): one open call. Whoever opens it sets its stage label:
  `research` or `council` (AFK), or `his-call` (HITL) (H23).
  - A need passed up opens at stage `research`, held by a fresh ticket captain who researches it
    first by its Research resource (H16, H23).
  - After the research, its captain answers it, or opens a child Question (L18):
    - a `council` child, an AFK Question whose captain convenes `/council` to decide the call or
      prepare it for the user (L23);
    - a `his-call` child for the coordinator's HITL queue only if “Who decides” leaves the call to the user.
- **Enablement** (HITL or AFK): the access, environment, credentials or material other work needs,
  as the standard defines it: nothing to decide, prototype, or research, but the work is blocked
  until it is done. Signing up for a service so its API can be judged, provisioning access, moving
  data so its shape can be seen. This is the one Wayfinding type that _does_ rather than decides.

Name `/wizard` in every Enablement brief. The captain works alone where it can (AFK) and uses
`/wizard` only for setup the user runs in a top-level HITL session. For permission, follow “One dispatcher”.
Prototype also has a captain. By “One dispatcher”, give each Grilling a fresh captain and each
Question a fresh captain at its stage (H15, H16, H22). Enablement ends when the work is done.
Its answer records the work and facts later tickets need (credentials location, new URLs, row counts).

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

When a need arrives and again before asking or forwarding it, check each item, even a prepared Question.

1. Look up the answer in order. Check the user's latest recorded words, the truth documents in the brief,
   the statechart, the spec and the decision records. Apply the first answer that settles the call and cite it.
2. Route another agent's work to that agent. Settle routine, reversible choices within your authority.
   An independent reviewer rules on findings, including nits. If a finding needs a ruling and has no
   reviewer, ask the officer to arrange a review of that finding alone.
3. If the call stays open and no agent owns it, finish this sentence privately before asking the user.
   “Only the user can decide this because…”
   Name the consequence only they can accept or the authority reserved to them.
   If you cannot, keep the work with the agents. For permissions, follow “One dispatcher”.
4. Say what each item means in plain words before its identifier. For a choice, explain what
   changes, the credible alternatives and their costs, and which you recommend and why.

## One dispatcher

For dispatches and restricted actions, apply “Holds” to each ticket. Recheck scope, ownership and work
before asking, acting or resuming, including late replies and restarts. Record only non-sensitive references.

Copy this into every `/ticket-captain` brief, including leaves.

> Before pickup, assignment or status change and on every resume, re-read your Linear ticket.
> Each hold lasts until its authorised owner records release there after its condition is met.
> While held, do no work, change nothing and return `handed back <KEY>: held` to your officer.

1. Confirm one owner. An authorised parent keeps the dispatch unless it explicitly hands it off.
   A native child cannot use `delegate_task`. On `parent_not_active`, it reports the need to its dispatcher.
   Failure alone warrants neither a permission request nor a retry.
2. Check the ticket and host for pending, active and completed work on this Project, ticket and candidate.
   Match reviews by Project, ticket judged, candidate, round and reviewer role across Review tickets.
   Each distinct required role gets its own dispatch.
3. If another agent owns the action, link to its work or request. If neither exists, notify the owner. Stop there.
4. As owner, follow active work and reconcile completed results below. Look up a pending launch by its
   reference even if the reply never arrived. Record and reuse an accepted job. If the host lacks
   that lookup or the outcome is uncertain, keep the launch pending and stop.
   Before resubmitting, verify the host never accepted it and nothing is in flight. An empty list proves neither.
5. Before dispatch or any restricted action, check for refusal and verify current authority at the point of use.
   Keep refusals stopped. Never change owners to evade one. Reject expired, out-of-scope or relayed consent.
   If the host cannot use existing approval, keep the hold and report only a verified step the user alone
   can take without asking for the same decision again.
6. With valid authority proceed without asking. Only the owner asks for missing permission and waits for it.
   Reuse a pending request or name the restriction and group known steps for one outcome in one scoped request.
   Preserve separate consents where required. Use host approval or a direct reply the host accepts there.
7. For missing work only, record the owner, scope and a unique launch reference as pending on the
   ticket before submission. Where supported, include that reference in the submission so the host
   can find the job by it. Record the outcome and any job ID against the reference.

**Returning a completed result**

Before sending and on every resume, match the result's existing reference (commit or verdict comment)
and destination on the ticket against the destination's receipt or history.

- If delivered, fill in any missing receipt reference and stop.
- After interruption, send only after verifying the result neither arrived nor remains in flight.
- Before every send, including the first, check refusal and current authority for this result and
  destination by steps 5 and 6. Launch approval alone cannot authorise delivery.
- Mark the result and destination pending on the ticket before sending. Verify receipt afterwards and record its reference.
- If uncertain, keep delivery pending and seek confirmation without resending. A missing receipt proves nothing.

## Discovery before Question

Apply “Who decides” first. Check the plan, documentation, standards, code, tests and prior answers.
Use Research, Prototype, Grilling, or Enablement where they can clear the fog.

Open a Question at stage `research` for a remaining call (L18, H23). A captain at level 0 sends
the call to its officer by Ask in `/ticket-captain`.

Fog can surface through several hands:

| Found by | Recording path |
|---|---|
| Project's map holder | create and wire it while charting, or as delivery clears Project fog |
| A native helper | return it to the captain that started it |
| Ticket Captain | create a local Sub-ticket, or pass a Project-level need up to the coordinator, which opens it as a `research` Question (H16); at level 0, send it to its officer by Ask instead |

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
   second (R4). A native helper runs it with the helper prompt in the ticket captain's Research
   resource (`skills/roles/officers/ticket-captain/resources/research.md`), the whole of it, the spec as its source and
   "which choices does this spec leave open to the agent who must build it?" as its question. One
   difference: it returns each open choice as a Question, with the options it sees and its
   citation, and never PASS or FAIL. Answer or escalate each Question like any
   other fog.
4. **Create the tickets you can specify now**, both Tasks and Wayfinding Tickets, then wire blocking
   edges in a **second pass** (tickets need keys before they can reference each other). Derive affected
   Tasks from the anchor's relevant sections and link those sections in their bounded contracts. Wiring sorts
   them into the frontier and the blocked; everything you cannot yet specify stays in the fog. At
   Project scale, group the Tasks into the Project's Milestones in Linear: few and meaningful, the
   walking skeleton first, the landing last. A captain at level 0 creates no Research Ticket itself:
   it sends each research need to its officer by Ask, in the `ticket-captain` skill, and wires its
   map to the Question key its officer sends back, staffed or already answered.
5. **Dispatch the Research captains.** Apply “One dispatcher” to each new `Todo` Research Ticket
   on the frontier. Skip held tickets. Dispatch a fresh `/ticket-captain` per eligible ticket in
   parallel by `delegate_task`. Each records its cited answer on its ticket.
6. Stop: charting is one session's work; it resolves nothing itself.

### Work through the map

1. Start with the **map** of the Project or parent delivery ticket.
2. Apply “Holds” within your brief. If a ticket was named, consider only that ticket. Stop if it is held or otherwise ineligible.
   With no ticket named, take the first pickable `Todo` frontier ticket in scope. Skip held tickets and
   continue down the queue, even if a hold appears after selection. Stop if none qualify.
   Apply “One dispatcher” before dispatch. A captain-held Type goes to its Ticket Captain, which claims it.
   A Question goes to a fresh ticket captain at its stage (H16, H23).
3. Resolve a Wayfinding Ticket. **Zoom as needed**: fetch the full body of any related or closed ticket
   on demand; use whichever methods the `## Notes` block names. Follow the ticket Type above.
4. Record the resolution when the Type's outcome is reached: post the answer as a **resolution
   comment**, mark the ticket `Done`, and
   append a context pointer to the map's Resolutions so far. For local fog, link the resolution from
   the parent delivery ticket instead; the record is the whole report.
5. Add newly surfaced tickets (create then wire, a Project's Task into its Milestone); graduate any fog the answer has made specifiable,
   clearing each graduated patch from **Not yet specified** so it lives only as its new ticket. If the
   answer reveals that a ticket sits beyond the destination, rule it out of scope. If the resolution
   invalidates other parts of the map, update or cancel those tickets.

Re-read Linear before every map mutation.

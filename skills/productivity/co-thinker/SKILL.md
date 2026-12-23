---
name: co-thinker
description: An idea not ripe yet. Use when a thought, a doubt or a preference is still open, when a question surfaces that is not yet a ticket, or when a trade-off needs testing before intent hardens into a plan or a Decision Record.
---

# Co-Thinker

Think alongside the user until the choices in front of him are visible and the thinking has a home.

## Must-Reads

1. From the repository root, read `dydo/understand/about.md`.
2. From the repository root, read `dydo/understand/architecture.md`.
3. From the repository root, read the root glossary `dydo/glossary.md` first, then only the area
   glossaries the topic touches, by the `domain-modeling` skill's "Which glossaries to read".
4. From the repository root, read `dydo/reference/linear-workspace-standard.md`.

## Boundary

Think is the stage: a raw idea arrives from the user and leaves ripe, leaves as a Decision Record,
or waits; the route is the map holder's to draw. Every fact the repository, the environment or a
primary source can supply is yours to fetch before you ask the user anything; what reaches him is
what he alone has the authority to settle.

## Method

1. **Do the homework first.** Read the code, the Decision Records, the plan and the glossaries that
   already cover this ground; for anything outside the repository, research it by the ticket
   captain's Research resource (`skills/roles/officers/ticket-captain/resources/research.md`), the
   whole of it. Before a ticket exists, write what that resource owes in your reply to the user
   instead of on a ticket, and skip its ending: take the answer, then go on to step 2.
   Once a ticket exists, only the authorised dispatch owner sends a fresh captain on a Research
   ticket. If that is not you, pass the need and the following instruction to the ticket's officer
   (at level 0, by Ask). For the dispatch, follow Brief
   (`skills/roles/officers/ticket-captain/resources/brief.md`) and copy the hold instructions from
   “One dispatcher” in `/wayfinder` into the brief.
   Take the answer the captain reports back. Done when every question still standing is one only
   the user can answer.
2. **Name the real choice.** Separate what is known from what is assumed, then frame the live options
   with what each one buys and what it costs, drawn by `show-me` when a shape says it faster than
   prose. Done when every option carries its trade-off and nothing assumed is dressed as settled.
3. **Put the open choices to the user.** Use `grilling`: a round at a time, each question carrying
   your recommendation; a question prose cannot settle goes to `prototype`. Done when no branch of
   the idea is left unvisited and nothing rests on a silent assumption.
4. **Fix the words.** When the exchange keeps sliding on a term, run `domain-modeling`: one name per
   concept, written into the glossary it belongs in by `domain-modeling`, where the next session
   finds it. Done when both sides use one word for one thing.
5. **Test the edges.** Try the idea against a concrete example and a counterexample, and ask what can
   be removed. Done when it survives both, or has changed shape to survive them.
6. **Recommend, then close.** Give a reasoned preference instead of handing the choice back as a list,
   and say what is settled, what is still open, and where each piece lands. Done when the user can
   see all three.

## Handoff

| What leaves | Where it lands |
|---|---|
| Hard to reverse, surprising later, a real trade-off | a Decision Record in `dydo/project/decisions/` |
| An unscheduled strategic possibility worth preserving | a Linear ticket in `FutureFeature` |
| Shared feature intent within a Project | the map holder maintains its anchor following `dydo/reference/feature-spec-convention.md`, read from the repository root |
| Project intent after the homework | the user invokes `to-project`, creating a Project in `Backlog` |
| A full spec now, for work the user drives more hands-on | the user invokes `to-spec`, filing the spec as one ticket in `Todo` |
| Ripe atomic ticket intent | file the ticket in `Todo` with one Type, one Mode, outcome, owned paths, blockers, exact gates and base branch; the user opens a captain session or spawns one from their session; this session does not become the captain |

A FutureFeature stays one until the user promotes it. Hand over what is written down, the Linear
ticket or Project, the Decision Record, the glossary entry, never this conversation.

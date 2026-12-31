---
name: to-project
description: Turn this co-think into a Linear Project, with its settled intent and links. Load only when the user asks.
---

# To Project

Synthesize the conversation into one Linear Project. The co-think supplies the intent; this command
records it without another interview.

Use `to-project` when the intent should become a Linear Project the factory runs: intent only, the
coordinator and map holder take it from there, and the map holder writes its spec later. When the
user wants the whole spec written now, for work he will drive more hands-on or that fits under one
ticket tree without a Project, he invokes `to-spec` instead.

1. Read the settled context and any linked Decision Records, glossary entries and source
   FutureFeature. Use the project's words. Done when the problem, solution, decisions taken and out
   of scope can be stated without inventing an answer.
2. Write the Project title, short summary and intent description under those four headings. Link
   the records and source FutureFeature when present. Done when the Project carries the intent and
   its provenance, with unresolved points still identified as unresolved.
3. Create the Project in `Backlog`, with no tickets. Keep shared behavior and decisions in the
   Project intent for the first governing Wayfinding ticket. Its captain, the map holder, writes the
   `Spec: <Project>` Linear document and links any needed feature specs from it (S14, see
   `dydo/reference/feature-spec-convention.md`). An atomic outcome stays in its eventual ticket.
   Done when the Project records the shared intent and any open questions.
4. Return the Project link. The user starts with a Wayfinding ticket or breaks the plan into tickets
   with `to-ticket`. Once the first work is planned, he or the chief of staff starts the coordinator.
   Done when the recorded Project can be read without this conversation.

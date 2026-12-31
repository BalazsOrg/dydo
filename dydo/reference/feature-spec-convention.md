---
area: reference
type: reference
---

# Feature Spec Convention

Use a temporary feature spec when several tickets share behavior or decisions that need one current
anchor. Keep an atomic outcome in its ticket. The spec governs the change under delivery; the maintained
`verify-<app>` feature map gives the user a route and proof. Executable scenarios own expected values
when available; link them instead of copying their values. A Project's own spec
is its `Spec: <Project>` Linear document, which the map holder writes and refines (S14).

## Location and content

A spec is a Linear document on its Project, never a file in the repository. The Project's spec is
its `Spec: <Project>` document; a big feature may have its own document on the same Project. Linear
keeps each document's history. `dydo/project/` holds durable decisions and evidence.

Give each feature spec these headings:

```markdown
# <Feature>

## Problem

## Behavior

## Shared decisions

Link governing decisions and architecture; record feature-local choices here.

## Out of scope

## Acceptance checks

## Related
```

The Project map links each spec; affected tickets link the relevant sections and keep their own
bounded outcomes and exact gates. Linear owns status, assignment, blockers and delivery history.

## Changes and evidence

The Project's map holder, the captain on its governing Wayfinding ticket, maintains current intent
in place. When it shifts, hold affected work until open ticket contracts are reconciled; existing user
approval rules for scope, acceptance and architecture still apply. Linear
keeps history; the body states today's intent.

Read down the list. Apply and cite the first source that settles the question.

1. The user's latest recorded words.
2. The truth documents named in the brief.
3. The project's statechart, if any.
4. The Project spec and any applicable feature spec, read together.
5. Decision Records.
6. The ticket contract, then the principles skills, then existing code.

If the specs disagree or the contract conflicts with a governing spec, hold the affected work
and return the conflict to the captain or map holder for reconciliation.

A ticket contract quotes and links the spec sections it derives from. That frozen quote replaces
pinning a spec commit: authors and reviewers work from the contract's quote, and read only those
sections and the governing decisions they link. When the map holder refines a spec, it reconciles
the open contracts that quoted the changed sections. Changed intent requires a reconciled contract
and fresh review of affected candidates; existing review stages suffice.

## Retirement

Retain all specs until Project acceptance, including specs of delivered pieces. Before completion,
update existing verification maps and executable scenarios where applicable to cover accepted behavior.
On completion or cancellation, the map holder commissions reviewed delivery: move lasting knowledge
into Decision Records, the glossary, docs and the verification map, remove active references, then
delete the Project's spec documents. Canceled intent is not shipped behavior.

## Related

- [Linear Workspace Standard](./linear-workspace-standard.md)
- [Writing Documentation](./writing-docs.md)

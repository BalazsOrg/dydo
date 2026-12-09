---
area: project
type: decision
status: accepted
date: 2026-12-04
applies: [dydo-context-pointers, dydo-context-lean-skills, dydo-design-reuse-before-build, dydo-everything-evolves, dydo-attention-human-decisions]
---

# 073 - The Law Moves into the Skill Layer

> **§2 amended 2026-12-09 by Balazs's [DYD-2039](https://linear.app/bodnar-balazs/issue/DYD-2039) ruling** (enacted by [DYD-2282](https://linear.app/bodnar-balazs/issue/DYD-2282)): "The principles are in the skills. The axioms could stay in the docs as reference. (And under that it's written which principles apply to it - not the other way around)." The axioms stay in docs, each listing the principles that apply to it, and no leaf points at an axiom. This resolves Open point 3.

A **skill** teaches the agent to do something and changes how it works; **docs** are kept for
posterity. Making good tech and product decisions is a skill, so the law's principles move out of
`dydo/law/` and into the skill layer. Tech principles become a project-owned `tech-principles`
skill: an index with short leaves, pointed at by `/implement` and `/review`. Product principles
become a per-project `<product>-principles` skill, grown in grilling sessions. One author
meta-skill writes both. dydo ships its general tech principles into each project's own skill, and
`update-dydo` carries later releases into it. dydo's own product law reaches adopters as a
reference doc that nothing points at. Changing any principle is always HITL. Case law and the
retired list stay in docs. This amends [DR 066](./066-the-law-councils-and-the-tribunal.md)
decisions 2, 6 and 7. Decided by Balazs in the
[DYD-1684](https://linear.app/bodnar-balazs/issue/DYD-1684) session on 2026-12-03/04, Q20 to Q26,
whose DECIDED and RULING comments win over this summary. Recorded under
[DYD-1865](https://linear.app/bodnar-balazs/issue/DYD-1865). **Approved** by Balazs on 2026-12-05:
principle and law changes are his (DR 066 decision 9).

---

## Context

DYD-1684 set out to retire the coding standards: taste into the skills, checkable rules into tools.
While adopting pstack's principle leaves into `/implement`, he connected them to the law
([round 11](https://linear.app/bodnar-balazs/issue/DYD-1684#comment-f1818242-8383-4a47-9c70-f8e15662c0a2)):
"I remember that in 4.0.0 I introduced the idea of law, where axioms and principles exist ... these
live inside the documentation but I kind of feel like Potato's version is the tech principles but
inside the skills."

The law as DR 066 placed it was not being read where it matters
([round 12](https://linear.app/bodnar-balazs/issue/DYD-1684#comment-6668911c-429b-4a60-bdf2-762d6034010a)):
"It's all nice and dandy that we have a bunch of law files in the docs, but which skill points at
them? Sure when there is a debate they may be seeked out. But are they actually applied when coding
and reviewing? Putting them inside the skill system would give agents the ease to do so." The
captain's homework for that round: no skill on `feature/dydo-4-0-0` references `dydo/law/`, and
`law/tech/` is empty ("Shortlist pending F14 backfill; nothing enacted").

pstack's shape is the model. Each of its 24 principle leaves carries `disable-model-invocation:
true`; an index (`poteto-mode`) names each leaf with a one-line trigger and tells the agent to read
the leaf in full for any principle it applies, so the index points at files the agent reads by path
([round 7](https://linear.app/bodnar-balazs/issue/DYD-1684#comment-b9fb9f09-f9a2-4d2c-b0e7-fb0ccd2a53d3) and
[round 13](https://linear.app/bodnar-balazs/issue/DYD-1684#comment-efd8fef6-4618-40e0-9c60-8ff6d05d835b)).
His reading of why it fits (round 13): "the coding standards was meant to be an all-wise document,
but it's problem was that there are so many things it needs to tell that the actual relevant stuff
is drowned among the others, and this index/pointer structure would basically be the coding
standards ascending ... the problem of sharpness is solved, because it's parts can be loaded
on-demand."

## Decision

### 1. The skill/doc cut (Q24)

A dydo design principle, in his words
([DECIDED Q24](https://linear.app/bodnar-balazs/issue/DYD-1684#comment-5751d7c8-41d5-4759-8872-c69fcc5fd780)):
"I think the greatest distinction on what to put inside the skill folder and what to put inside the
documentation is very simple and I just came up with it. Is it actually a skill in terms of the
strictest meaning of the word? Because Being able to make good technology decisions and product
decisions is a skill. It's something that teaches the agent how to operate. The documentation is not
a skill. It has many flavors like guide, reference, project. and probably something else I'm
forgetting understand. And those are for posterity. Those are the classical documentation. And there
is an idea here which is a nice cut. Is it teaching the agent to do something? Is it making their
work actively better? change their behavior because then it's a skill. I think this is so smart or
clever that it probably should be recorded because we may need this distinction later. Because if
you think about it, it makes perfect sense. Being able to drive the app is a skill. That's why it is
not living in the reference."

- A **skill** teaches the agent to do something and changes how it works.
- **Docs** are kept for posterity: guide, reference, understand, project.
- Driving the app is a skill, which is why the verification skill is not reference. Making good tech
  and product decisions is a skill too.

Its slug, its statement as a law entry and the axiom whose list would name it are open (Open point 1).

### 2. The law's principles move into the skill layer (Q22, Q24, Q26)

Q24 = b. "the tech principles is what gets pointed to in the implement skill and the review skill
and the product principle which is different for each project gets built during grilling sessions
and Maybe the reviewer also reads it if it wants to check the spec." "I would say that you were
right that the product and tech principles are basically the same kind of law, just different
flavors of it. So the same meta skill can build them."

- **Tech principles** are pstack-style leaves with an index, in a project-owned skill. The skill
  file is the index and the leaves are its resources
  ([DECIDED Q22](https://linear.app/bodnar-balazs/issue/DYD-1684#comment-b7875e37-7dcb-4627-91aa-b503463fea91)).
  `/implement` and `/review` point at it.
- **The leaves point at their axioms**, and agents are not expected to read those: "I wouldn't
  discard the axioms either. Those can just be pointed to by the principals and the agent is not
  expected to read that as well."
  *Amended by [DYD-2039](https://linear.app/bodnar-balazs/issue/DYD-2039):* the link runs the other
  way. Each axiom lists the principles that apply to it, and the leaves name no axiom.
- **Product principles** are a per-project skill, grown in grilling sessions. Reviewers may read it
  to check a spec, and it may support product calls ("how data should be collected, etc.").
- **One author meta-skill** writes both flavours.
- **Names, Q26 = a, for now**
  ([DECIDED Q26](https://linear.app/bodnar-balazs/issue/DYD-1684#comment-ae73e07d-d032-441a-a846-9812f60917bf)):
  `tech-principles`, `<product>-principles`, `author-principles`. He is on the fence about
  `coding-principles` for the first: "26. a. (but I could imagine changing it to coding-principles
  and then we kind of went full circle from the coding-standards, and tech is kind of general and
  what it is really about is coding), but I'm still on the fence". Revisited at DYD-1684's final sweep.

### 3. dydo ships its general tech principles into the project's own skill (Q20, Q25)

Q25 = a: "usually when I'll put something there in a project, it will go into dydo and then
therefore to all downstream stuff. But the key that changing these principle (skills) should ALWAYS
be a heavily human involved (HITL) process. So technically (a), and on updates the changes should be
reflected." His reason the tech side ships
([round 12](https://linear.app/bodnar-balazs/issue/DYD-1684#comment-6668911c-429b-4a60-bdf2-762d6034010a)):
"I think the tech law doesn't change much from project to project (especially if it's general) so it
can ship with dydo".

- `dydo init` writes dydo's general tech principles into the project's own `tech-principles` skill.

> **Amended 2026-12-09** (Balazs, [DYD-1684](https://linear.app/bodnar-balazs/issue/DYD-1684) Q62,
> "We don't need to write it if it's treated like all the other skills (simplest, cleanest) -
> because it is kind of a skill..."): `dydo init` does not write it. `tech-principles` reaches a
> project the way every dydo skill does, through the skills archive. The rest of §3 stands.
- `update-dydo` merges later releases into it and keeps the project's changes, the way every dydo
  skill already updates. The skill is the project's under
  [DR 049](./049-skills-are-the-source-retire-the-compiler.md) §4.

### 4. dydo's own product law goes downstream as a reference doc (Q24)

His words: "DYDO's own product law can be also shipped as a logged skill, but the point is that
nothing explicitly will reference it and it will only come up when searched for. So it won't disturb
any water, but it will still be available, kind of like how it would have been if it lived in the
docs." He then placed it by the cut in §1: "although by my own rule then this belongs in the
reference part of the docs of the downstream projects. But it's probably just a simple deterministic
scaffolding step." The DECIDED records it: "dydo's product law in downstream projects: a reference
doc, written by a deterministic scaffolding step."

- Downstream, it is a reference doc written by a deterministic scaffolding step. Nothing points at
  it, so agents find it only by searching.
- In the dydo repository itself, it is dydo's product-principles skill.

### 5. Changing any principle is always HITL (Q25, Q26)

Changing any principle skill is always HITL. On making that a check
([DECIDED Q26](https://linear.app/bodnar-balazs/issue/DYD-1684#comment-ae73e07d-d032-441a-a846-9812f60917bf)):
"I like the idea of making it into a check, but I also don't want to make it painful to work with
agents on the skills. Because that's not a nice thing that I have to run wizards to apply the changes
they suggest. I don't know if the guard lift mechanism still works (have an agent check), we used to
have it for something else, but that could basically solve this problem. But yes, the exact
mechanism is not something we have to figure out (but it has to be as frictionless as possible)."

- Make it a check if that can be frictionless.
- The mechanism belongs to [DYD-1866](https://linear.app/bodnar-balazs/issue/DYD-1866), the
  author-skill ticket. Whether `dydo guard lift` still works in 4.0.0 is being checked on DYD-1684.

### 6. Case law and the retired list stay in docs

Case studies, DRs and each law's `retired.md` are records kept for posterity, so by the cut in §1
they stay docs.

## ADR and PDR: one log

Option A is adopted: the decisions folder stays one log. He approved this record as written, and it
recommended A (Recommendation below). The idea, in his words
([DECIDED Q26](https://linear.app/bodnar-balazs/issue/DYD-1684#comment-ae73e07d-d032-441a-a846-9812f60917bf)):
"And I just had an other idea. Which may be painful to implement: ADR and PDR. Because if you think
about it we have Decision Records (which are really great to have), but they mix the product and the
tech side. And now it just dawned on me that that is also part of the "law", and treating them
separately could probably make sense too (I might be wrong, I don't know how the big guys do it)."

### What established practice does

- **ADR is the established term, and it is already stretched beyond architecture.** Fowler: an ADR
  is "a short document that captures and explains a single decision relevant to a product or
  ecosystem", and "the broader concept of writing short decision records is worth considering in
  other contexts"; the common home is one `doc/adr` folder in the code's repository
  ([Fowler, 2026-03-24](https://martinfowler.com/bliki/ArchitectureDecisionRecord.html)).
  adr.github.io: "ADR usage can be extended to design and other decisions ("any decision record")"
  ([adr.github.io](https://adr.github.io/)).
- **The main template leaves the layout open.** MADR was renamed "Markdown Any Decision
  Records" in 3.0 and back to "Architectural" in 4.0: "They can still be used to sustain any
  decision, our focus is on architectural decisions." It "does not enforce any repository or
  directory organization structure"; a log may be split into category subfolders, in which case
  numbers are unique only within a category, and the split "comes down to a meta-decision to be made
  rather early on" ([MADR](https://adr.github.io/madr/)).
- **Some teams widen one log rather than split it.** Henderson's collection: when some teams rename
  `adr/` to `decisions/`, they start putting "vendor decisions, planning decisions, scheduling decisions"
  in it, and "All of these kinds of information can use the same template"
  ([joelparkerhenderson/architecture-decision-record](https://github.com/joelparkerhenderson/architecture-decision-record)).
  It never discusses separate logs per kind.
- **"PDR" is in use, but informal.** Glukhov separates them: "Architecture Decision Records capture
  technical and structural decisions"; "Product Decision Records capture product behavior, scope, and
  user-facing intent." One template carries a `Type: Architecture | Product | Design` field, in
  `docs/decisions/architecture/`, `product/` and `design/`, though "For smaller projects, a flatter
  structure works equally well" and "The exact folder organization matters less than consistency"
  ([Glukhov](https://www.glukhov.org/app-architecture/documentation/decision-records-ai-driven-development/)).
  Data Panda calls its product template an adaptation of ADR practice, not a standard
  ([Data Panda](https://data-panda.com/post/product-decision-records)); elsewhere "PDR" means
  *process* decision record ([Tekblueprint](https://tekblueprint.org/blog/pmo/process-decision-record/)).
- **RFC and PRD, which he asked about on DYD-1684 Q27, are other documents.** A design doc or RFC is
  written before the work, proposing a design and its trade-offs for comment
  ([Ubl, Design Docs at Google](https://www.industrialempathy.com/posts/design-docs-at-google/)); a
  PRD states product requirements. Neither is a log of decisions taken. (PRD: common usage, no source
  opened.)

### What dydo already has

- The `applies:` slug prefix already sorts each DR by the law it applies (DR 066 decision 6, A9):
  `tech-` for the tech law, the product's own prefix (`dydo-`, `lc-`) for the product law. A
  record that decides for a law whose slugs it does not carry is not sorted under that law.
- Today 9 of the 75 earlier records carry `applies:`, every slug `dydo-`. No `tech-` slug exists yet, as the
  tech law is empty. In dydo, the product law is "how agents work", so most dydo records are
  product-law records by construction.
- Some records decide for both laws at once. This one does: it moves the product principles and the
  tech principles together. A split by law would have to place such a record in one log by judgment,
  or cut it into two linked halves.

### Options

| | Option | For | Against |
| -- | -- | -- | -- |
| A | **One log; the `applies:` prefix is the split.** Nothing moves. A filtered view (a `dydo check` listing or an index section) is added only if he wants to browse one side. | No migration, links and numbers stay. Records that decide for both laws stay whole. Compatible with Fowler's single `doc/adr` folder and the examples in MADR and Henderson. The sort already rides on the law, which is what he connected it to. | The split is invisible in the folder. The prefix sorts a record by the slugs it carries, not by every law it decides for: this record decides for both laws and carries only `dydo-` slugs, so a `tech-` filter misses it. Records without `applies:` (66 of them) stay unsorted. Only the 57 accepted ones are eligible for the F14 backfill, which merges only the rows he approves (DR 066 decision 8); the 6 proposed and 3 superseded are not. |
| B | **One log, a `kind:` field** (`tech`, `product`, `both`) in frontmatter. | Cheap, explicit, survives a record that cites no slug. Glukhov's `Type` field. | A second label beside `applies:` that can disagree with it. |
| C | **Two logs**: `decisions/tech/` (ADR) and `decisions/product/` (PDR), numbered per log, as MADR's categories and Glukhov's layout allow. | The split is visible; each side reads as its own case law. | Moves or freezes 75 records and every link to them; numbers become unique only per log (three, `008`, `009` and `012`, already repeat); records that decide for both laws must be split or placed by judgment. |
| D | **Two logs from now on**, the existing records left where they are. | No migration. | Three places to look, and the rule for a mixed record is still needed. |

**Recommendation: A.** The `applies:` prefix already sorts each record by the law it applies, at no
migration cost; records that decide for both laws, like this one, stay whole; and the sources above
allow a single log, though none mandates one. Revisit when the
tech law has enacted slugs and the backfill has tagged the older records; by then the counts show
whether a reader actually needs the split.

## Amends DR 066

Each line below is DR 066's text as accepted; the replacement is what this record decides.

- **Decision 2.** "Standards, requirements and the moves in skill prose are not part of the law."
  → The law's principles are now skill prose: the principle skills (§2). Standards, requirements and
  the moves in every other skill's prose stay outside the law.
- **Decision 6, layout.** "`dydo/law/`, one folder per law, each with `axioms.md`, one file per
  principle group, `cases/` and `retired.md`." → Principles live in the `tech-principles` and
  `<product>-principles` skills (§2). Case law and `retired.md` stay in docs (§6). The axioms stay
  in docs too, each listing its principles (Open point 3, resolved by DYD-2039).
- **Decision 6, dydo's tech law.** "**dydo's own tech law** is an example to write, not shipped." →
  dydo ships its general tech principles into each project's `tech-principles` skill (§3).
- **Decision 6, adopters.** "**Adopters** get dydo's product law read-only at `law/dydo/`, beside
  their own two laws." → Adopters get dydo's product law as a reference doc written by scaffolding,
  which nothing points at (§4). It stays read-only for them: "They never edit it" stands. "They also
  get an empty law of their own" changes for the tech side only: their tech principles start from
  dydo's shipped ones (§3). Whether the short guide that bullet names stays, and where, is not ruled
  (Open point 2).
- **Decision 7.** "a new project starts empty" → a new project starts with dydo's general tech
  principles (§3); its product principles start empty and grow in grilling sessions (§2).
- **Decision 7, also amended, beyond DYD-1865's list.** "No up-front elicitation interview and no
  new skill; `domain-modeling` stays untouched." → "no new skill" falls: the author meta-skill and
  the principle skills are new skills (§2, his "the same meta skill can build them"). The rest of
  that line stands.

DR 066's other decisions stand: F11's test, `applies:` and `weighed:`, slugs, which law decides,
growth from evidence, the backfill, his gardening authority (decision 9, which §5 sharpens), the
councils and the tribunal.

## Open points

1. **The skill/doc cut as a law entry.** §1 records it in his words. Its slug (in the design group,
   `dydo-design-…`), its one-line statement and the axiom whose list would name it are his, and no
   ruling names them.
2. **The adopter's short guide.** DR 066 decision 6 gives adopters a short guide to their own law:
   F11's test, the law's three parts, a principle cites an axiom or a broader principle, a DR cites
   the law it applies, the owner writes it. That citing direction is historical: each axiom now
   lists its principles (§2, amended). No ruling says whether the guide stays as a doc, moves into
   `author-principles`, or goes.
3. **Where the axioms live.** *Resolved by [DYD-2039](https://linear.app/bodnar-balazs/issue/DYD-2039):*
   the axioms stay in docs as a reference, and under each axiom are the principles that apply to it,
   not the other way around (§2, amended).
4. **The principle-change check.** Its mechanism, and whether `dydo guard lift` serves it, is
   DYD-1866's (§5).
5. **`tech-principles` or `coding-principles`.** Revisited at DYD-1684's final sweep (§2).

ADR and PDR is no longer open: option A is adopted ([ADR and PDR: one log](#adr-and-pdr-one-log)).

## Consequences

- Agents apply the law where it matters: `/implement` and `/review` point at the tech principles,
  and leaves load on demand.
- The coding standards retire into the tech-principles leaves (DYD-1684) and into checkable tools.
- An adopter starts with dydo's general tech principles and keeps its own edits through updates.
- dydo's product law stays available downstream without spending any agent's attention.
- **Follow-ups**, enacted by other tickets, none by this record:
  [DYD-1866](https://linear.app/bodnar-balazs/issue/DYD-1866), the `author-principles` meta-skill
  and the HITL check; [DYD-1867](https://linear.app/bodnar-balazs/issue/DYD-1867), dydo's own law
  into the skill layer and the downstream reference doc. The glossary's law entries, the law hub
  and the `_decisions.md` `applies:` line follow where those tickets move the files.

## Affects

- [DR 066 - The Law, Councils and the Tribunal](./066-the-law-councils-and-the-tribunal.md): decisions 2, 6 and 7 amended
- [Law](../../law/_law.md)
- [dydo Glossary](../../reference/dydo-glossary.md): Axiom, Principle, Case law
- The `implement`, `review`, `update-dydo` skills and `dydo init`

## Related

- [DR 049 - Skills Are the Source](./049-skills-are-the-source-retire-the-compiler.md) - project-owned skills (§4)
- [DR 064 - Claims Build the Skills](./064-claims-build-the-skills.md) - skill prose is his to approve
- [DR 072 - Descriptive Docs Explain, Never Authorize](./072-descriptive-docs-explain-never-authorize.md) - the docs side of the cut
- [DYD-1684](https://linear.app/bodnar-balazs/issue/DYD-1684) - the session and its DECIDED comments

---
area: project
type: decision
status: accepted
date: 2026-12-05
applies: [dydo-context-pointers, dydo-design-reuse-before-build, dydo-everything-evolves, dydo-attention-human-decisions]
---

# 074 - Code Carries No Prose

> **Amended 2026-12-12.** The [tool directive amendment](#amendment-2026-12-12---reasons-for-tool-directives)
> defines the reason §3 requires, updates §5 and closes Open point 1. The earlier text remains as history.

> **Amended by [075 - What dydo Ships: Stack Records, Lint Packages and Hooks](./075-what-dydo-ships-stack-records-lint-packages-and-hooks.md)** (2026-12-08): §12's mechanism for guarding the comment-lint config. Whole restricted files, a nudge on any write and the DR 073 §5 commit trailer give way to a hook and a check that block loosening edits, and a deliberate change goes through `dydo guard lift`, as Balazs's DYD-2083 Q12 answer asked (075 decisions 9 and 10). What §12 puts under guard, and the rest, remains in force.

A code file carries no prose. Every comment, in every language and in tests too, is one of four
fixed forms: `TODO(remove-when: …)`, `QUIRK(<upstream>): …`, a tool directive with a reason, or a
doc comment on a published package's public surface. Doc comments are allowed there, never
required. A lint recognises the forms and fails the build on anything else. Ticket IDs, DR IDs and
URLs may appear only inside an allowed form; paths, `file:line`, hashes and time words never. The
existing comments are purged, not graded. The reviewer checks each surviving comment in the Read
lens, and the lint's config is guarded so an agent cannot loosen it. This replaces the comment
rules first agreed on [DYD-1609](https://linear.app/bodnar-balazs/issue/DYD-1609) and its
"pointers run from docs to code, never from code to docs". Decided by Balazs in the
[DYD-2083](https://linear.app/bodnar-balazs/issue/DYD-2083) grilling session on 2026-12-05, whose
[DECIDED comment](https://linear.app/bodnar-balazs/issue/DYD-2083#comment-8a37b920-81cb-4d2e-969d-82d86b4b48a5)
wins over this record. Recorded under [DYD-2085](https://linear.app/bodnar-balazs/issue/DYD-2085).
**Approved** by Balazs on 2026-12-08: "approve"
([DYD-2085](https://linear.app/bodnar-balazs/issue/DYD-2085#comment-e4f2e69a-a078-4498-bfb6-046ea7856281)).

---

## Context

### What was found before the rulings

From the [DECIDED comment](https://linear.app/bodnar-balazs/issue/DYD-2083#comment-8a37b920-81cb-4d2e-969d-82d86b4b48a5):

- **Agents do see doc comments, mostly as raw text.** Claude Code reads the source, so the comment
  sits next to the body. Its C# LSP hover returns `<summary>`, but was unreliable here: csharp-ls
  doesn't load the standard library. No TS LSP is configured, and Codex has no LSP at all.
- **Wrong comments hurt; correct ones barely help.** Misleading or stale comments clearly hurt LLM
  code understanding (Macke & Doyle, NAACL Findings 2024; CodeCrash, NeurIPS 2025). No clean result
  shows that correct inline docs help.
- **HRSI:** 284 `///` blocks. A sample of 25 gave about 76% contract notes, 8% tautologies and one
  that was wrong. The style came from HRSI-74/56, which banned every other comment form.
- **dydo:** 457 blocks. 46% of the production ones run past 2 lines, and 57 cite ticket IDs.

### Prior art

All three systems the session weighed ban nearly every comment:

- **poteto/pstack:** the "Comment Sicko" agent, a review pass with fresh eyes. It keeps public-API
  docs, external quirks and upstream links.
- **Matt Pocock:** an Oxlint `no-comments` rule with a baseline that can only shrink. Only interface
  JSDoc on entry-point files survives, and the lint config sits under CODEOWNERS.
- **T3 Code:** "Default to no comment", enforced by `no-low-value-comments` with a 4-line cap.
  Comments are about 4% of its non-test source.

### Why prose goes (ruling 2)

Agents first, human readers second. Balazs: "if agents see a bunch of summaries they will copy that
pattern … the text acts like a safety valve and all the thing gets piled onto that … the prose can
lie while the code cannot." On the safety valve: "complexity piles up in the code as well, but the
prose is used as a valve to make it appear not so bad together."

## Decision

### 1. Scope (ruling 1)

All non-code prose in a code file, in every language: C# XML docs, JSDoc/TSDoc, `//`, `/* */` and
CSS comments. These are examples, not the whole list: a `#` comment in a shell script or YAML file
is covered too. Tests get no exemption (ruling 10).

### 2. Contract prose is not a reason to keep a comment (ruling 3)

What a method throws, its side effects, its invariants and the meaning of null go into types,
results, names and tests. Balazs: "What it throws and when, side-effects is kind of something that
should live in the code and not in prose (because that can lie)." "Constraint" and "invariant"
comments are **not** kept; this settles the conflict with the Q30 draft on
[DYD-1684](https://linear.app/bodnar-balazs/issue/DYD-1684).

### 3. The keep list (ruling 4, Q5 = c)

Everything else is banned, `<summary>` included:

- `TODO(remove-when: <upstream issue or condition>)`.
- `QUIRK(<upstream>): <one line>`, for behaviour forced on us by a vendor, platform or protocol. The
  name is "QUIRK" because "External" is already a dytest tag.
- Tool directives (lint suppressions, `@ts-expect-error`) with a reason. They are "only
  syntactically comments … to suppress the scream of the linter with good reason (although the bar
  has to be high here...)".
- Doc comments on a published package's public surface (§6).

### 4. Never mandatory (ruling 5, Q4 = a)

One rule everywhere: no surface ever requires a doc comment. A published doc comment is allowed,
never required.

### 5. Fixed forms and their lengths (rulings 6 and 7, Q6 = a, Q9 = a)

Each allowed kind has a form a lint recognises, and any other comment fails the build.

| Form | Length |
| --- | --- |
| `TODO(remove-when: …)` | one line |
| `QUIRK(<upstream>): …` | one line |
| Published doc comment | 2 lines of summary, plus one line per `<param>`/`<returns>`/`<exception>` tag |

The tool directive's length is not ruled (Open point 1).

> **Amended 2026-12-12.** Every tool directive needs a reason. Put it in the same comment and
> on the same line as the directive. See [the full rule](#amendment-2026-12-12---reasons-for-tool-directives).

### 6. How the published surface is detected (ruling 8, Q10 = a, Pocock's rule)

- **C#:** public members of a packable project (`IsPackable=true` or a `PackageId`).
- **JS/TS:** the concrete files in a package's `exports` map, with no wildcards.

### 7. Pointers (ruling 9, Q14 = a, Q15 = a)

Balazs walked back DYD-1609's ID ban: "Now that these comments … are very rare … they can basically
serve as pointers … that can give more context on demand."

- Ticket IDs, DR IDs and URLs are allowed, but only inside an allowed form. A bare `// see DR 073`
  is still banned.
- Paths, `file:line`, hashes and time words stay banned: "the time words are still a trap and so
  are file references."

### 8. Existing code is purged, not graded (ruling 10, Q7)

No grading and no ratio. Balazs: "we shouldn't care about the current state. We only care about
where we want to be, so we can just delete all the comments and prose to begin with and only allow
the proper forms to regrow (and git is still there if the old prose is needed for some reason)."

- HRSI.Sdk's doc comments are purged too ("Purge.").
- Tests get no exemption.

### 9. Review in the Read lens (ruling 11, Q8 = a)

The reviewer checks each comment against the keep list and against the code, in the Read lens. The
tech-principles index is the shared rule for implementer and reviewer, and the lint covers whatever
is mechanical.

### 10. The principle (ruling 12)

pstack's Comment Sicko is adopted into dydo's tech-principles. Balazs's edits: add the "fig leaf"
(Pocock: "The comment next to a workaround often acts as a fig leaf. If you were banned from writing
the comment, you might not take the workaround.") and the `TODO(remove-when: …)` convention. It goes
through `author-principles` with his yes, held by DYD-1684.

### 11. dydo owns the lint (ruling 13, Q11)

"dydo owns it 100%. HRSI might bake something up which can serve as a prototype, but if DYDO has a
thing for the same purpose HRSI has to adopt it."

### 12. The guard on the lint config (ruling 14, Q12)

Agents cannot loosen the lint. Balazs: "agents should get at least warn nudged when they're about to
do something like this (and the auto mode can actually detect it and hard block them if it thinks
it's circumventing something), but we can also make the thing into a restricted file so that to
edit it agents need a 'guard lift'". The quote was first cut before "so that", because guard lift
had been removed; [DR 075](./075-what-dydo-ships-stack-records-lint-packages-and-hooks.md)
decision 9 brings it back, which resolves the cut.

- The files that configure the comment lint, wherever
  [DYD-1919](https://linear.app/bodnar-balazs/issue/DYD-1919) places them in a dydo project, are
  restricted: the analyzer and ESLint severity, and the rule's options and allowlists.
- An agent about to write one of them gets a nudge first: this loosens a principle and needs
  Balazs.
- A change to them takes Balazs's approval through the principle-change mechanism of
  [DR 073](./073-the-law-moves-into-the-skill-layer.md) §5: he approves in the session, the commit
  carries a trailer quoting him, and the [DYD-1997](https://linear.app/bodnar-balazs/issue/DYD-1997)
  check fails a change without one. The per-agent unlock his words assumed was removed with the
  identity layer ([DR 041](./041-dydo-cedes-orchestration-becomes-authoring-knowledge-layer.md);
  [DYD-1996](https://linear.app/bodnar-balazs/issue/DYD-1996)).
- Like every guard, it stops accidents, not an agent set on faking the trailer.

> **Amended by [DR 075](./075-what-dydo-ships-stack-records-lint-packages-and-hooks.md)
> decisions 9 and 10:** the mechanism in the bullets above no longer holds; what they put under
> guard does (the analyzer and ESLint severity, and the rule's options and allowlists). The files
> are not restricted whole and no nudge comes on any write. A compiled shipped hook blocks edits
> that loosen the lint (removing a dydo package line, overriding a dydo rule's severity, widening a
> dydo rule's options or allowlists), and its block message says the change needs Balazs and a
> `guard lift`. A new suppression gets a warn, and `dydo check` applies the same test to the files
> as they stand. A deliberate change goes through `dydo guard lift`, which only the user can run,
> and the hook lets it through while the lift holds; it no longer takes the DR 073 §5 trailer,
> which still governs principle-skill changes. The guard still stops accidents, not an agent set
> on getting round it.

## Replaces

- **DYD-1609's agreed comment rules:** a doc comment of up to 2 lines anywhere, and the ban on
  ticket IDs in comments. → Doc comments only on a published surface (§3, §6); IDs and URLs allowed
  inside an allowed form (§7). DYD-1609 is rewritten to the new rule and builds the lint.
- **"Pointers run from docs to code, never from code to docs."** → Code may point outward by ticket
  ID, DR ID or URL inside an allowed form (§7). File references from code stay banned.

## Open points

1. **The tool directive's form and length.** Ruling 4 asks for a reason and a high bar; no ruling
   fixes where the reason sits or how long it may be. DYD-1609 settles it in the lint.

   > **Amended 2026-12-12.** The [decision on directive reasons](#amendment-2026-12-12---reasons-for-tool-directives)
   > closes this point.

2. **How far the lint reaches.** The rule covers every language (§1): comments in shell scripts,
   YAML and project files are banned too, unless they take an allowed form. DYD-1609 builds the lint
   for C#, JS/TS and CSS; which other syntaxes it checks, and how, is not ruled.

## Consequences

- Prose leaves the code; contracts move into types, names and tests, and the rest into DRs and
  issues the remaining forms may point at.
- The comment lint's error message and the Comment Sicko tech-principles leaf cite this record.
- The "Comments" section of `dydo/guides/coding-standards.md` ("Write comments for **why**") no
  longer holds; it retires with the coding standards under DYD-1684.
- **Follow-ups**, enacted by other tickets, none by this record:
  [DYD-1609](https://linear.app/bodnar-balazs/issue/DYD-1609), the lint (a C# Roslyn analyzer and
  an ESLint rule for TS/JS/CSS) shipped through DYD-1919's lint pack;
  [DYD-2086](https://linear.app/bodnar-balazs/issue/DYD-2086), the purge of dydo's own code;
  [DYD-2087](https://linear.app/bodnar-balazs/issue/DYD-2087), the guard on the lint config;
  [HRSI-235](https://linear.app/bodnar-balazs/issue/HRSI-235), HRSI adopts dydo's lint and purges;
  the Comment Sicko leaf, written by the DYD-1684 holder through `author-principles` for Balazs's
  yes.

## Affects

- Coding Standards, retired by DYD-1684: its Comments section
- The `tech-principles` skill (the Comment Sicko leaf) and the `review` Read lens
- The lint pack, whose delivery to dydo projects [DYD-1919](https://linear.app/bodnar-balazs/issue/DYD-1919) settles

## Amendment 2026-12-12 - reasons for tool directives

**Status: accepted.** The [DYD-2478 decision round](https://linear.app/bodnar-balazs/issue/DYD-2478)
settled the form and length of the reason for a tool directive. This supersedes §5's last sentence
and closes Open point 1.

The [captain's DECIDED comment on DYD-2458](https://linear.app/bodnar-balazs/issue/DYD-2458#comment-38726d21-c71f-4116-a09b-eaacb34fe3ea)
settled where the reason goes and what counts as a reason.

- **Q1 (a).** "In the same comment as the directive, after the tool's own separator". ESLint,
  TypeScript and stylelint use ` -- reason`. In C# the form is `#pragma warning disable <ids> // reason`.
- **Q3 (b).** "At least one word containing a letter, so `-- .` and `---` fail and `-- IE` passes."
  The content bans in §7 still apply inside the reason.

Balázs answered "a" to both remaining questions. The
[second DECIDED comment on DYD-2458](https://linear.app/bodnar-balazs/issue/DYD-2458#comment-85f25de4-b3e0-4356-a2db-35f44a134fa6)
records the options he chose.

- **Q2 (a).** The reason fits on "one line, the directive's own line, like `TODO` and `QUIRK`".
- **Q4 (a).** A reason is required for "every directive, re-enables and opt-ins included
  (`eslint-enable`, `#pragma warning restore`, `@ts-check`, `/* global */`)".

## Related

- [DR 073 - The Law Moves into the Skill Layer](./073-the-law-moves-into-the-skill-layer.md) - §5, the principle-change approval
- [DR 041 - dydo Cedes Orchestration](./041-dydo-cedes-orchestration-becomes-authoring-knowledge-layer.md) - the identity layer's removal
- [DYD-2083](https://linear.app/bodnar-balazs/issue/DYD-2083) - the session and its DECIDED comment

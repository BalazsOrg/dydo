---
name: author-principles
description: Write and keep a project's principles skills, tech or product. Use when a grilling, co-think or retro surfaces a value worth keeping, or a principle needs adding, changing or retiring.
---

# Author principles

A **principle** is a value judgement that follows from an axiom or a broader principle, and can lose to another value in a given case. A project keeps its principles in two skills of its own, one per flavour, and this skill writes both:

| Flavour | Skill | Slug prefix | Holds |
| --- | --- | --- | --- |
| tech | `tech-principles` | `tech-` | Technical values and choices. `/implement` and `/review` point at it. |
| product | `<product>-principles`, named for the product: `acme-principles` | the product's name: `acme-` | What gets built and how. Grown in grilling sessions, read for product calls and spec checks. |

Every principle is the **owner's**: you prepare a change, the owner approves its exact text, and only then is it written. Case law, the axioms' own files and the retired list stay in docs. Under each axiom is the list of principles that apply to it; a principle names no axiom.

## The shape

A principles skill is an **index** with one **leaf** per principle, at `skills/engineering/<skill>/`:

- `SKILL.md` is the index. Frontmatter: `name`, and a one-line `description` that says when to reach for it. The body opens with: "Read the leaf in full for each principle you apply, and name its slug where you applied it: a DR's `applies:`, a review finding, a commit." Then the principles, under one heading per group, one line each:

  ```
  - [<slug>](resources/<slug>.md) - <when it applies>. <The principle in one line.>
  ```

- `resources/<slug>.md` is the leaf, short enough to read mid-task:

  ```
  # <Title>

  <The principle, one sentence.>

  **Applies when** <the situation that triggers it>.

  - <What it asks, concretely. A few bullets at most.>

  **Can lose to** <the value it is weighed against, and when that value wins>.

  cites: `<slug>` (`<repository-root path of its leaf>`), ...
  origin: [<the ruling, grilling decision or DR it came from>](<link>)
  ```

- The **axiom's list**, under each axiom in the file that holds the axioms, wherever the project keeps it, names each principle that applies to that axiom, one line each, in index order:

  ```
  Principles that apply:

  - `<slug>` (`<repository-root path of its leaf>`)
  ```

**Slugs** are `<prefix>-<group>-<name>`. A group is the kind of choice the principle guides; an area is never part of the slug. A slug is never renamed or reused.

**cites** names the broader principles the leaf follows from, each by slug and by the repository-root path of its leaf. A leaf that follows from no broader principle has no `cites` line. Agents applying the leaf need not read them.

## 1. Name the change

A change comes from the owner stating a value in a grilling or co-think, a retro's Law lens, a `new-ground` DR, a ruling that departed from precedent, or a principle no DR or ruling has weighed for a long time. Name its kind:

| Kind | What changes |
| --- | --- |
| **Add** | A new principle. |
| **Sharpen** | Better words for the same meaning; the slug stays. |
| **Supersede** | A new meaning: a new principle replaces an old one. |
| **Retire** | A principle goes, and nothing replaces it. |

Choose the flavour by the choice the principle guides: a technical choice goes to tech, a business choice to product. Read that flavour's index. When the project has no skill for that flavour yet, the change also **creates** it: there is no index to read, and the change must be an Add.

For Add, Sharpen and Supersede, write the new principle as one sentence. For Retire, write the reason it goes.

**Done when** the change has its kind, its flavour, and its sentence or reason, and you have read the index, or know the change creates it.

## 2. Draft the exact change

Draft every file and line the change touches, as text you can show:

- **Add.** A new slug, unused in the index and in the retired list. A new leaf, its line in the index under its group, and its line in the list of each axiom it applies to.
- **Sharpen.** Edit the leaf and its index line in place.
- **Supersede.** The new principle as an Add, and the old one retired as `superseded by <new-slug>`.
- **Retire.** Remove the leaf, its index line and its line in every axiom's list. Add a row to the flavour's `retired.md` in docs: in dydo, `dydo/law/<law>/retired.md`, where `<law>` is `tech` or the product's name.
- **Children.** Before you retire or supersede a principle, search every leaf's `cites` for its slug. Redraft each leaf that cites it to cite what replaces it or another broader principle, or list it under an axiom instead, in this same diff.
- **A new `retired.md`.** If the file is missing, draft it whole:

  ```
  ---
  area: general
  type: reference
  ---

  # <Flavour> Retired Principles

  A retired or superseded principle moves here and leaves its index. Slugs are never renamed or reused.

  | Slug | Statement | Retired or superseded by <slug> | Reason |
  | --- | --- | --- | --- |
  ```

- **A new skill.** Draft its whole `SKILL.md`, holding its first principle, never empty. For `<product>-principles`, the description is `"<Product>'s product principles, on what gets built and how. Use for a product call, or to check a spec against them."`, quoted. Draft, too, its line in every list the project keeps of its skills, such as a category README or a glossary.

**Done when** the whole diff exists as text: every file and every line, the axiom list lines, the retired row and every child leaf where there are some, and for a new skill its catalog lines.

## 3. Test the draft

Test the drafted text, every line it adds or changes in a leaf or the index, not the one sentence you started from:

- **F11's test.** For the principle, each bullet under it, and its index line: could a reasonable person choose otherwise in a given case and still be right? A principle that fails is no principle: file a ticket for the lint, test or gate that holds it, tell the owner, and stop. A bullet or index line that fails is redrafted to say only what the principle says, and the checkable rule gets its own ticket. Then name the value the principle can lose to.
- **The chain.** Every principle in the diff, children included, is in an axiom's list, or cites a broader principle, and following `cites` ends at a principle in an axiom's list. A chain that ends nowhere is rejected: tell the owner which axiom it lacks. Axioms and their lists are the owner's too.
- **Overlap.** An Add that an existing principle already says becomes a Sharpen of that one: go back to step 2.

A Retire with no child leaves only needs its reason.

**Done when** every line added or changed in a leaf or the index passes F11, every leaf in the diff names the value it can lose to and has a chain ending at a principle in an axiom's list, and no Add duplicates the index.

## 4. Get the owner's yes

- **The owner is here,** in a grilling or co-think. Show the whole diff, with each principle's F11 answer, the value it can lose to, its chain and its origin. Ask through the host's question tool. Write nothing until the owner answers yes to that exact text. If the owner changes the text, redraft it, test it again and ask again. If the answer is no, note it on the origin record and stop.
- **The owner is away.** Keep each draft on its origin record. Drafts reach the owner batched per Project, at the Milestone walkthrough or as one bundle, never one at a time. Each one is approved on its own.

**Done when** you hold the owner's yes to the exact text, in their own words.

## 5. Write and commit

1. Write the files exactly as approved. For a new skill, then run `node setup-skills.mjs` so both hosts find it.
2. Check the result. Every index line has its leaf, and every leaf has its index line. Every slug in `cites` and in an axiom's list has its leaf, and no leaf names an axiom. Every retired slug is gone from the index, from every `cites` and from every axiom's list. Run the project's docs check (`dydo check`).
3. Commit the change alone. The commit carries the owner's yes as a trailer, one line for each yes the change holds:

   ```
   Principle-Approved-By: <owner>: "<their words, verbatim>"
   ```

4. Link the commit on the origin record.

**Done when** the commit holds exactly the approved text, carries a trailer for each yes, and is linked on the origin record.

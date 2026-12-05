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

Every principle is the **owner's**: you prepare a change, the owner approves its exact text, and only then is it written. Case law, the axioms' own files and the retired list stay in docs.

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

  cites: `<slug>` (`<repository-root path of the file that holds it>`), ...
  origin: [<the ruling, grilling decision or DR it came from>](<link>)
  ```

**Slugs** are `<prefix>-<group>-<name>`. A group is the kind of choice the principle guides; an area is never part of the slug. A slug is never renamed or reused.

**cites** names the axioms or broader principles the leaf follows from, each by slug and by the repository-root path of the file that holds it, wherever the project keeps it. Agents applying the leaf need not read them.

## 1. Take the candidate

A candidate comes from the owner stating a value in a grilling or co-think, a retro's Law lens, a `new-ground` DR, or a ruling that departed from precedent.

Write it as one sentence, and choose its flavour by the choice it guides: a technical choice goes to tech, a business choice to product. Read the flavour skill's index. If the candidate is a product principle and the project has no `<product>-principles` skill yet, you will create it in step 5.

**Done when** the candidate is one sentence, its flavour is chosen, and you have read that flavour's index.

## 2. Test it

- **F11's test.** Could a reasonable person choose otherwise in a given case and still be right? If no, the candidate is checkable: it is no principle. File a ticket for the lint, test or gate that holds it, tell the owner, and stop. If yes, name the value it can lose to.
- **The chain.** It cites an axiom or a broader principle, and following `cites` from it ends at an axiom. A chain that ends nowhere is rejected: tell the owner which axiom it lacks. Axioms are the owner's too.
- **Overlap.** An existing principle that already says it gets sharpened instead: step 3's Sharpen.

**Done when** the candidate has its F11 answer, the value it can lose to, a chain ending at an axiom, and no duplicate in the index.

## 3. Draft the exact change

Draft every file and line the change touches, as text you can show:

- **Add.** A new slug, unused in the index and in the retired list. A new leaf, and its line in the index under its group.
- **Sharpen.** Same meaning, better words: edit the leaf and its index line in place. The slug stays.
- **Change the meaning.** A new slug and leaf. Retire the old one as `superseded by <new-slug>`.
- **Retire.** Remove the leaf and its index line. Add a row to the law's `retired.md` in docs: in dydo, `dydo/law/<law>/retired.md`, where `<law>` is `tech` or the product's name. If the file is missing, create it with this table:

  ```
  | Slug | Statement | Retired or superseded by <slug> | Reason |
  | --- | --- | --- | --- |
  ```

**Done when** the whole diff exists as text: every file, every line, and the retired row where there is one.

## 4. Get the owner's yes

- **The owner is here,** in a grilling or co-think. Show the diff, with its F11 answer, the value it can lose to, its chain and its origin. Ask through the host's question tool. Write nothing until the owner answers yes to that exact text. If the owner changes the text, redraft it and ask again. If the answer is no, note it on the origin record and stop.
- **The owner is away.** Keep each draft on its origin record. Drafts reach the owner batched per Project, at the Milestone walkthrough or as one bundle, never one at a time. Each one is approved on its own.

**Done when** you hold the owner's yes to the exact text, in their own words.

## 5. Write and commit

1. Write the files exactly as approved. For a new `<product>-principles` skill, write it with its first approved principle, never empty. Its description reads `"<Product>'s product principles, on what gets built and how. Use for a product call, or to check a spec against them."`, quoted. If the project lists its skills somewhere, such as a category README or a glossary, add it there, then run `node setup-skills.mjs` so both hosts find it.
2. Check the result. Every index line has its leaf, and every leaf has its index line. Every slug in `cites` exists. Every retired slug is gone from the index.
3. Commit the change alone. The commit carries one trailer for each principle it changes:

   ```
   Principle-Approved-By: <owner>: "<their words, verbatim>"
   ```

4. Link the commit on the origin record.

**Done when** the commit holds exactly the approved text, carries one trailer for each principle it changes, and is linked on the origin record.

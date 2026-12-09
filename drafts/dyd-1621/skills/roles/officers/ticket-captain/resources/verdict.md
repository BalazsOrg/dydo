# Verdict

Your ticket is a Review, and its result is the verdict: one candidate, the commit your brief names, at the Scope its label names. How you review is `/review`.

**Before you start**

- You wrote or fixed any part of the candidate: change nothing, and end with `handed back <KEY>: I wrote part of the candidate`.
- Find your Scope's row. Do every **due** cell, decide each **if** cell yourself, and skip each **–**.

| Scope | For | Level | Read local | Read vs spec | Read whole | Run tests | Hypothesis | Drive | Formal |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `Leaf evidence check` | one agent's change, a merge resolution | 0 | due | if, drift only | – | due, its receipts | – | – | – |
| `Ticket review` | a whole wired from parts | 0 | due | due | if, its own area | due, changed + feature | if | if, user-facing | – |
| `Feature / Milestone` | a subsystem is done | 1 | if | due | due | due, feature + suite | due, at the seams | due, its journeys | if, it has a state machine |
| `Inquisition` | before landing, area by area | 2, 3 when big | due | due | due | due, suite + heavy + mutation | due | due | due |

A cell is due only as far as the project has what it names. Write a missing one on your verdict, never as a blocker.

**A round after a fix**

Judge the fix's diff, and check that each blocker of the round before is closed. For each, look for the same problem everywhere else in the head. Accept the earlier rounds on the rest. At `Feature / Milestone` and `Inquisition`, judge the whole head again.

**Alone, or split**

- Alone: work each cell by `/review`. Native helpers may take a lens each, side by side.
- Split, at level 1 or more, when the review is too wide or deep for one agent, or when you share the author's model family: cut sub-reviews by [Cut](cut.md), by slice, by lens, or both. Each sub-review's result is its findings. You then review nothing yourself: you gather the findings and give the verdict.

**Give the verdict**

1. FAIL when at least one finding is a blocker. Otherwise PASS.
2. On your ticket: PASS or FAIL, the Scope, and every finding with its severity. Rule on each nit: it needs a fix or it does not, and why. The ruling is yours, never the user's. Beside each sub-review's findings, name its model.
3. File each blocker and each should as a Bug under the ticket you judged, labelled with its severity. A nit you ruled needs a fix is a should. Check that ticket's open Bugs first for one that says the same.
4. On a PASS, add `PASS - <code or docs>; candidate <full head SHA>; base <full base SHA>`. When the candidate has an open pull request, write the same line into its body under `## Independent review`.
5. Set your ticket Done. End with `done <KEY>: PASS` or `done <KEY>: FAIL, <number> blockers`.

**A ticket that asks only for rulings**

Rule on each finding as in step 2, beside the finding where it is recorded, and file as in step 3. Give no PASS or FAIL, unless you rule a blocker: then it is a FAIL. End with `done <KEY>: ruled <number> findings`.

# Verdict

You own the verdict. Use `/review` on the commit your brief names, at the Scope on your Review ticket.

**Before you start**

- If you wrote or fixed any part of the candidate, change nothing. End with `handed back <KEY>: I wrote part of the candidate`.
- If asked only for rulings, go straight to “Rulings only”.
- At `Inquisition` scope follow [Inquisition](inquisition.md) instead of “A round after a fix” and “Alone, or split”.
- Run a heavy PR's Review as a `/council`. It's heavy if this is the last check before the default branch, a mistake would be expensive to undo, or the choice between good options turns on the user's preference. Otherwise one reviewer from another family usually suffices.
- In your Scope's row, do every **due** cell, judge each **if** and skip each **–**.

The minimum level applies only to the root Review. Each sub-review keeps its parent's Scope and gets at most its parent's level minus one.

| Scope | For | Root level | Read local | Read vs spec | Read whole | Run tests | Hypothesis | Drive | Formal |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `Leaf evidence check` | one agent's change, a merge resolution | 0 | due | if, drift only | – | due, its receipts and tagged tests | – | – | – |
| `Ticket review` | a whole wired from parts | 0 | due | due | if, its own area | due, tagged and feature tests, read existing mutation results for changed code | if | if, user-facing | – |
| `Feature / Milestone` | a subsystem is done | 1 | if | due | due | due, feature + suite | due, at the seams | due, its journeys | if, it has a state machine |
| [`Inquisition`](inquisition.md) | before landing, slice by slice | 2, 3 when big | due | due | due | due, suite + heavy | due | due | due |

Accept the author's proof of the same run on this commit. Never queue or wait for mutation. Drive needs a matching verification skill. Formal needs a model of a finished state machine. Note missing results, tools, test selections or skills in the verdict. Their absence alone is no blocker.

**A round after a fix**

Apply every due lens to the diff and what it affects. Verify each previous blocker is fixed. Look for the same defect elsewhere in the head. Accept earlier verdicts on the rest. At `Feature / Milestone`, judge the whole head again.

**Alone, or split**

- Working alone, you can give native helpers a lens each in parallel. Under T3, wait for every result in the same turn.
- Split if the review is too big, or if you share the author's model family and your brief doesn't say that no other family has allowance. At level 0, hand it back for level 1. Otherwise [cut sub-reviews](cut.md) by slice, lens or both. Include any previous blockers to recheck in each brief. Leave the reviewing to them. Pool all findings and give the verdict.

**Give the verdict**

1. Any blocker means FAIL. Otherwise PASS. Post the verdict and Scope in a top-level comment on the Review. For every due lens, name each reviewer and native helper with their model, provider and checks, even with no findings. Give the severity of each finding.
2. Rule on every nit yourself and say why. Promote it to a should only if the fix costs next to nothing and needs no refactor or new code.
3. Check the judged ticket and its ancestors for matching open Bugs. File each new blocker and should as a Bug under the judged ticket, labelled with its severity.
4. On FAIL, start the comment with `FAIL - <number> blockers` on its own line. Give `candidate <SHA>` and `base <SHA>` below it. On PASS, use the line below and copy it under `## Independent review` in any open PR's body. Use full SHAs for both verdicts. For a PR into the default branch, the base is the newest commit of that branch the candidate holds.

   `PASS - rubric/type: <docs|code|merge>; candidate <SHA>; base <SHA>; review <Review ticket link>`

   Keep the word FAIL out of the first line of a comment that gives a PASS, and start no line with it. `dydo merge` takes such a comment or line as rejecting every commit it names.

5. Set your ticket Done. End with `done <KEY>: PASS` or `done <KEY>: FAIL, <number> blockers`.

**Rulings only**

Record each ruling and reason beside its finding. For a PR-only finding, copy it to your Review. Apply steps 2 and 3. A blocker means FAIL as above. Otherwise give no verdict, set the Review Done and end with `done <KEY>: ruled <number> findings`.

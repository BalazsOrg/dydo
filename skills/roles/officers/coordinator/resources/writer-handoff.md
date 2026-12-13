# A writer's handoff

Apply “Holds” and “One dispatcher” in `/wayfinder` before each action.
On receipt, restart, transfer and release, find the writer's current officer from the assignment.
Check the change ticket, PR, Reviews and merge. Stop on unclear authority, a hold or a refusal.
If another captain is that officer, route only missing work to it once. You still pace main-bound merges.
As officer, reconcile any [click request](click-request.md) even with missing records.
Follow active work and completed results. Stop on uncertainty. Resume at the first missing step.

- **Review outstanding or verdict received.** Follow “Resolve the current Review”. Never reopen a Review.
- **Merge pending.** Start “Land and close” at step 1.
- **Landed, checks outstanding.** Resume “Land and close” at step 6 on the verified merge SHA.

## Commission the Review

1. The writer makes the change mergeable, opens the PR and hands it back In Review.
   If opening requires a prior PASS, stop. The writer cannot supply a verdict.
   Match the returned key and SHA to the ticket, current PR head and writer's proof. Stop on mismatch.
   Check the branch is up to date with its target, conflicts resolved and gates run.
2. Choose the initial Scope and minimum level by the work, even if one writer integrated all parts.

   | Candidate | Scope | Minimum level |
   | --- | --- | --- |
   | Pre-landing examination of every area | `Inquisition` | 2, or 3 for large work |
   | A completed subsystem | `Feature / Milestone` | 1 |
   | A whole integrating parts | `Ticket review` | 0 |
   | One agent's leaf change | `Leaf evidence check` | 0 |

3. Open a fresh sibling Review each round, under the same parent or both at the root.
   Set one Scope label. Record the judged ticket, round, Scope, level, target, head and base in the assignment.
   Dispatch a fresh independent reviewer. At level 0 use a different model family from the writer.
4. The root reviewer records the verdict on the Review and files blockers and shoulds as Bugs
   under the change, each labelled with its severity. Only blockers hold up an ordinary change.
   On PASS the root reviewer replaces the pending or superseded line under `## Independent review`
   at verdict time with PASS, rubric, full head and base SHAs and a link naming the Review key.

**Review a repair.** After blocker fixes or a revert, commission a fresh Review at the previous Scope and level.
Have the reviewer apply all its lenses to the repair diff and its effects and check each defect elsewhere.
Feature / Milestone and Inquisition still cover the whole head. Every verdict names the full head.

## Resolve the current Review

Before acting on either verdict, trace the latest round ordered for this change, including extra rounds.
Ignore superseded reports even on the same head. Follow a pending Review without dispatching again.
Require that Review Done with the assigned independent root reviewer's verdict. Match the judged
ticket, round, Scope, level, target, base and exact head to the assignment and candidate.
Stop on missing or conflicting evidence. Only the current FAIL starts “After a FAIL”.
Only the current PASS starts “Land and close”. Skip actions already taken.

## After a FAIL

Count each round's authoritative FAIL once across this repair loop. Use the Review tickets,
including earlier failed rounds. PASS, a conflict itself and duplicate reports add nothing.
On the third FAIL, whatever the round number, compare prior blockers with the new evidence.
Reassess a stalled approach. Record your decision on that Review before continuing, even on restart.
Write `checkpoint: one more round, because …` with evidence of progress or the revised approach.
Use `escalated: …` only for a fundamental problem, new requirement or need for him.
A failure count alone never warrants escalation.

Return the change to its writer to set In Progress. Use a fresh writer if context is full or the approach was wrong.

- Have the writer repair broken behaviour, spec violations and security holes. After a security hole, require the security lens first next round.
- Open a Wayfinding ticket for a fresh captain to replan a fundamental problem or new requirement.
- Pass a need for his decision or context up at once by “4. Route out every judgement”.
  Block only dependent work. Its Bug waits for the answer.

Wait for every blocker Bug to be Done and proof on the repaired head. Follow “Review a repair”.

## Land and close

1. Require authority and all applicable approvals. For master await the coordinator's turn.
   For Project landing also apply “5. Pace merges and the landing”.
2. Repeat the checks in “Resolve the current Review”. Require its PASS on the exact PR head.
   Match the sole `## Independent review` PASS and Review link to that verdict, including rubric, head and base.
   Stop on a later pending round or FAIL, missing evidence or conflicting records, even on the same SHA.
3. Read the current tip from the target branch ref. Verify the assigned review base matches the verdict
   and is in that tip's history. Run all required gates on the reviewed head combined with that tip.
   Require green combined gates and green PR CI. Recheck the verdict, head, target and tip immediately
   before landing on either route. Stop on mismatch. If only the tip moved, repeat from step 1
   and rerun combined gates against the new tip without moving the reviewed head.
4. On conflict or a failed gate, stop and send the repair to the writer. Require proof and fresh
   review after repair or any head change, including a mended should.
   Use a `Leaf evidence check` for a small conflict resolution or a `Ticket review` to judge changes together.
5. Into `feature/*` pin both full SHAs with
   `dydo merge <pr> --match-head-commit <reviewed-head> --match-base-commit <checked-tip>`.
   Into master require a two-way declaration in the PR body for AFK merge. Stop if that authorised
   route is unavailable. The feature command refuses master. A one-way PR into master needs [His click](click-request.md).
6. Verify landing on the intended target. Watch hosted CI on the merge SHA. Only you mark the change
   Done once every required check is green on that commit, including after a rerun. On red follow “Red after landing”.

## Red after landing

Keep the change open. A landed click request stays ended throughout recovery.
Rerun the failed check once on the same merge SHA under the same conditions.

- If it passes, count the flake in DYTEST. File a CI finding if it repeats. Return to step 6.
- If something else failed or changed, establish what failed and which change caused it before acting.
- If the merge caused a reproducible failure, file a CI finding. Immediately revert a two-way change
  or follow the one-way recovery plan. Only then return the change for writer repair, proof and fresh review.
  After a revert, follow “Review a repair” before landing again.

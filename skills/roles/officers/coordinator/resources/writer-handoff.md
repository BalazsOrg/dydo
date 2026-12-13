# A writer's handoff

Apply “Holds” and “One dispatcher” in `/wayfinder` before each action.
On receipt, restart, transfer and release, find the writer's current officer from the assignment.
Check authority, the change ticket, PR, existing Reviews and merge. Check for an outstanding click.
Follow active work and completed results. Stop on uncertainty, a hold or a refusal.
If another captain is that officer, route only missing work to it once. You still pace main-bound merges.
As the writer's officer, reconcile any [click request](click-request.md) and resume at the first missing step.
Never reopen a Review.

## Commission the Review

1. The writer makes the change mergeable, opens the PR and hands it back In Review.
   If opening requires a prior PASS, stop. The writer cannot supply a verdict.
   Match the returned key and SHA to the ticket, current PR head and writer's proof. Stop on mismatch.
   Check the branch is up to date with its target, conflicts resolved and gates run.
2. Open a fresh sibling Review each round, under the same parent or both at the root.
   Set one Scope label. Record the judged ticket, round, Scope, level, target, head and base in the assignment.
   Dispatch a fresh independent reviewer. At level 0 use a different model family from the writer.
3. The root reviewer records the verdict on the Review and files blockers and shoulds as Bugs
   under the change, each labelled with its severity. Only blockers hold up an ordinary change.
   On PASS the root reviewer writes the matching one-line PASS under `## Independent review`
   in the PR body at verdict time, replacing the pending or superseded line. Include the rubric, full head
   and base SHAs and a link naming the Review key.

## After a FAIL

Use the original writer unless its context is full or the approach was wrong. In either case
dispatch a fresh writer instead. Have the writer set the change In Progress. Route each blocker by kind.

- Have the writer repair broken behaviour, spec violations and security holes.
  After a security hole, require the security lens first next round.
- Send a fundamental problem or new requirement up for replanning.
  As coordinator open a Wayfinding ticket for a fresh captain.
- Pass a need for his decision or context up at once by “4. Route out every judgement”.
  Block only dependent work. Its Bug waits for the answer.

If round three fails, compare prior blockers with the new evidence. Reassess a stalled approach
before continuing. Record your decision on that Review before opening round four, even on restart.
Write `checkpoint: one more round, because …` with evidence of progress or the revised approach.
Use `escalated: …` only for a fundamental problem, new requirement or need for him.
A failure count alone never warrants escalation.

Wait for every blocker Bug to be Done and proof on the repaired head. Commission a fresh Review
at the previous Scope and level. Have the reviewer apply all its lenses to the repair and check
for each defect elsewhere in the head. Feature / Milestone and Inquisition still cover the whole head.

## Land and close

1. Require authority and all applicable approvals. For master wait for the coordinator's turn.
   For Project landing also apply “5. Pace merges and the landing”.
2. Trace the latest round ordered for this change through its assignment, including any extra round.
   Require that Review Done with the assigned independent root reviewer's PASS for this ticket,
   round, Scope, level, target and exact PR head. Match the sole `## Independent review` PASS
   and Review link to that verdict, including rubric, head and base.
   Stop on a later pending round or FAIL, missing evidence or conflicting records, even on the same SHA.
3. Read the current tip from the target branch ref. Verify the assigned review base matches the verdict
   and is in that tip's history. Run all required gates on the reviewed head combined with that tip.
   Require green combined gates and green PR CI. Recheck the verdict, head, target and tip immediately
   before landing on either route. Stop on mismatch. If only the tip moved, repeat from step 1
   and rerun combined gates against the new tip without moving the reviewed head.
4. On conflict or a failed gate, stop and send the repair to the writer. Require proof and fresh
   review after repair or any head change, including a mended should.
   For conflict hunks use a `Leaf evidence check` for a small resolution
   or a `Ticket review` when the changes need judging together.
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

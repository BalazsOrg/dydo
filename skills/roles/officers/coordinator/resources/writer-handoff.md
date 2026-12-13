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
2. Open a fresh Review beside the change each round. Give it the same parent, or keep both at the root.
   Set one Scope and dispatch a fresh independent reviewer with the head and base.
   The root reviewer records the verdict on the Review and files blockers and shoulds as Bugs
   under the change, each labelled with its severity.
3. On FAIL, return the change to the writer to set In Progress and repair. Check progress after a third FAIL.
   Route decisions by “4. Route out every judgement”. A failure count alone never calls for him.
   Wait for every blocker Bug to close Done and proof on the repaired head before a fresh round.
4. Only blockers among the findings hold up an ordinary change. The writer may mend a should now.
   Any changed head needs proof and fresh review, including a mend or a merge repair.

## Land and close

1. Require authority and a completed independent Review with PASS on the exact head.
   Require green gates on the combined tree and all applicable approvals before merging.
   For Project landing also apply “5. Pace merges and the landing”.
2. For master wait for your turn. Immediately before landing, check the head, current target and combined tree again.
   On drift stop the merge and reassess the candidate. Send conflicts and real gate failures back to the writer.
   Return to “Commission the Review” for the repaired head.
3. Into the feature branch use `dydo merge` pinned to the reviewed head.
   Into master land a two-way change only by an authorised route.
   For a one-way change into master follow [His click](click-request.md).
4. Verify the merge on the intended target. Watch hosted CI on the merge SHA.
   On red keep the change open. Follow the recovery procedure for that route before returning a repair to the writer.
   Only you mark the change Done once the merge checks are green, including after a rerun.

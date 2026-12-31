# A writer's handoff

Apply “Holds” and “One dispatcher” in `/wayfinder` before each action.
On receipt, restart, transfer and release, find the writer's current officer from the assignment.
Check the change ticket, PR, Reviews, merge and any revert. Stop on unclear authority, a hold or a refusal.
If another captain is that officer, route only missing work to it once. You still pace merges into the default branch.
As officer, reconcile any [click request](click-request.md) even with missing records.
Follow active work and completed results. Stop on uncertainty. Resume at the first missing step.

- **Review outstanding or verdict received.** Follow “Resolve the current Review”. Never reopen a Review.
- **Merge or restoration pending.** Start “Land and close” at step 1, even after repair review.
- **Landed, checks outstanding.** Resume “Land and close” at step 6 on the resulting commit.

## Commission the Review

1. The writer makes the change mergeable, opens the PR and hands it back, still In Progress.
   If opening requires a prior PASS, stop. The writer cannot supply a verdict.
   Match the returned key and SHA to the ticket, current PR head and writer's proof. Stop on mismatch.
   Check the branch is up to date with its target, conflicts resolved and gates run.
2. Choose the initial Scope and minimum level by the work, even if one writer integrated all parts.

   | Candidate | Scope | Minimum root level |
   | --- | --- | --- |
   | Pre-landing examination of every area | `Inquisition` | 2, or 3 for large work |
   | A completed subsystem | `Feature / Milestone` | 1 |
   | A whole integrating parts | `Ticket review` | 0 |
   | One agent's leaf change | `Leaf evidence check` | 0 |

3. Open a fresh Review each round beside the change, under the same parent. Start its title with `Review <change key>:`.
   Set one Scope label. Record the judged ticket, round, Scope, level, target, head and base in the assignment.
   Dispatch a fresh independent reviewer. Choose its model family by “Reviews” in
   `skills/roles/officers/ticket-captain/resources/roster.md` from the repository root.
4. The root reviewer posts the verdict in a top-level comment on the Review and files blockers and shoulds as Bugs
   under the change, each labelled with its severity. Only blockers hold up an ordinary change.
   On PASS the root reviewer replaces the pending or superseded line under `## Independent review`
   at verdict time with PASS, rubric, full head and base SHAs and a link naming the Review key.

**Review a repair.** After blocker fixes or a revert, commission a fresh Review at the previous Scope and level.
Have the reviewer apply all its lenses to the repair diff and its effects and check each defect elsewhere.
Feature / Milestone and Inquisition still cover the whole head. Every verdict names the full candidate and base SHAs.

## Resolve the current Review

Before acting on either verdict, trace the latest verdict round ordered for this change, including extra rounds.
A Review opened only for rulings is no verdict round. Handle it by “Settle every finding”.
Ignore superseded reports even on the same head. Follow a pending Review without dispatching again.
Require that Review Done with the assigned independent root reviewer's verdict. Match the judged
ticket, round, Scope, level, target, base and exact head to the assignment and candidate.
Stop on missing or conflicting evidence. Only the current FAIL starts “After a FAIL”.
Only the current PASS starts “Land and close”. Skip actions already taken.

## Settle every finding

Before landing, list every finding on this change, including those on the PR and any filed since the PASS.
For unruled findings, open `Review <change key>: rulings only` with a fresh independent reviewer.
Wait for every ruling.

- **A blocker.** That Review ends as a FAIL. Follow “After a FAIL”.
- **No blocker.** It closes Done without a verdict. The current PASS stands. Check it again by “Resolve the current Review”.

## After a FAIL

Count each round's authoritative FAIL once across this repair loop. Use the Review tickets,
including earlier failed rounds. PASS, a conflict itself and duplicate reports add nothing.
On the third FAIL, whatever the round number, compare prior blockers with the new evidence.
Reassess a stalled approach. Record your decision on that Review before continuing, even on restart.
Write `checkpoint: one more round, because …` with evidence of progress or the revised approach.
Use `escalated: …` only for a fundamental problem, new requirement or need for him.
A failure count alone never warrants escalation.

Return the change to its writer. Use a fresh writer if context is full or the approach was wrong.

- Have the writer repair broken behaviour, spec violations and security holes. After a security hole, have every lens check the fix first next round.
- Open a Wayfinding ticket for a fresh captain to replan a fundamental problem, new requirement or missing prerequisite.
- Pass a need for his decision or context up at once by “4. Route out every judgement”.
  Block only dependent work. Its Bug waits for the answer.

Wait for every blocker Bug to be Done and proof on the repaired head. Follow “Review a repair”.

## Land and close

1. Check your authority. For the default branch await the coordinator's turn.
   For Project landing also apply “5. Pace merges and the landing”. Check for a revert, including on restart.
   After a revert, stop and keep the change open unless an authorised route can undo the revert and
   restore the original change with the reviewed repair on the original target.
2. Repeat “Resolve the current Review”. Require PASS on the PR head, or on an earlier commit that only clean syncs follow. Stop on a later pending round or FAIL.
   Then follow “Settle every finding”. Stop while any ruling is missing.
   Match the sole `## Independent review` PASS and Review link to that verdict, including rubric, head and base.
3. Read the target branch ref. Require its tip to contain the reviewed base.
   - Into `feature/*`, combine the head with the tip in scratch. Keep the PR head fixed.
   - Into the default branch, if the head lacks the tip, have the writer merge it into the PR branch
     and push before checks, unless [a third forced re-sync puts it on hold](forced-resync.md). On conflict follow step 4.
     A clean sync keeps an ordinary PASS. On a changed Project landing, stop for fresh review, Walkthrough and acceptance.
   - As the writer's officer, run “Final check” in `/pr` on the hosted body. Mark a draft ready only on success.
     Require green PR CI and all gates green on the exact combined tree, including any restoration.
     Recheck verdict, head, target and tip immediately before landing. Stop on mismatch.
     If only the tip moved, restart at step 1.
4. On conflict or a failed gate, stop and return to the writer. The repair, even of a should, needs proof and fresh review.
   Use a `Leaf evidence check` for a small conflict resolution or a `Ticket review` to judge changes together.
5. Pin the full PR head and checked target tip SHAs. After a revert use only the restoration route in step 1.
   On any target, only the user merges a one-way PR or one they've reserved. Ask by [His click](click-request.md) and resume at step 6 once it lands.
   For an authorised two-way merge use `dydo merge <pr> --match-head-commit <pr-head> --match-base-commit <checked-tip>`.
   It cannot undo a revert. Into the default branch (`master` or `main`) it asks for more, as `dydo/reference/dydo-merge-into-master.md` says. Stop if it refuses.
   If it says the merge may have landed, check that the PR is still open at the pinned head and still targets the branch you meant.
   If not, stop and read that branch. If so, run the same command again. If that answer is lost too, read the branch instead of a third run.
6. Verify the commit on the intended target against both pins and the checked tree. After a revert, even on restart,
   verify that commit restores the original change with the reviewed repair on the original target. Keep open on mismatch or doubt.
   Watch hosted CI on that SHA. Only you mark the change Done once all required checks there are green. On red follow “Red after landing”.

## Red after landing

Keep the change open. A landed click request stays ended throughout recovery.
Rerun the failed check once on the same merge SHA under the same conditions.

- If it passes, note the flake in one line on the change ticket. Search Linear for the check's name and file a CI finding if it has flaked before. Return to step 6.
- If something else failed or changed, establish what failed and which change caused it before acting.
- If the merge caused a reproducible failure, file a CI finding. For a two-way change, revert immediately
  and write `reverted: <gate> red on <merge SHA>` on the change ticket. For a one-way change, follow the recovery plan.
  Only then return the change for writer repair, proof and fresh review.
  For a repeat mistake, have the writer add a lasting lint, test or rule unless one already prevents it.
  After a revert, follow “Review a repair”, then restart “Land and close” at step 1.

# Merge

The writer returned `ready` for a separate PR. The part stays In Progress during its review.

**Review it**

Open each Review beside the part. Start its title with `Review <part key>:`. [Brief](brief.md) a fresh independent reviewer.

- Choose Scope by [Verdict](verdict.md). After a fix, keep Scope and level.
- Conflict resolution takes `Leaf evidence check` if small, `Ticket review` if changes need judging together.
- PASS or rulings only → “Before merging”.

**The verdict is FAIL**

Route each blocker as soon as it appears.

- Replan a part with a fundamental problem, new requirement or missing prerequisite before repair. If that exceeds your ticket, [hand it back](cut.md).
- For a decision only the user can make, [Ask](ask.md) at once.
- Return repairs to the writer with their Bugs. Replace the writer if its context is full or the approach was wrong. After a security hole, have every lens check the fix first next round.

**Third FAIL.** Compare new evidence with prior blockers. Reassess if stalled. Record one line on the Review that gave the third FAIL, whatever its round number.

- `checkpoint: one more round, because …` for progress or a revised approach.
- `escalated: …` only for a fundamental problem, a new requirement or a decision reserved for the user.

Start a fresh Review once any escalation is resolved, all blockers are fixed and the writer proves the new head.

**Before merging**

- Record outstanding findings, including those on the PR. Open `Review <part key>: rulings only` for unassigned findings. Wait for every ruling. Any blocker means FAIL.
- Follow the PR’s PASS to the completed root Review. Verify independence from dispatch and authorship records. Match ticket, contract, round, Scope, rubric, reviewed commit and base. The PR head is that commit, or a later one that adds only clean syncs. The target must contain that base.
- Require one current PASS, zero blockers and complete, consistent evidence. A matching FAIL or superseding round blocks the merge, even if the round is pending.

For the default branch follow [Land and close](../../coordinator/resources/writer-handoff.md#land-and-close).

**Merge into `feature/*`**

1. Pin the target tip. As the writer's officer, run “Final check” in `/pr` on the hosted body and mark a draft ready only on success. Merge the PR head into a local scratch branch at that tip and run the gates there. Never move the PR head.
2. Recheck “Before merging”.
   - Only the user merges a one-way PR or one they've reserved. Follow [His click](../../coordinator/resources/click-request.md) to verify, ask, then record the request on the change ticket. Continue at step 3 once it lands.
   - For an unreserved two-way PR, run this command as the writer's officer once the gates and PR CI are green.

     `dydo merge <pr-number> --match-head-commit <full PR head SHA> --match-base-commit <full target tip SHA>`

3. Verify both parents in order (pinned tip, PR head). After a revert, even for a manual merge, verify the landed commit restores the original change with its reviewed repair on the original target. Keep open on mismatch or doubt.
4. Watch hosted CI on the merge commit. Once all required checks pass, mark the change and all wired parts Done.

**When the merge goes wrong**

- **Conflict or failed gate before merge.** Return it to the writer for repair and fresh review.
- **Stale target.** Only a confirmed refusal before writing permits a retry. Recheck the PASS and restart at step 1.
- **The merge may have landed.** The command says so when GitHub's answer is lost. Before a second run, check that the PR is still open at the head you named and still targets the branch you meant, because the two SHAs don't name that branch: if not, stop and read the branch you meant; if so, run the same command again, and if that answer is lost too, read the branch instead of a third run.
- **Unexpected parents or tree.** Keep the ticket open. Never retry. Verify the landed SHA and parents. Compare the intended tree, the automatic merge of the actual parents and the landed tree. Check the PASS, required gates and receipt, hosted CI and feature tip. Resume only if all agree. Seek independent judgment on confirmed deviations, even with green CI.
- **Failed CI.** Rerun once on the same commit under the same conditions. If green, note the flake in one line on the change ticket. Search Linear for the check's name and file a CI finding if it has flaked before. If the failure changes, establish the cause first.
- **Reproducible failure caused by the merge.** File a CI finding. For a two-way change, revert immediately and write `reverted: <gate> red on <merge SHA>` on the change ticket. For a one-way change, follow the recovery plan. Return to the writer for repair and fresh review. For a repeat mistake, have the writer add a lasting lint, test or rule unless one already prevents it.

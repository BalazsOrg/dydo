# Merge

A part ended with `ready`: its writer made it mergeable, and it waits In Review. You accept it into your branch.

**Review it**

Open a new Review ticket beside the part, under your ticket. Choose its Scope by [Verdict](verdict.md)'s table and dispatch a fresh reviewer by [Brief](brief.md).

- After a fix, keep the previous round's Scope and level.
- After a merge conflict, use a `Leaf evidence check` for a small resolution, or a `Ticket review` when the changes need judging together.
- On a PASS or a rulings-only return, check “Before merging” below.

**The verdict is FAIL**

Each blocker is a Bug under the part. Send the part back to its writer. Dispatch a fresh writer when the original writer's context is full or the approach was wrong.

**After the third FAIL**, compare the previous blockers with the new evidence. If the work is progressing, allow another round. If it has stalled, reassess the approach.

On that third failed Review, record `checkpoint: one more round, because …` or `escalated: …` before dispatching round four. Escalate only a fundamental problem, a new requirement or a decision that belongs to the user. A failure count alone never warrants escalation.

**Where the right course is clear, take it. Involve the user only when you need their judgment, usually to settle a trade-off.**

Wait for any escalation to be resolved. Once every blocker is fixed and the writer has proved the new head, start a fresh Review by “Review it”.

**Before merging**

- Record any unruled finding, including one on the PR. For findings still unassigned, open a Review beside the part for rulings only and dispatch a fresh independent reviewer by [Brief](brief.md). Wait for every ruling. A blocker goes to “The verdict is FAIL”. Otherwise recheck the original verdict.
- Require the root Review named by the PR's PASS line to be Done with a single applicable PASS and zero blockers. Verify independence from dispatch and authorship records. Match the judged ticket and contract as briefed, round, Scope, rubric, full head and reviewed base. The target must contain that base.
- Stop for missing, contradictory or stale evidence, a matching FAIL or a superseding round, even one still pending on the same head.

**Merge it**

These steps apply only to a `feature/*` target.

1. Pin the target's current tip separately from the reviewed base. On an unpublished scratch branch at that tip, merge the reviewed head cleanly. Run the required gates on the combined tree without moving the PR head.
2. Recheck “Before merging” immediately before writing. Run `dydo merge <pr-number> --match-head-commit <full reviewed head SHA> --match-base-commit <full target tip SHA>`.
3. Only a confirmed refusal before writing due to a stale target pin permits another attempt. Recheck the PASS and repeat from step 1 on the new tip.
4. If the write is uncertain or the merge landed with unexpected or unconfirmed parents, stop. Keep the ticket open. Never repeat a completed write. Follow “Check what landed”.
5. Watch hosted CI on the actual merge commit. Once all required checks are green, set the change and the parts wired into it Done.

**Check what landed**

Identify the landed SHA. Compare the merge's parents with the pinned target and reviewed head, in that order. Compare the intended tree, the automatic merge of the actual parents and the landed tree. Verify the exact-head PASS, combined checks and receipt for the required selection, hosted checks on the landed SHA and the feature tip.

Keep unknowns open. Resume ordinary completion only if both pins and all evidence agree. Refer a confirmed departure for independent disposition even if the trees match and checks are green. A discrepancy alone proves no reproducible failure.

**When the merge goes wrong**

- **Before the merge.** A conflict or a failed gate goes back to the writer. Have the repair reviewed by a fresh reviewer.
- **After the merge.** Rerun the failed check once on the same commit, under the same conditions.
- **It passes.** Count the flake in DYTEST. File a CI finding when it repeats.
- **Something else failed or changed.** Establish what broke and which change caused it before acting.
- **The merge caused a reproducible failure.** File a CI finding. Revert a reversible change immediately or follow the recovery plan for an irreversible one. Send the change back to its writer for repair and fresh review.

Set the part Done only when all required checks are green on the merge commit.

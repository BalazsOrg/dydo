# Merge

A part ended with `ready`: its writer made it mergeable, and it waits In Review. You accept it into your branch.

**Review it**

Open a new Review ticket beside the part, under your ticket. Choose its Scope by [Verdict](verdict.md)'s table and dispatch a fresh reviewer by [Brief](brief.md).

- After a fix, keep the previous round's Scope and level.
- After a merge conflict, use a `Leaf evidence check` for a small resolution, or a `Ticket review` when the changes need judging together.
- On a PASS, merge it.

**The verdict is FAIL**

Each blocker is a Bug under the part. Send the part back to its writer. Dispatch a fresh writer when the original writer's context is full or the approach was wrong.

Once every blocker is fixed and the writer has proved the change, dispatch a fresh reviewer.

**After the third FAIL**, compare the previous blockers with the new evidence. If the work is progressing, allow another round. If it has stalled, reassess the approach.

Record your decision on the Review ticket. Escalate only a fundamental problem, a new requirement or a decision that belongs to the user. A failure count alone never warrants escalation.

**Where the right course is clear, take it. Involve the user only when you need their judgment, usually to settle a trade-off.**

**Merge it**

1. Run the required gates on the reviewed change combined with the target branch's current tip.
2. Merge with `dydo merge <pr-number> --match-head-commit <the SHA the PASS names> --match-base-commit <the target's tip>`.
3. If the target has moved, repeat from step 1.
4. Watch hosted CI on the merge commit. When it is green, set the part Done.

**When the merge goes wrong**

- **Before the merge.** A conflict or a failed gate goes back to the writer. Have the repair reviewed by a fresh reviewer.
- **After the merge.** Rerun the failed check once on the same commit, under the same conditions.
- **It passes.** Count the flake in DYTEST. File a CI finding when it repeats.
- **Something else failed or changed.** Establish what broke and which change caused it before acting.
- **The merge caused a reproducible failure.** File a CI finding. Revert a reversible change immediately or follow the recovery plan for an irreversible one. Send the change back to its writer for repair and fresh review.

Set the part Done only when all required checks are green on the merge commit.

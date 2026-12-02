# Merge

A part ended with `ready`: its writer made it mergeable, and it waits In Review. You accept it into your branch.

**Review it**

Open a Review ticket beside the part, under your ticket, with its Scope by [Verdict](verdict.md)'s table, and dispatch a fresh captain onto it by [Brief](brief.md). After a conflict, the new head's Review is a `Leaf evidence check`, or a `Ticket review` when both sides changed the same area.

- FAIL: the blockers are Bugs under the part. Send the part back to its writer's thread with `t3_thread_send`; a fresh agent when the writer's context is full or a blocker says the approach was wrong.
- PASS: merge it.

**Merge it**

1. Merge with `dydo merge <pr-number> --match-head-commit <the SHA the PASS names> --match-base-commit <the target's tip>`.
2. When hosted CI is green on the merge, set the part Done.

**It does not go clean**

- A conflict: send the part back to its writer, as for a FAIL.
- Red CI on the merge: rerun it once. Red again: revert the merge, and send the part back to its writer.

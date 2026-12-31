---
area: guides
type: guide
---

# Working-Tree Standard

- How a Project's work moves through branches, worktrees, commits and merges; every rule here is a claim.

## Invariants

- No self-review. An agent never reviews its own work or rules on findings about it: its own context biases it, and a fresh context catches what it can't. A leaf's evidence check is a fresh seat the officer sends. Each level checks for itself, never taking a lower level's verdict as its proof. A captain that splits only orchestrates.
- One writer per worktree, and commits touch owned paths only.
- Every commit a writer makes on a ticket branch is named `<KEY>: <what>`, a fix commit carrying the key of the Bug it fixes, and is kept unsquashed; a merge commit keeps the subject `dydo merge` or Git gives it. Merges are merge commits only, never squash or rebase.
- Keep the assigned branch. Otherwise start `<KEY>-<slug>` off the feature branch or, for an atomic ticket, the default branch. Record the branch, base SHA and worktree path on the ticket before editing. The captain attaches the PR link to the ticket.

## Branches

- The coordinator opens `feature/<project-slug>` from the default branch before the first ticket branch.
- After a PASS on any target, only the user merges one-way or reserved PRs. The writer's officer merges the rest. Into `feature/*`, use `dydo merge` once checks pass.
- The landing candidate is the feature branch with the current default branch merged in, the exact tree to land.

## Delivery scale and evidence

- Size each review round to the work. A small leaf without its own PR may need no separate review.
- The author proves with receipts and a fresh reviewer judges through lenses; nothing is re-run the same way, and a DYTEST result for the same tree counts as proof unless later changes put it in doubt.

## Delegation

- Dispatch AFK captains in child threads by `delegate_task`. Only the coordinator launches an envoy for a session with the user, in a fresh top-level thread by `t3_thread_launch`. A native helper shares its holder's checkout, and the holder commits.
- Each parallel lane, and each sub-ticket with children, works in its own worktree; serial work under one ticket reuses its ticket's.
- Under T3, a native foreground sub-agent only when its dispatcher waits for it within its own turn, and no native background sub-agents; a dispatcher waiting on a native child, or a child awaiting a result it owns, stays in its turn until the result arrives.
- A native child lives only inside its dispatcher's turn and cannot call `delegate_task`. On `parent_not_active`, it reports the need to its dispatcher. Follow “One dispatcher” in `/wayfinder`. Only the owner dispatches, after checking current authority and existing active or completed work.
- Honour any concurrency limit in the brief. On `429 turn_rate_limit_exceeded`, retry in a few minutes with fewer agents.
- Every agent dispatched onto a ticket is its captain. A native helper holds no ticket.
- At level 0, pass a Question to your officer, who opens it under your ticket and records a known answer and source there or dispatches a researcher. Above level 0, open and dispatch it yourself. See Ask in `/ticket-captain` for the one-line exception.
- Within its contract and assigned level, a captain decides whether to divide its own work. Split work too big for one agent into parts that each fit one agent. Keep work that needs the same understanding together. Work that fits one agent stays whole unless other work waits on it and the parts share little enough to run in parallel.
- If a coherent split requires changing the ticket's contract or moving work between siblings, the captain hands it back. The officer above decides changes to the cut it handed out. Above a top-level captain, a fresh Wayfinding captain decides the cut. The coordinator opens the Wayfinding ticket and sequences the work.
- More depth is a separate request. A level-0 captain dispatches no captains. A captain that needs more depth hands its ticket back to its officer with `needs level <m>`. No agent raises its own level.
- A parent at level n can assign or raise a child's level up to n−1. If the child needs more, the parent asks its own officer for more depth. Repeat up the chain as needed. For an unchanged cut the coordinator grants its captain the requested level. Resume the same captain at each step.
- A sub-captain works inside its ticket's contract, owned paths and gates, and commits its own work.
- A sub-captain whose brief wires its work into a larger change returns the proved head without a PR. Otherwise it opens a PR. The writer never merges its own change.
- There is no global cap on depth. The practical ceiling is coordinator → captain → sub-captain → second-order sub-captain, each with its native helpers. Treat harmful nesting or a deeper sub-captain's failure as a finding.

## Merging

- A conflict-free merge into the feature branch is proved by the combined gates on the merge SHA plus hosted CI on the `feature/**` push; there is no merge review.
- `dydo merge` merges only when the Review is Done with a PASS on the head, or on an ancestor whose later commits are all clean syncs with their second parent already in the target, the merge with the tip is clean, and DYTEST holds a green receipt keyed by the combined tree when the PR changes source [the project has DYTEST cover](../reference/dydo-merge-dytest.md); any other PR lands with a note that it is not covered. It refuses a hand-shaped merge, and there is no `--verify`.
- A conflict is resolved only on the ticket branch, under a fresh review of its hunks.
- A merged change is Done when hosted CI is green on the merge SHA and, for source DYTEST covers, DYTEST holds a green receipt on the merge tree; no ticket stands for the merge.
- Rerun the failed check once on the same merge SHA under the same conditions. Green means a flake. If the failure changes, establish its cause before acting.
- If the same failure recurs and the merge caused it, the writer's officer files a CI finding and acts by kind.
  - **Two-way.** Revert at once and record `reverted: <gate> red on <merge SHA>` on the change ticket.
  - **One-way.** Follow the recovery plan.
- After a revert, the writer repairs the change on the ticket branch. Restore the original change with its repair, get fresh review and land both on the same target. Follow the commands `dydo merge` prints, explained under Reverted work in [the delivery commands](../reference/dydo-commands-delivery.md#dydo-merge).
- A one-way PR, one whose revert doesn't undo its effect, needs his click and carries a recovery plan. One-way kinds: data migrations; publishing a package or a public API; anything sent outside the repo; secrets; history rewrites; changes to what guards the default branch (CI, branch protection, release workflows, the guard).
- The writer's officer merges an unreserved two-way PR into the default branch (`master` or `main`) AFK once it has a PASS on the head or an ancestor, gates green on the combined tree with its current tip, CI green, and a body declaring it two-way.
- The coordinator paces merges into the default branch one at a time. Recheck its tip just before landing. Hold a PR forced to re-sync a third time while the coordinator sequences the colliding work.

## Cleanup

- After a merge, the captain archives only [eligible branches and worktrees](../reference/dydo-commands-worktrees.md#dydo-archive) it created. Use `dydo archive worktree <path>` for a linked worktree and its attached branch, or `dydo archive branch <name>` for a branch that is not checked out. Both commands can delete the same-name branch on the selected remote.
- Never ask the user to delete a worktree. T3 cleans up the ones in its own folder: the archive commands leave them alone and say so, and there is nothing for you to do. Leave any other refused target in place.
- T3 deletes ignored files with the worktree, `dydo/agents/` included. Summarise results on the ticket before cleanup. Keep generated output in scratch or CI artifacts.
- Find the archive ID with `dydo archive list`. Use `dydo archive restore <id>` to restore locally. `archive branch` and `archive worktree` entries expire after 30 calendar days, uncommitted-work entries after 90. Only a later `archive branch`, `archive worktree` or `archive clean` run without `--dry-run` purges complete entries past expiry.

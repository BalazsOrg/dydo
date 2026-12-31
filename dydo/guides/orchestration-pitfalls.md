---
area: guides
type: guide
---

# Orchestration Pitfalls

Failure modes seen when several agents deliver one Project in parallel. They are stated against the
model that governs delivery here: one captain owns one ticket end to end, a coordinator coordinates and
implements nothing (H5), a fresh reviewer gates every candidate, and Git isolation keeps concurrent work
apart - one writer per worktree, commits touching owned paths only.

## 1. The coordinator picks up a file

**Symptom:** the session holding the plan makes "one small fix" itself, and the Project's history
contains a change nobody reviewed independently.

**Mechanism:** coordination and authorship collapse into the same context. If the coordinating session also judges what it writes, independence is lost, and its checkout becomes a
second writer in a tree someone else owns.

**Rule:** the coordinator sequences captains and paces their merges (H5). Every edit inside a ticket's
owned paths belongs to its captain, which commits its native helpers' work, and a fresh reviewer judges. The map holder
updates the map in Linear and reconciles affected ticket contracts and feature specs.

## 2. A branch cut from the wrong base

**Symptom:** a captain reports that required code or doctrine is missing, or a PR carries a diff nobody
asked for.

**Mechanism:** a worktree starts from a revision, not from another checkout's uncommitted state. A
branch cut from a stale base, or from the wrong branch entirely, cannot see a prerequisite that has not
merged.

**Rule:** cut from the ticket's base branch and post branch, base SHA and worktree path on the ticket
before the first edit. Keep the ticket blocked in Linear until its blockers land, and bring the later prerequisite in by a merge commit on the ticket branch, preserving existing commit SHAs.

## 3. A whole-tree `git add`

**Symptom:** a commit carries another writer's unfinished edits, or a later cleanup reverts them.

**Mechanism:** a shared checkout holds several authors' unstaged work, and broad staging turns that
temporary union into permanent history.

**Rule:** stage the paths you own, by name. One writer per worktree; edits you meet that you do not own
are left where they are and reported. Before committing, read `git diff --cached --name-only` and
`git log -1`: someone else's staged files ride into your commit even when you stage by name, and
someone else's commit may already hold your change.

## 4. Disjoint paths, shared gates

**Symptom:** a ticket's build or documentation gate fails on a sibling's incomplete change.

**Mechanism:** builds, documentation validation and generated output are whole-tree gates. Two
Tickets can own strictly different files and still meet inside one compiled artifact, one hub, or one
test file.

**Rule:** name the shared surface in the plan, express it as a blocking relation, and sequence the
merges. Parallelize only where file ownership and gates are both independent.

## 5. A reviewer who is not fresh

**Symptom:** a PASS from a session that helped shape the change, or a second PASS from the reviewer who
issued the first.

**Mechanism:** independence is independence of *context*. A reviewer holding the writer's context
inherits its blind spot, and one revisiting its own verdict is defending it.

**Rule:** every verdict comes from a fresh reviewer, given the rubric the change targets, reading the
candidate rather than the story told about it, taking the gates at this stage's scale rather than a
claimed green. The review block names the model, so who judged what stays observable later.

## 6. "PASS with notes"

**Symptom:** a merge on a verdict that carried leftovers nobody answered, or a candidate on its
eighth review pass.

**Mechanism:** an unlabelled note is a finding nobody owns; it slips into the integrated state, where
it costs more to find. Making every note a FAIL is the opposite failure: each nit becomes a fix round,
the PR grows, and the same candidate keeps failing.

**Rule:** every finding carries a severity and an answer
([DR 058](../project/decisions/058-review-severities-blocker-should-nit.md)). Only a `blocker` FAILs, and it becomes a `Bug` under the ticket judged; a
`should` becomes its own ticket the Project's landing waits on; a `nit` is one line on the record,
listed at the final walkthrough. Fixes are deferred, never dropped. There is no verdict between PASS
and FAIL.

On the Review that gave the third FAIL, whatever its round number, the officer records one line
before the next round. By default, the officer orders one more round and writes
`checkpoint: one more round, because …`. The officer escalates and writes `escalated: …` instead
only when a blocker is fundamental, is a new requirement or requires the user's involvement.

## 7. Silent waiting, and its opposite

**Symptom:** a ticket sits in progress with no comment for hours, or a question that the plan already
answers arrives at the user.

**Mechanism:** an agent that meets fog can neither wait for an answer nor invent one. Both failures come
from skipping the middle: discovery first, then a question that is on the record.

**Rule:** run bounded discovery - the Decision Records, the Project spec, any applicable feature spec,
the ticket's links, the glossaries
(the root, then the area glossaries the work touches), the code - and only when it comes up empty file a Question Ticket listing what you searched, wire it as a
blocker, then release with branch pushed, resume SHA posted, the worktrees the captain or its sub-captains
made (lanes, merge checkouts, temp checkouts) cleaned with `dydo archive clean --dry-run <worktree>`, then
`dydo archive clean <worktree>`, run from outside that tree, parent Todo and unassigned. The worktree the
captain's thread runs in belongs to T3: leave it. The coordinator resumes blocker-cleared work on its next wake (H5). Settle operational conflicts by
precedence. The user's live instruction comes first, followed by the Decision Record. Next, consult
the Project spec and any applicable feature spec together. Then come the ticket contract, the
principles skills and existing code, in that order. The contract keeps a frozen quote from each
applicable spec section and links to that section. If the specs disagree or the contract conflicts
with a governing spec, hold the affected work and return the conflict to the captain or map holder
for [reconciliation](./troubleshooting.md#reviewed-intent-failures).
The ladder is sub-captain → its officer → commissioning officers → user, and the user is
reached for a conflict with a Decision Record, live external state no agent can coordinate, or authority
the contract cannot supply.

## 8. A green result nobody can tie to a diff

**Symptom:** the gates passed, but the evidence cannot say which commit they passed against.

**Mechanism:** tests prove the checkout they ran in. They do not prove which commit was judged, which
worktree supplied it, or whether an edit landed afterwards.

**Rule:** let the review block pin it - candidate and base SHA, and each gate result recorded against
that candidate with its command, environment, exit and where the output can be seen - posted on the
Review ticket; the PR body's `## Independent review` carries only the one-line PASS naming that
ticket ([Linear Workspace Standard](../reference/linear-workspace-standard.md#communication-and-evidence)).
A merge into the feature branch has no review of its own: the combined gates on the merge SHA and
hosted CI prove it, and a conflict's resolution gets a new Review. The landing's review proves the
plan's acceptance criteria. An atomic ticket's merge into the default branch rests on its ticket
review PASS and green CI. After a PASS on any target, only the user merges one-way or reserved PRs.
The writer's officer merges the rest.

## 9. A spawned agent without its methodology

**Symptom:** a sub-agent works in a way its skill forbids, or its edits never reach the disk.

**Mechanism:** host-native spawn routes differ. The role is authored once at `skills/<category>/<name>` and setup
exposes it through each discovery root; a Claude agent definition may preload that skill, and a Codex
child is told to load it by name - what else it inherits is not documented. A sandbox setting requests
a boundary; its presence does not prove the host enforced it. Hook trust is pinned by hash, so changing
the hook configuration leaves sessions unguarded until the user re-trusts it.

**Rule:** before relying on a new spawn path, ask the agent to name what it loaded and record the
answer. Prove any load-bearing restriction with a live host check. A spawn that cannot see its skill
or enforce the requested boundary is a finding to file and route around, not a reason to stop the
work - and re-trust the hooks after any change to them.

## 10. Live knowledge left in Linear

**Symptom:** later work re-derives a design that was settled in a ticket comment.

**Mechanism:** Linear is excellent for volatile coordination and is not the repository's durable memory.

**Rule:** tickets carry questions and work; Decision Records carry decisions; guides, plans, audits and
assimilation briefs carry the rest. Extract the invariant, link the artifact from the ticket, and never
mirror a ticket body into the repository.

## 11. A template edit the binary never saw (retired)

The `dydo template update` and `dydo sync` fixed point this section described is retired by
[Decision 049](../project/decisions/049-skills-are-the-source-retire-the-compiler.md). A role is a
plain `SKILL.md` folder now; edit it directly and delete the old template mirror. There is no
embedded catalog to go stale.

## Related

- [Working-Tree Standard](./working-tree-standard.md) - the procedure most of these rules point at
- [Writing Good Briefs](./writing-good-briefs.md) - the contract a ticket or a native helper starts from
- [Testing Strategy](./testing-strategy.md) - what the gates are worth
- [DR 045 - Flow Map, Hats and Workers, Review Tiers, and the Working-Tree Contract](../project/decisions/045-flow-map-hats-review-tiers-and-working-tree-contract.md)
- [DR 044 - Linear-Canonical PM and the dydo Knowledge Boundary](../project/decisions/044-linear-canonical-pm-and-dydo-knowledge-boundary.md)

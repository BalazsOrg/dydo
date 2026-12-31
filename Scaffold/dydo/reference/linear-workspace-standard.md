---
area: reference
type: reference
---

# Linear Workspace Standard

- The Linear vocabulary for Projects and tickets; every rule here is a claim.

## Setting up

- The seven required statuses, in order, are FutureFeature, Backlog, Todo, In Progress, Done, Canceled, Duplicate. The owner can keep statuses the team added.
- The workspace owner deletes each retired status (`Implementing`, `In Review` and `Ready to Merge`) once no ticket is in it and no skill the team uses names it. Sub-issue auto-close stays off.
- Each project (team) gets its continuous pair, `CI findings` and `Papercuts`: a Linear grouping of tickets, not a Project with an outcome; nobody oversees it or sends envoys for it.

## Statuses

- Whoever starts a step sets it In Progress and attaches the holder's T3 thread link, titled `T3 · <role> · <model>`; neither the assignee nor Linear's `delegate` carries identity.
- Whoever starts a step closes it, with two exceptions. The officer overseeing a merge closes the change once green. In `record behind` recovery, the current immediate officer marks a Review Done after verifying its complete result. A parent's In Progress means its officer holds it.
- The writer who fixes a blocker Bug sets it In Progress at the start, and Done once proof ran on the fixed head.
- Only the first root Review at Inquisition scope needs confirmation. If unconfirmed, it waits in `Backlog` until the user moves it to `Todo`.
- `liveness` fires after 2 quiet hours In Progress without an open Review. Every ticket also waits for its direct children, except shoulds and nits. Count from the latest of the ticket's last change, its latest `liveness <UTC time>: <outcome>` comment and the closure of any part it waited for.
- A change whose merge is reverted goes back to its writer, and its ticket records `reverted: <gate> red on <merge SHA>`.
- On a re-plan, dead sub-tickets go Canceled with a one-line reason.

## Ticket labels

- The Type label says what a ticket is for: Feature, Bug, Review, Research, Question, Prototype, Wayfinding, Grilling, Walkthrough or Enablement. A docs request is a Feature. A part carries its parent's Type; no Type names a step of the work.
- `Merge` and `Inquisition` are no longer Types, and go on no new ticket.
- Every Review carries exactly one Scope label, set by whoever opens it: Leaf evidence check, Ticket review, Feature / Milestone or Inquisition. An inquisition is a Review at Inquisition scope, and its sub-tickets are Reviews. A lens is what a scope switches on, and gets no label.
- The Mode label, AFK or HITL, says who the work waits on.
- Severity is `blocker`, `should` or `nit`. A blocker is a problem so bad that it needs fixing now. A should is a problem that needs a fix, but the fix can wait. A nit is an observation the reviewer rules on. It may need no fix at all. For example, the reviewer may rule that a case needs no fix if no real user would hit it and it would do little harm even if one did. A hostile user is a real user. FAIL means at least one blocker.
- A fix is in proportion to its worth. A nit is fixed only when the fix costs next to nothing; no refactor or new code is spent on it. The writer may fix a quick, cheap should that fits the change, or leave it for related work, a batch or a free lane. No planned work waits for it.

## Tickets

- **The top level of a Project holds only its outcomes,** in the order they build on each other. The work is always a ticket below one, even when it is a single change. A captain holds an outcome with several parts, as a small project of its own. The coordinator holds the landing and any outcome with one part. Whoever holds an outcome closes it once every part below it is Done. A later part reopens it; an open should does not keep it open.
- **The landing is the last outcome and the first ticket:** whoever creates a Project's first ticket creates the landing before it, with the landing's Walkthrough below it. Every other outcome blocks the landing, so it stands last on the map.
- **Every other ticket has a parent in the same Project from the moment it is created:** the outcome it serves, or a ticket below that. What serves the whole Project, such as the map holder's ticket or an Inquisition, goes under the landing. A Milestone groups outcomes with their parts and is no parent; its Walkthrough goes under its last outcome. The continuous pair are plain lists without outcomes.
- The map holder makes the walking skeleton's Walkthrough a native blocker of the next Milestone's delivery tickets until the user's verdict or skip closes it. The map holder keeps those links off while the chief of staff has overnight mode on. Later Walkthroughs never block delivery.
- **A ticket that moves to another Project gets a parent there in the same step,** the outcome it serves or else the landing, and a `related` link to the parent it leaves.
- A ticket exists only when someone other than its asker uses what the work leaves; a native helper, a lookup, a native seat among several, a command or a file stays off the record.
- One agent holds one ticket, and several steps given to one agent are wrapped in one ticket; sub-tickets may nest.
- A leaf lane or a batch of shoulds is one ticket.
- A change's review is a Review ticket beside it, under the same parent and never under the change, opened by the change's officer when it dispatches the reviewer; each round is a new Review ticket, and a Review is never reopened.
- A leaf's evidence check is a Review beside it, at the Leaf evidence check scope.
- At verdict time, each blocker becomes a Bug with Severity `blocker`, a sub-ticket of the ticket the Review judged, never of the Review; that ticket goes back to In Progress, and the next round is a new Review, opened only once every blocker Bug of the round is Done.
- A change is Done only when merged. No ticket stands for a merge. After a PASS on any target, only the user merges one-way or reserved PRs. The writer's officer merges the rest. Use `dydo merge` once checks pass. Into the default branch, wait for the coordinator's turn.
- The change's own captain resolves a merge conflict, and the resolution gets a new Review: a Leaf evidence check, or a Ticket review when the merge is big. A conflict too big for that captain is cut as a sub-ticket carrying the change's Type.
- A need for Balazs becomes a Question, Grilling, Walkthrough, Prototype, Wayfinding or Enablement ticket; a Question blocks only what waits on it.

## Communication and evidence

- Post PASS or FAIL in a top-level comment on the Review with the full candidate and base SHAs, lenses, seats and shoulds. The PR body's `## Independent review` carries only a one-line PASS naming its Review ticket, written with the verdict. The parent gets no copy. `dydo survey board` shows the latest verdict on its row.
- On the Review that gave the third FAIL, write one line, either `checkpoint: one more round, because …` or `escalated: …`.
- A nit is one line on its record; an inquisition round's nits go on that round's nit ticket.

## Shoulds

- A should is registered as a child of the ticket where it was found, the ticket a Review judged and never the Review, after the round holder checks the open shoulds under that ticket and its ancestors for a duplicate. The should carries Type `Bug` and Severity `should`.
- While it stays in its Project, a should keeps that parent, also when the ticket closes Done before it.
- A batch is one ticket below an outcome, for one captain, that names the shoulds it fixes. They keep their parents. Its captain closes each one it fixes and marks a duplicate Duplicate.

## Spec and contract

- The spec is a main Linear document on the Project, `Spec: <Project>`, with C8's headings: problem, behaviour, decisions, out of scope, acceptance checks. A sub-feature that needs defining well gets its own spec, linked from it. The map holder writes and refines it; at acceptance it is deleted after its lasting parts move to DRs, the glossaries, docs and the verification map.
- A contract is one ticket's expected outcome, in its description. It quotes and links the spec sections it derives from, and that frozen quote replaces pinning a commit.

## Priority

- Priority marks which of his tickets he takes next, so the one unlocking the most AFK work goes first: High when clearing it lets a top-level ticket or the Project's next step run AFK, Medium when it frees a lane, Low when nothing runs AFK after it; Urgent is an emergency, never a default; AFK tickets carry none.

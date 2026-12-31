# Brief

Write for an agent starting with only your brief and the repository's `AGENTS.md`.

**Write the brief**

Open with these three sentences.

> You are the captain of `<KEY>`. Its contract is your outcome. Your officer is the captain of `<your ticket's key>`.

Include the following in every brief.

- `/ticket-captain`, and every other skill the work needs, each with a slash.
- Its level by “Your level” in `/ticket-captain`. Flag filler so the captain checks it before pickup.
- The result you need, including the skill to use for a session with the user.
- How the ticket fits your ticket and the spec.
- The truth documents the project keeps beside the spec, or that there are none.

| Its result | The brief adds |
| --- | --- |
| a change | `/implement`, assigned worktree, branch, base commit, target branch, owned paths, required gates and how to prove the change. For wiring, name the containing change. For a separate PR and Review, include `/pr`. |
| a verdict | `/review`, the ticket judged, candidate, head and base commits, author's model, round, role, governing spec or its absence, Scope and lenses by [Verdict](verdict.md), and what the author already proved |
| findings | the same as a verdict, plus the slice and lenses assigned |
| an answer | `/research`, the question, its stage, who asked and which ticket waits on it. For a level-0 asker, add your own relevant context. |
| a route | `/wayfinder`, the ticket that needs a route and its spec |

Set review levels by [Verdict](verdict.md). No reviewer may have written or fixed any part of the candidate. Choose the reviewer's model family by “Reviews” in [Roster](roster.md).

**Dispatch**

- Check for unfinished recovery even in Todo. For recovery or a liveness finding, follow `skills/roles/officers/coordinator/resources/recover-a-ticket.md` from the repository root.
- Before asking permission, dispatching or resuming, follow “One dispatcher” in `/wayfinder`. Include its recipient instructions in every brief and wake, including a level raise. Only the authorised dispatcher sends work that is still needed.
- Pick the model by [Roster](roster.md). Send a new AFK captain's brief by `delegate_task` in a child thread. Give each writer its own worktree (`isolation: "worktree"`).
- For a session with the user, follow “HITL queue” in `/wayfinder`. Only the coordinator launches the envoy, in a fresh top-level thread by `t3_thread_launch`.

# Wait

Your parts are out, each on its sub-ticket.

**Before acting on a return**

- Follow “One dispatcher” in `/wayfinder` on every wake, including direct replies and restarts, and before using an answer, forwarding a result or replacing anyone. Check the exact request, current owner, holds, pending or active work and prior deliveries. Never duplicate work or delivery. Leave uncertain work pending.
- A held return skips every row below, even for an unanswered Question. Keep the assignment and thread. After valid release, repeat the checks. Use delivered results, follow active work or resume the same assignment if still needed.
- If an answer carries a FAIL, even on a closed Question, the asker and officer must confirm the original Review assignment, candidate, round, Scope and level before forwarding blockers, starting repairs, commissioning another review or resuming dependent work. Stop that work if any of these are unclear.

**When a part comes back**

| What comes back | What the officer does |
| --- | --- |
| `ready` — for wiring | Wire the proved head into the containing change. Keep the part open until the merging officer closes it after that merge is green. |
| `ready` — a separate PR | Open its review by [Merge](merge.md). |
| `done` — a verdict or rulings | Follow [Merge](merge.md). A ruling can cause a FAIL. It cannot grant a PASS. |
| `done` — findings from a sub-review | Once every sub-review returns, pool the findings. Give the [verdict](verdict.md) if you own the review, otherwise pass the [findings](findings.md) up. |
| `done` — an answer | Confirm the asker received the key and answer, and each waiting owner has the answer. The original Review's officer handles a verified FAIL by [Merge](merge.md). Resume only work the answer unblocks. |
| `done` — a route | Cut the next parts it reveals, by [Cut](cut.md). |
| `handed back` — `needs level <m>` | Raise its level if you can. Otherwise ask your own officer, by "Your level" in `/ticket-captain`. |
| `handed back` — an unanswered Question | Go by "The Question comes back without its answer" in [Ask](ask.md). |
| `handed back` — anything else | Split the work differently, dispatch a fresh agent, or hand your own ticket back. |

**When an agent you dispatched tells you about a problem**

- Inside your ticket: cut a part for it, or send it to the part it belongs to.
- Outside your ticket: pass it to your officer's thread with `t3_thread_send`.

**After each part**

Dispatch every part that is ready. When fewer than two are running and nothing else is ready, consider an open should under your own ticket as filler. Take it only if it makes sense to fix it now.

Then check your contract.

- **Met.** Finish by "Finish" in `/ticket-captain`.
- **Work is still out.** Wait.
- **More work is needed.** Cut the next parts by [Cut](cut.md).
- **The contract cannot be met inside your ticket.** Record why and end with `handed back <KEY>: <reason>`.

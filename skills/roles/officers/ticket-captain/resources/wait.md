# Wait

Your parts are out, each on its sub-ticket.

**When a part comes back**

Follow “One dispatcher” in `/wayfinder` before using this table.

| What comes back | What the officer does |
| --- | --- |
| `ready` — for wiring | Wire the proved head into the containing change. Leave the part open for the officer overseeing the merge. |
| `ready` — a separate PR | Open its review by [Merge](merge.md). |
| `done` — verdict or rulings | Follow [Merge](merge.md). Rulings alone cannot grant a PASS. |
| `done` — findings from a sub-review | Once every sub-review returns, pool the findings. Give the [verdict](verdict.md) if you own the review, otherwise pass the [findings](findings.md) up. |
| `done` — an answer | Check “Waiting work” in `/wayfinder`. Resume only what the answer unblocks. |
| `done` — a route | Cut the next parts it reveals, by [Cut](cut.md). |
| `handed back` — `needs level <m>` | Raise its level if you can. Otherwise ask your own officer, by "Your level" in `/ticket-captain`. |
| `handed back` — an unanswered Question | Go by "The Question comes back without its answer" in [Ask](ask.md). |
| `handed back` — unsuitable filler | Pass the key and reason up to the coordinator to [block it](../../coordinator/resources/rejected-filler.md). Leave it unassigned until Wayfinding records its release or the user assigns it. |
| `handed back` — anything else | Split the work differently, dispatch a fresh agent, or hand your own ticket back. |

**When an agent you dispatched tells you about a problem**

- Inside your ticket: cut a part for it, or send it to the part it belongs to.
- Outside your ticket: pass it to your officer's thread with `t3_thread_send`.

**After each part**

Dispatch every ready part. When fewer than two are running and nothing else is ready, consider the oldest open, unblocked AFK Bug labelled `should` under your own ticket. Take it only if it fits now. Flag it as filler in the [Brief](brief.md).

Then check your contract.

- **Met.** Finish by "Finish" in `/ticket-captain`.
- **Work is still out.** Wait.
- **More work is needed.** Cut the next parts by [Cut](cut.md).
- **The contract cannot be met inside your ticket.** Record why and end with `handed back <KEY>: <reason>`.

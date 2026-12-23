# Wait

Your parts are out, each on its sub-ticket.

**When a part comes back**

| What comes back | What the officer does |
| --- | --- |
| `ready` — a mergeable change | Open its review by [Merge](merge.md). |
| `done` — the reviewer's verdict | Act on the verdict by [Merge](merge.md). |
| `done` — findings from a sub-review | Once every sub-review returns, pool the findings. Give the [verdict](verdict.md) if you own the review, otherwise pass the [findings](findings.md) up. |
| `done` — an answer | Resume the work that waited on it. |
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

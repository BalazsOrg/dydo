# Wait

Your parts are out, each on its sub-ticket.

**When a part comes back**

| It ended with | Do this |
| --- | --- |
| `ready`: a change, mergeable | go by [Merge](merge.md) |
| `done`: the verdict on a part you are merging | go on by [Merge](merge.md) |
| `done`: findings, from a sub-review of your review | when every sub-review is back, give the verdict by [Verdict](verdict.md) |
| `done`: an answer | go on with what waited on it |
| `done`: a route | cut the next parts it shows, by [Cut](cut.md) |
| `handed back`: `needs level <m>` | raise its level to m, up to your n-1, and send it on with `t3_thread_send`; beyond your n-1, ask your own officer, as "Your level" in the `ticket-captain` skill says |
| `handed back`: a Question of yours | go by "The Question comes back without its answer" in [Ask](ask.md) |
| `handed back`: anything else | cut it another way, dispatch a fresh agent onto it, or hand your own ticket back |

**When an agent you dispatched tells you about a problem**

- Inside your ticket: cut a part for it, or send it to the part it belongs to.
- Outside your ticket: pass it to your officer's thread with `t3_thread_send`.

**After each part**

Dispatch every part that is ready. When fewer than two run and nothing else is ready, take filler: an open should under your ticket, never one beyond it. Then check your contract:

- Not met, and parts are still out: wait.
- Not met otherwise: cut the next parts by [Cut](cut.md).
- It cannot be met inside your ticket: write why on your ticket, and end with `handed back <KEY>: <reason>`.
- Met: finish by "Finish" in the `ticket-captain` skill.

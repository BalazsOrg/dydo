# Ask

A call you may not decide.

1. Look for the answer first, where it may already be written: the spec, the truth documents your brief names, the decision records. When you find it, take it and go on.
2. Otherwise the call is a Question. Write it in one sentence, with the options you see and what waits on the answer.
3. At level 1 or more: open the Question as a sub-ticket of your ticket, and dispatch a fresh captain onto it by [Brief](brief.md). At level 0: send the Question to your officer's thread with `t3_thread_send`; your officer opens it under your ticket and sends you its key.
4. Go on with the work that does not wait on the answer. When the answer is on the Question, go on with the rest.

**The Question comes back without its answer**

- A call for the user: leave the Question open, with the user's question ready on it. Send its key to your officer's thread with `t3_thread_send`, and keep waiting.
- `needs level <m>`: go by its row in [Wait](wait.md).
- Anything else, such as an agent that could not take it: whoever dispatched it dispatches a fresh agent onto it. Keep waiting.

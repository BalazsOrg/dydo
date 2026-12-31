# Ask

A call you may not decide.

Before using an answer or acting on a return, follow “One dispatcher” in `/wayfinder`.

1. Look for an existing answer in the spec, the truth documents your brief names and the decision records. If you find it, use it.
   If the user is already in your thread and you lack a single fact only they know, you may ask there in one line with the host question tool. Their answer settles it without a Question ticket. Never use this for Grillings, Walkthroughs, setup or permissions.
2. Otherwise the call is a Question. Write it in one sentence, with the options you see and what waits on the answer.
3. **At level 1 or above**, open the Question under your ticket and dispatch a fresh captain onto it by [Brief](brief.md).

   **At level 0**, send the Question to your officer with `t3_thread_send`. Your officer opens it under your ticket and sends you its key. It answers directly if it knows the answer. Otherwise it dispatches a fresh captain by [Brief](brief.md).

4. Continue independent work. Resume only what the answer unblocks.

**The Question comes back without its answer**

- **A call for the user.** Before passing it up, check whether the records already settle it or another agent owns the decision. If it genuinely needs the user, leave the Question open and send its key to your officer with `t3_thread_send`.
- **`needs level <m>`.** Go by its row in [Wait](wait.md).
- **Anything else.** Whoever dispatched the Question may replace its captain only if “One dispatcher” allows it.

Only the work that depends on the answer waits.

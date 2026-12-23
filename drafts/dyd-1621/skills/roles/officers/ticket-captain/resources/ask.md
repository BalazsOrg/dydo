# Ask

A call you may not decide.

1. Look for the answer first, where it may already be written: the spec, the truth documents your brief names, the decision records. When you find it, take it and go on.
2. Otherwise the call is a Question. Write it in one sentence, with the options you see and what waits on the answer.
3. **At level 1 or above**, open the Question under your ticket and dispatch a fresh captain onto it by [Brief](brief.md).

   **At level 0**, send the Question to your officer with `t3_thread_send`. Your officer opens it under your ticket, answers it if it knows the answer, otherwise dispatches a fresh captain onto it, and sends you its key.

4. Continue with any work that does not depend on the answer. When the answer is on the Question, resume the rest.

**The Question comes back without its answer**

- **A call for the user.** Before passing it up, check whether the records already settle it or another agent owns the decision. If it genuinely needs the user, leave the Question open and send its key to your officer with `t3_thread_send`.
- **`needs level <m>`.** Go by its row in [Wait](wait.md).
- **Anything else.** Whoever dispatched the Question dispatches a fresh captain onto it.

Only the work that depends on the answer waits.

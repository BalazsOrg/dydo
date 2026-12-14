# Ask

A call you may not decide.

On every wake, before using any answer and before replacing anyone, apply “One dispatcher” in `/wayfinder` and “Before acting on a return” in [Wait](wait.md). A held return skips the unanswered cases below. A FAIL goes to the original Review's officer once verified. Neither releases dependent work.

1. Look for an existing answer in the spec, the truth documents your brief names and the decision records. Use it only after the checks above.
2. Otherwise the call is a Question. Write it in one sentence, with the options you see and what waits on the answer.
3. **At level 1 or above**, open the Question under your ticket and dispatch a fresh captain onto it by [Brief](brief.md).

   **At level 0**, send the Question to your officer with `t3_thread_send`. Your officer opens it under your ticket and sends you the key, even if someone else owns the waiting work. The officer answers if able, otherwise dispatches a fresh captain, and ensures the answer reaches you and each waiting owner.

4. Continue independent work. Resume the rest only when the checked answer resolves the need.

**The Question comes back without its answer**

- **A call for the user.** Before passing it up, check whether the records already settle it or another agent owns the decision. If it genuinely needs the user, leave the Question open and send its key to your officer with `t3_thread_send`.
- **`needs level <m>`.** Go by its row in [Wait](wait.md).
- **Anything else.** Only the original dispatcher may replace the captain, and only if the Question still needs an answer and the replacement is authorised.

Only the work that depends on the answer waits.

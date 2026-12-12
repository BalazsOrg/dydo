# Ask

On every wake and before using any answer, including one already on the Question, follow “One dispatcher” in `/wayfinder`. Stop for answers with unverified FAIL evidence.

1. Look for the answer first, where it may already be written: the spec, the truth documents your brief names and the decision records. Search the way that fits the question. When you find the answer, take it and go on.
2. Otherwise the call is a Question. Write it in one sentence, with the options you see and what waits on the answer.
3. At level 1 or more: open the Question as a sub-ticket of your ticket, and dispatch a fresh captain onto it by [Brief](brief.md).
   At level 0: send the Question to your officer's thread with `t3_thread_send`. Your officer opens it under your ticket and dispatches its captain, or writes the answer on it, and sends you the Question's key with `t3_thread_send`.
4. Wait for the answer. Work that does not depend on it goes on.
5. When the answer is on the Question, go on with the work that waited. If the answer carries a FAIL, first fix its blockers that are in your ticket, and send the rest to your officer's thread with `t3_thread_send`.

**The Question comes back without its answer**

Its captain handed it back as a call for the user:

1. Leave the Question open. The user's question is ready on it.
2. Send its key to your officer's thread with `t3_thread_send`.
3. Keep waiting. The wait ends when the answer is on the Question.

It came back with `needs level <m>`: go by its row in [Wait](wait.md).

For any other return, use an answer already on the Question. Otherwise the dispatcher (at level 0, your officer) follows “One dispatcher” in `/wayfinder` and sends a replacement only if still needed and authorised. Keep waiting for the answer.

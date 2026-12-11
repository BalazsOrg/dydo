# Answer

Your ticket is a Question or a Research ticket, and its result is an answer: a fact, or a call another captain may not decide. Find it by `/research`. Deciding the answer is yours, unless the call is the user's.

**Who decides**

Take the first case that fits:

1. The truth settles it, in the order "While you work" in the `ticket-captain` skill gives: that is the answer, even when the call looks like the user's.
2. It is another agent's job, such as a reviewer's ruling on a nit: ask the agent that holds it on its thread. When none does, open a sub-ticket for it, dispatch a fresh captain by [Brief](brief.md), and answer with its result.
3. It cannot be undone, it is the user's by record, or the user needs to know about it, such as a new library: go by "A call for the user".
4. It has one correct answer and no serious downside: decide it yourself, and give your reason. When you are not sure it is the one, `/council` decides it.
5. It has several correct choices, each with its trade-offs: `/council` prepares it, then go by "A call for the user", with the council's work.

A fact needs only the first case.

**What goes on your ticket**

1. The answer, first.
2. Each claim it rests on, with its source and the exact passage.
3. Where sources disagreed: what each says, and which one governs.
4. What stayed unsettled.
5. Where you looked, the sources that held nothing included.
6. For a call you decided, your reason.

Then set the ticket Done and end with `done <KEY>: <the answer in a few words>`. When what the contract needs stays unsettled, leave it open and end with `handed back <KEY>: <what stayed unsettled>`.

**A call for the user**

On your ticket: every option, each option's trade-off, and your recommendation, with the facts and their sources. Say each item in plain words, what it does or changes; a ticket key or a record's number may follow that, never replace it. Leave the ticket open, and end with `handed back <KEY>: a call for the user`.

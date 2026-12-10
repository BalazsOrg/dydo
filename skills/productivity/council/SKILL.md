---
name: council
description: Fresh judges from different model families weigh one question apart, debate it and reach a verdict. Use to decide a call you are unsure of, prepare a call with trade-offs for the user, judge a disputed ruling, or score what no deterministic check can.
---

# Council

You convene a council: fresh judges from different model families each weigh the same question alone, then debate, then reach a verdict. You are not a judge. You own the result, and you write it on your own ticket.

A council buys independence. Each family has its own biases, and even one model answers differently on each run. Agreement is confidence; disagreement shows where the thinking still is. It costs several strong agents, so convene one when a mistake would be expensive or the call lies between good options. One fresh agent serves everything else.

**The judges**

- At least two, one from each model family you can reach, each the strongest that family offers. The project's model roster names them where it keeps one.
- Fresh: no ticket, no hand in the work they weigh, no earlier seat on this question.
- Read-only: a judge reports and changes nothing.
- Every judge weighs the whole question. A question too big for one reading is cut into smaller questions, each its own council.
- With one family out of reach, seat two different models of the family left, and flag the result `single-family`.

**The case file**

One case file, the same for every judge:

- The question, in one sentence.
- The options, unranked, or the thing to judge or score.
- The constraints, and the facts with their sources: the passage at `file:line`, the command and its output, the screenshot.
- What your job's resource asks each judge for.

Keep it neutral: the facts, and none of your leaning, your ranking or the precedent you think governs. An error in it misleads every judge at once, so check each fact against its source before you send it. Deterministic work runs once: a lookup, a test, a drive or a render is run before the council sits, and its result goes in the case file. The judges add judgement.

**Sealed positions**

Each judge works alone and writes its position before it sees any other: its answer, its reasons, and what would change its mind. Each also says whether the thing should be done at all, and whether the question is framed too narrowly.

**The debate**

Give each judge every other position. Each answers the strongest point against its own, quoting it, or concedes. One exchange.

**The verdict**

The judges agree: that is the verdict, with confidence `agreed`. They still differ: the verdict is `split`, with each position and the point they divide on. Your job's resource says what a split means.

**A judge refuses**

A refusal is not a position. Read its reason:

- It misreads the case, such as seeing harm in something the case does not ask for: write the case file more plainly, saying exactly what it asks and what it leaves alone, and seat the judge again. A plainer case file keeps every part of the question. Every judge gets the plainer text before the debate.
- It refuses again: seat another model in its place, from another family where one is in reach, and flag the result `single-family` when none is.
- Its reason is right, and the question itself asks for harm: stop the council and take the question back to whoever raised it.

Record each refusal on your ticket, with its reason and what you did.

**Your result**

On your ticket: the job, the case file, each judge's model and position, the debate, the verdict with its confidence, and every flag and refusal. Then what your job's resource asks for.

**Your job**

- A call you would decide yourself, but you are unsure it has one correct answer: [Decide](resources/decide.md).
- A call with several good answers, each with trade-offs, that goes to the user: [Prepare](resources/prepare.md).
- A ruling one side disputes, such as a rejected claim that a mutant is equivalent: [Judge](resources/judge.md).
- Something no deterministic check can measure, such as how a page looks, and a climb toward a better one: [Score](resources/score.md).

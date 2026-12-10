---
name: council
description: Fresh judges from different model families each weigh one question alone, debate it and reach a verdict. Use to decide a call you doubt, prepare a call with trade-offs for the user, judge a disputed ruling, or score and hill-climb what no deterministic check can measure.
---

# Council

You convene a council: fresh judges from different model families each weigh the same question alone, then debate, then reach a verdict. The verdict is the judges'. The result is yours: you record it on your ticket, act on it and answer for it. You are not a judge.

A council buys independence. Each family has its own biases, and even one model answers differently on each run. Agreement is confidence; disagreement shows where the question is still open. It costs several strong agents. Convene one when a route sends you, when a mistake would be expensive, or when the call lies between good options. A call the project's records already settle needs none: decide it and cite the record.

**Your job**

Read your job's resource before you write the case file.

- A call that is yours, where you doubt it has one correct answer: [Decide](resources/decide.md).
- A call the user makes, prepared so the user's decision is simpler: [Prepare](resources/prepare.md).
- A ruling one side disputes, such as a rejected claim that a mutant is equivalent: [Judge](resources/judge.md).
- Something no deterministic check can measure, such as how a page looks, to score it or to climb toward a better version: [Score](resources/score.md).

**The judges**

- Two, each from a different model family. Seat a judge from a further family only where the stakes pay for it.
- Each model from the project's model roster; without one, the strongest each family offers.
- Fresh, holding no ticket: no hand in the work they weigh and no earlier seat on this question.
- Read-only: a judge reports and changes nothing.
- Every judge weighs the whole question. A question too big for one reading is cut smaller first; each part that still needs a council gets its own.
- When every judge you can seat is of one family, seat two different models of it, and flag the result `single-family`. The flag stays on the result, and the verdict counts like any other.

**The case file**

One case file, the same for every judge:

- The question, in one sentence.
- The options, unranked, or the thing to judge or score.
- The constraints, and the facts with their sources: the passage at `file:line`, the command and its output, the screenshot.
- Where the project keeps its recorded decisions, its principles and the user's earlier rulings, without pointing at any one of them.
- What each judge owes: a sealed position as below, and what your job's resource asks.

Keep it neutral: the facts, and none of your leaning, your ranking or the precedent you think governs. An error in it misleads every judge at once, so check each fact against its source before you send it. Deterministic work runs once: a lookup, a test, a run of the app or a render happens before the council sits, and its result goes in the case file. The judges add judgement.

**Sealed positions**

Each judge works alone and writes its position before it sees any other: its answer, its reasons, and what would change its mind.

**The debate**

Give each judge every other position, whole and unnamed: Judge A, Judge B. Each answers the strongest point against its own, quoting it, or concedes it, then ends with its answer as it now stands. One exchange.

**The verdict**

Every judge ends on the same answer: that answer is the verdict, marked `agreed`. Otherwise it is `split`: each position, and the point they divide on. Your job's resource says what each one means.

**When a judge cannot finish**

- It fails without refusing, such as a crash or an input it cannot read: seat the same model fresh in its place.
- A judge finds an error in the case file, and you confirm it: correct the file and start again with fresh judges.
- It refuses: a refusal is neither agreement nor dissent. Quote what it refuses to do, and find that in the case file.
  - The case file asks for it: stop the council, and take the question and the refusal to whoever gave you the work.
  - The case file does not ask for it: the judge misread. Rewrite the passage it misread to say exactly what is asked and what is left alone, with no new argument and every part of the question kept. Start again with fresh judges on the new file.
  - A judge refuses on the same misreading again: seat a model of a family no judge sits for, or a second model of a seated family when none is in reach. Flag the result `refused`, and carry each refusal into it.

Record each refusal on your ticket: its reason in the judge's words, which case it was, and what you did.

**Your result**

On your ticket: the job, the case file, each judge's model and position, the debate, the verdict, and every flag and refusal. Then what your job's resource asks for.

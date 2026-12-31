---
name: research
description: Find what is true, cited to its source. Use when a fact or a call waits on what the records, the code, its history or outside sources say.
---

# Research

**Done when** you have verified every claim your answer rests on against its original source.

**Take the question**

Say it in one sentence, and say what would count as its answer.

**Where to look**

- The user's recorded words, the project's truth documents, the statechart and the spec.
- Decision records and other documentation.
- The code, its tests and Git history.
- Tickets and their discussions.
- External sources, including official documentation, release notes, standards and library source code.

Check governing documents on the default branch, your own branch and the branch your answer concerns. Any of them can lag behind.

**Claims**

- Take each claim from the source that owns it. A doc that describes code, data or another system is a lead to that thing, not its proof.
- Open the passage behind every claim, and confirm that it says what you think.
- Where sources are silent, the point is unsettled. Never reason your way to a fact.
- Where sources disagree, follow the project's order of authority. If it does not settle the disagreement, report it as unresolved.

**Native helpers**

A wide search can go to helpers side by side, one source each. Paste this into each prompt, with its brackets filled:

> Find what one source says about one question. Question: [the question]. Source: [the one source to search].
> - Search that source to its end, and follow its references inside it.
> - Copy each finding as its exact passage, with its citation: a path at its commit, or a link.
> - When the source holds nothing, say so, and list what you searched.
> - Return only cited passages. If you spot a problem outside the question, give its cited passage separately in your reply. Draw no conclusion.

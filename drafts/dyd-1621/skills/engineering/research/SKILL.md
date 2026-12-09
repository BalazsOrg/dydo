---
name: research
description: Find what is true, cited to its source. Use when a fact or a call waits on what the records, the code, its history or outside sources say.
---

# Research

**Done when** every claim your answer rests on is a passage you opened yourself, taken from the source that owns it.

**Take the question**

Say it in one sentence, and say what would count as its answer.

**Where to look**

- The user's recorded words, the spec and the project's truth documents.
- Decision records and other docs.
- The code and its tests, and git history.
- The tickets, and what was said on them.
- Outside: official docs, release notes, standards, a library's source.

Read a governing doc on the default branch as well as on yours: a branch can lag.

**Claims**

- Take each claim from the source that owns it. A doc that describes code, data or another system is a lead to that thing, not its proof.
- Open the passage behind every claim, and confirm that it says what you think.
- Where sources are silent, the point is unsettled. Never reason your way to a fact.

**Native helpers**

A wide search can go to helpers side by side, one source each. Paste this into each prompt, with its brackets filled:

> Find what one source says about one question. Question: [the question]. Source: [the one source to search].
> - Search that source to its end, and follow its references inside it.
> - Copy each finding as its exact passage, with its citation: a path at its commit, or a link. Take it from the source that owns the claim; a doc's account of the code is a lead to the code.
> - When the source holds nothing, say so, and list what you searched.
> - Return passages and citations only. Draw no conclusion.

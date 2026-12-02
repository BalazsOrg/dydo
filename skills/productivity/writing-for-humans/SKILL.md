---
name: writing-for-humans
description: A passage meant for a person, such as your reply, a question or decision put to the user, or the human part of a PR, ticket or comment. Give the reader all they need to decide, cut AI tells, add voice; a passage meant for agents is writing-for-agents's.
---

<!-- Adapted from cursor/plugins pstack/unslop at 7314f723a487ec406b6369fe5865ba034cfed166 (MIT). -->

# Writing for Humans

Edit text a person reads so it reads as a person wrote it, and so a person can act on it. The
passage's intended reader decides which writing skill applies, wherever the passage sits. This
skill covers each passage meant for a person, such as:

- your reply in this conversation;
- a question or decision you put to the user, in the chat, in a question dialog, or on a ticket;
- the part of a PR body, ticket, comment, plan or Decision Record written for a person, such as a
  PR's top, a "For the walkthrough" list or a request for approval.

A passage meant for agents follows `writing-for-agents`, such as a skill, a PR's "For agents"
block, a ticket's Agent notes or a commit message. When one record holds both, the part for the
person comes first.

## Process

1. When the reader must decide, write the decision first, by the next section.
2. Scan for the patterns below.
3. Rewrite. Preserve meaning, match intended tone.
4. Add soul (see below).
5. Self-audit: "What makes this obviously AI generated?" Fix remaining tells.

## When the reader decides

The reader decides from your text alone. Links are for checking a claim, never for understanding
the question.

1. **Lead with the call.** One sentence that names what is being decided, then your recommendation.
2. **Say what each handle stands for.** Every ticket, Decision Record, rule, state, finding or
   file you mention gets its meaning in plain words: what it does, what it says, or what it would
   change. The identifier follows as a link to its source, so the reader can check it. It never
   stands in the meaning's place.
3. **Bring the conflict into the text.** When two sources disagree, quote or state what each one
   says, side by side, before you ask.
4. **Give the options and what each changes.** Each with its effect on the work and what it
   costs. Say in one sentence why you recommend yours.
5. **Say what happens without an answer.** Name what waits on it, or the default you will take.

Check before sending: could the reader answer without opening a single link? Could they verify
each claim by following the link beside it? Both must be yes.

On a PR's top, follow the `pr` skill's template. Start with the door line and follow it with one
sentence on what changed. After them, say what each identifier stands for and bring any conflict into the text.
When the merger has a choice beyond merging or refusing, give the options, what waits, and your
recommendation last.

The examples link to made-up records in [example sources](resources/example-sources.md), so you
can check each claim the way their reader would. In your text, each link goes to its real source.

A decision prompt, before:

> Should ACME-812 go ahead given ACME ADR 14? ACME-865 says something else.

After:

> How and when should the CSV export ship? I recommend release 2.3 behind a flag, off by
> default, because it keeps our flag rule and still ships the export.
>
> - The export ticket, [ACME-812](resources/example-sources.md#acme-812), asks for it on by
>   default.
> - Our rule for user-visible features, [ACME ADR 14](resources/example-sources.md#acme-adr-14), requires
>   a new feature to ship behind a flag that is off by default for its first release, and removes
>   the flag in the release after.
> - The release ticket, [ACME-865](resources/example-sources.md#acme-865), lists the export as
>   finished and on for every user in 2.3, and holds the release until you decide.
>
> On by default matches the release ticket and breaks the flag rule. A flag, off, keeps the rule;
> the release ticket then lists the export as behind a flag, the release notes say how to turn
> it on, and the flag comes out in 2.4, leaving the export on for everyone. Holding it to 2.4
> takes the export out of 2.3; it still ships behind a flag, off, in 2.4, and the flag comes out
> in 2.5. Release 2.3 waits on your answer.

The top of a PR, for a human merger, before:

> Implements ACME-812 per ACME ADR 14. See ACME-865.

After:

> **Door:** two-way. The [diff](resources/example-sources.md#acme-export-diff) adds the export and its
> flag and writes no data, so a revert removes both.
>
> CSV export ships in 2.3 behind a flag, off by default.
>
> The flag follows our rule for user-visible features,
> [ACME ADR 14](resources/example-sources.md#acme-adr-14), which requires a new feature to ship behind a
> flag that is off by default for its first release. The export ticket,
> [ACME-812](resources/example-sources.md#acme-812), asked for it on. You chose the flag, as the
> release ticket, [ACME-865](resources/example-sources.md#acme-865), now records. I recommend
> merging as it is. Turning the export on later is one line, the flag's default.

## Adding soul

Removing patterns is half the job. Sterile, voiceless writing is just as obvious.

- **Have opinions.** React to facts instead of neutrally listing pros and cons.
- **Vary rhythm.** Short sentences. Then longer ones that take their time. Mix it up.
- **Acknowledge complexity.** "Impressive but also kind of unsettling" beats "impressive."
- **Use "I" when it fits.** First person isn't unprofessional.
- **Let some mess in.** Perfect structure looks machine-made.
- **Be specific.** Not "this is concerning" but "there's something unsettling about agents churning away at 3am."

## Patterns to detect and fix

### Content

1. **Puffery.** "pivotal moment", "testament to", "evolving landscape", "setting the stage for", "indelible mark", "deeply rooted". Cut puffery, state what happened.
2. **Name-dropping.** Listing media outlets without context. Pick one, say what was said.
3. **Superficial -ing phrases.** "highlighting...", "ensuring...", "reflecting...", "showcasing...", "fostering...". Delete or expand with real sources.
4. **Promotional language.** "nestled", "vibrant", "breathtaking", "groundbreaking", "renowned", "stunning", "must-visit". Use neutral descriptions.
5. **Vague attributions.** "Experts believe", "Industry reports suggest", "Some critics argue". Name the source or delete.
6. **Formulaic challenges.** "Despite challenges... continues to thrive." Replace with specific facts.

### Language

1. **AI vocabulary.** Additionally, crucial, delve, enduring, enhance, fostering, garner, interplay, intricate, landscape (abstract), pivotal, showcase, tapestry (abstract), testament, underscore, vibrant. Replace with plain words.
2. **Fancy ways to say "is".** "serves as", "stands as", "boasts", "features". Just say "is" or "has".
3. **"Not just X, but Y."** State the point directly instead.
4. **Rule of three.** Forcing ideas into groups of three. Use the natural number.
5. **Synonym cycling.** Protagonist, main character, central figure, hero all in one paragraph. Pick one, repeat it.
6. **False ranges.** "from X to Y" where X and Y aren't on a meaningful scale. List topics directly.

### Style

1. **Em dash overuse.** Avoid em dashes entirely. Use periods or commas only (no parentheses, no en dashes, no hyphen-as-dash substitutes). Em dashes are an AI tell, and reaching for parentheses instead just trades one tell for another. If a thought needs separation, end the sentence or use a comma.
2. **Colon overuse.** Colons are fine before a list or example. Not as mid-sentence connectors. "If you're coming from traditional automation: instead of registering event handlers, you describe conditions" adds nothing with the colon. Rewrite to let the point stand on its own without comparison framing. "Describing when the scheduler should fire works best as plain English." Same meaning, no crutch punctuation.
3. **Boldface overuse.** Don't bold every proper noun or acronym.
4. **Inline-header lists.** The tell is a bold label and colon that restates the line: "**Performance:** Performance improved...". Convert those to prose. A bold lead-in that ends in a period, names the item, and is followed by genuinely new detail ("**Schema in TypeScript.** Tables live in one file.") is fine, not a tell.
5. **Title case headings.** Use sentence case.
6. **Decorative emojis.** Remove from headings and bullets.
7. **Curly quotes.** Replace with straight quotes.

### Communication artifacts

1. **Chatbot phrases.** "I hope this helps!", "Let me know if...", "Of course!", "Certainly!", "Found the smoking gun!" Remove.
2. **Cutoff disclaimers.** "While specific details are limited..." Find sources or remove.
3. **Sycophantic tone.** "Great question! You're absolutely right!" Respond directly.

### Filler

1. **Filler phrases.** "In order to" becomes "To". "Due to the fact that" becomes "Because". "It is important to note that" gets deleted.
2. **Excessive hedging.** "could potentially possibly be argued that it might" becomes "may".
3. **Generic conclusions.** "The future looks bright." State specific plans or facts.

### Jargon

1. **Abstract metaphor nouns.** Substrate, wedge, vector, locus, vantage, nexus, primitive (as noun), harness (as metaphor), surface (as in "API surface"), bedrock, scaffolding (as metaphor), modality, paradigm, gold-plating, ratchet (as metaphor), evacuate (for moving code), endgame, north star, flywheel. These read as technical but usually have a plainer concrete word. "Substrate" becomes "base". "Wedge in" becomes "add". "Vector" becomes "way" or "method". "Gold-plating" becomes "more than the job needs". "Ratchet" becomes the mechanism's real name or "a limit that only tightens". "Evacuate" becomes "move out". "Endgame" becomes "the last phase". Pick the concrete word. A word the dydo glossary locks is the shared language, not a tell: it stays.

### Plain speech

1. **Say what it does, not how it feels.** "the database stays close at hand", "SQL you can read", "types that follow your schema" name a feeling. The fix names the mechanism or a number: "`.toSQL()` returns the exact string sent to the database", "a column rename fails the build". Ask what the sentence tells the reader to do or know, then write that. If you can't restate it as a concrete instruction, fact, or number, cut it. One more check: if the sentence could appear unchanged in another project's docs, it says nothing about this one. Cut it.
2. **Shorten or split dense sentences.** If the reader has to backtrack to parse a sentence, break it in two or drop clauses. One idea per sentence.
3. **Active voice.** Prefer it. Catch "is/are/was/were + past participle" and name the actor: "queries are validated" becomes "the compiler validates queries", "the file is parsed by the loader" becomes "the loader parses the file". Passive is fine only when the actor is unknown or genuinely doesn't matter.
4. **Cut adverbs, or use a stronger verb.** "runs quickly" becomes "is fast" or the number. "significantly improves" becomes the measured delta. An adverb propping up a weak verb means the verb is wrong.
5. **Prefer the plain word.** "utilize" becomes "use", "leverage" becomes "use", "facilitate" becomes "help", "numerous" becomes "many", "in the event that" becomes "if". The fancier synonym is rarely clearer.
6. **Say what a handle stands for.** It applies anywhere in the text, not only in a decision. See rule 2 of "When the reader decides".

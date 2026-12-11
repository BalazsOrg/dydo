---
area: reference
type: reference
---

# dydo Principles

dydo's own product law, for reference: the axioms it builds on and the principles that follow
from them. dydo keeps this law in its `dydo-principles` skill, and `dydo init` and `update-dydo`
write this copy from it. Leave this file as dydo wrote it; your project's own principles live
in its principles skills, which `author-principles` writes.

## Axioms

### dydo-scarce-attention

**The user can't scale; agents can.** His attention is the scarce resource.

Principles that apply:

- `dydo-attention-human-decisions`
- `dydo-effort-right-sized-bureaucracy`

### dydo-aligned-intent

**Align intent.** The system is an extension of the user's will: his values, what he thinks is good
   code, and what he thinks is good aesthetically. His intent must be elicited, then reflected everywhere.

Principles that apply:

- `dydo-attention-human-decisions`
- `dydo-design-shared-language`

### dydo-finite-context

**An agent's context is finite.** A full context gets dumber or gets compacted, and either way it
   works worse.

Principles that apply:

- `dydo-context-keep-related-work`
- `dydo-context-pointers`

### dydo-everything-evolves

**Everything evolves.** Agents, tools and platforms keep getting better. The system stays modular and
   light so that something new never strands it.

Principles that apply:

- `dydo-design-outcomes-over-methods`
- `dydo-design-reuse-before-build`
- `dydo-effort-right-sized-bureaucracy`

### dydo-efficiency

**Efficiency.** The best result for the time and tokens spent.

Principles that apply:

- `dydo-context-keep-related-work`
- `dydo-design-reuse-before-build`
- `dydo-effort-right-sized-bureaucracy`
- `dydo-effort-right-agent`
- `dydo-review-high-impact`

### dydo-easy-path

**Agents are set up for success.** The easy path is the right path.

Principles that apply:

- `dydo-context-pointers`
- `dydo-design-outcomes-over-methods`

### dydo-verify-own-work

**Agents can verify their own work.** Consequence: by the time a PR reaches the user, he has very high
   confidence it is correct, because the problems were caught along the way.

Principles that apply:

- `dydo-effort-right-sized-bureaucracy`
- `dydo-review-high-impact`
- `dydo-verification-independent-evidence`

## Principles

### Attention

#### dydo-attention-human-decisions

Ask the user only what only he can decide, and make it clear whether he is needed.

The user's time and attention is the scarcest resource so agent time should be spent to try to figure it out or prepare the decision in order to minimize said human time. Asking a genuine question is good and important. Asking a question whose answer could have been found or deduced (docs, spec, there is only one good choice with no tradeoff) is a waste of human time.

**Applies when** an agent is about to put something before the user, such as a question, a choice between options, a status report or a PR that waits on his click.

**Can lose to** getting the call right, when the agent has looked and still can't tell whether a call is the user's, and a wrong guess would be built upon.

origin: [DECIDED, Part B](https://linear.app/bodnar-balazs/issue/DYD-1078#comment-9ac278c0-00f3-4688-9971-2693bfc14e38)

### Context

#### dydo-context-keep-related-work

Keep related work with one agent when the shared context is worth more than the split.

**Applies when** work is divided between agents, such as cutting a Project into tickets, splitting a ticket into sub-tickets or handing part of it to a native helper.

**Can lose to** independent judgement, when the work must be judged by an agent that didn't build it, as a review must.

origin: [DECIDED, Part B](https://linear.app/bodnar-balazs/issue/DYD-1078#comment-9ac278c0-00f3-4688-9971-2693bfc14e38)

#### dydo-context-pointers

Give the context needed now, and pointers to the rest.

**Applies when** context is written for another agent to read, such as a brief, a ticket or a doc.

**Can lose to** an exact record, when the reader must judge one exact text and what the pointer leads to may change before it is read, such as the user's words in an approval.

origin: [DECIDED, Part B](https://linear.app/bodnar-balazs/issue/DYD-1078#comment-9ac278c0-00f3-4688-9971-2693bfc14e38)

#### dydo-context-lean-skills

A skill carries only what its role needs, plus pointers to the rest.

**Applies when** a skill is written or edited, such as adding a rule, a caveat or an example to one.

**Can lose to** reliability, when missing a step would cost more than the lines it takes in the skill.

cites: `dydo-context-pointers`
origin: [DECIDED, Part B](https://linear.app/bodnar-balazs/issue/DYD-1078#comment-9ac278c0-00f3-4688-9971-2693bfc14e38)

### Design

#### dydo-design-outcomes-over-methods

Constrain outcomes, not methods.

**Applies when** an agent tells another what to do, such as in a ticket's contract, a brief or a step in a skill.

**Can lose to** safety and checkability, when the result is safe or checkable only if it is reached one way, such as merging through `dydo merge` or writing a trailer in the format a tool parses.

origin: [DECIDED, Part B](https://linear.app/bodnar-balazs/issue/DYD-1078#comment-9ac278c0-00f3-4688-9971-2693bfc14e38)

#### dydo-design-reuse-before-build

Don't reinvent the wheel unless it's really necessary.

**Applies when** an agent decides whether to reuse, adapt or build something, such as a tool, a skill, a format or a process step.

**Can lose to** fit, when the existing thing would have to be bent so far that adapting and maintaining it costs more than building new.

origin: [DECIDED, Part B](https://linear.app/bodnar-balazs/issue/DYD-1078#comment-9ac278c0-00f3-4688-9971-2693bfc14e38)

#### dydo-design-shared-language

Name things precisely and use each name for one meaning, so the user and agents mean the same things by the same terms.

This is the same idea as Matt Pocock's domain modelling. And in fact the idea of 'naming things' is as old as language. And the idea of if you name something you have power over it is very true. If a certain recurring thing has a precise name associated with it is half conquered. Anchor phrases are similar ideas. 'Axiom', 'Principle', 'Guard' all have specific meanings within Dydo and with them we nail down what we speak about without having to describe them each time

**Applies when** a concept is named or a named one is in reach, such as coining a word for something that keeps coming back, reaching for a second word for something a glossary already names, or giving an old name a new meaning.

**Can lose to** fidelity to a source, when someone's words are quoted as they were said, even where they use a term in another meaning, such as the user's verbatim rulings.

origin: [DECIDED, DYD-1100](https://linear.app/bodnar-balazs/issue/DYD-1100#comment-bdb6b643-f33d-4bd0-b801-c33566d63bca)

### Effort

#### dydo-effort-right-sized-bureaucracy

Bureaucracy has a right amount. Too little and the user becomes the bottleneck and chaos ensues; too much and work slows and tokens are wasted. Either way the result is worse.

**Applies when** something is added to or taken out of the process, such as a gate, a ticket Type, a record or a rule in a skill.

**Can lose to** the user's say, when he has asked for a step himself, such as his approval of every principle change, even where an agent judges it heavier than the work needs.

origin: [DECIDED, Part B](https://linear.app/bodnar-balazs/issue/DYD-1078#comment-9ac278c0-00f3-4688-9971-2693bfc14e38)

#### dydo-effort-right-agent

Use the right agent for the right task.

**Applies when** an agent is chosen for a piece of work, such as picking a model and effort, or choosing between a native helper and a ticket of its own.

**Can lose to** learning, when a bounded, reversible piece goes to a less proven model to find out what it can do.

origin: [DECIDED, Part B](https://linear.app/bodnar-balazs/issue/DYD-1078#comment-9ac278c0-00f3-4688-9971-2693bfc14e38)

### Review

#### dydo-review-high-impact

Review when it has a high impact: early enough so incorrect work isn't built upon, and late enough that the system can be observed.

**Applies when** an agent decides whether and where work gets a review, such as reviewing each change, reviewing the merged whole or sending an inquisition over landed work.

**Can lose to** flow, when waiting for the review would hold up more work than a late finding would undo, so the work is built upon unreviewed while the review still runs.

origin: [DECIDED, Part B](https://linear.app/bodnar-balazs/issue/DYD-1078#comment-9ac278c0-00f3-4688-9971-2693bfc14e38)

### Verification

#### dydo-verification-independent-evidence

Build confidence through complementary evidence and fresh judgement that catch different failures.

**Applies when** an agent decides what will prove work is right, such as choosing tests, choosing whether to drive the app or choosing reviewers.

**Can lose to** cost, when the failures another kind of evidence would catch cost less to fix later than to rule out now, such as a second reviewer on a one-line doc fix.

origin: [DECIDED, Part B](https://linear.app/bodnar-balazs/issue/DYD-1078#comment-9ac278c0-00f3-4688-9971-2693bfc14e38)

## Related

- [dydo Glossary](./dydo-glossary.md) - Axiom, Principle and Case law

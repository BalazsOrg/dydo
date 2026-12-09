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

**Applies when** to be written by Balazs.

**Can lose to** to be written by Balazs.

origin: [DECIDED, Part B](https://linear.app/bodnar-balazs/issue/DYD-1078#comment-9ac278c0-00f3-4688-9971-2693bfc14e38)

### Context

#### dydo-context-keep-related-work

Keep related work with one agent when the shared context is worth more than the split.

**Applies when** to be written by Balazs.

**Can lose to** to be written by Balazs.

origin: [DECIDED, Part B](https://linear.app/bodnar-balazs/issue/DYD-1078#comment-9ac278c0-00f3-4688-9971-2693bfc14e38)

#### dydo-context-pointers

Give the context needed now, and pointers to the rest.

**Applies when** to be written by Balazs.

**Can lose to** to be written by Balazs.

origin: [DECIDED, Part B](https://linear.app/bodnar-balazs/issue/DYD-1078#comment-9ac278c0-00f3-4688-9971-2693bfc14e38)

#### dydo-context-lean-skills

A skill carries only what its role needs, plus pointers to the rest.

**Applies when** to be written by Balazs.

**Can lose to** to be written by Balazs.

cites: `dydo-context-pointers`
origin: [DECIDED, Part B](https://linear.app/bodnar-balazs/issue/DYD-1078#comment-9ac278c0-00f3-4688-9971-2693bfc14e38)

### Design

#### dydo-design-outcomes-over-methods

Constrain outcomes, not methods.

**Applies when** to be written by Balazs.

**Can lose to** to be written by Balazs.

origin: [DECIDED, Part B](https://linear.app/bodnar-balazs/issue/DYD-1078#comment-9ac278c0-00f3-4688-9971-2693bfc14e38)

#### dydo-design-reuse-before-build

Don't reinvent the wheel unless it's really necessary.

**Applies when** to be written by Balazs.

**Can lose to** to be written by Balazs.

origin: [DECIDED, Part B](https://linear.app/bodnar-balazs/issue/DYD-1078#comment-9ac278c0-00f3-4688-9971-2693bfc14e38)

#### dydo-design-shared-language

Name things precisely and use each name for one meaning, so the user and agents mean the same things by the same terms.

This is the same idea as Matt Pocock's domain modelling. And in fact the idea of 'naming things' is as old as language. And the idea of if you name something you have power over it is very true. If a certain recurring thing has a precise name associated with it is half conquered. Anchor phrases are similar ideas. 'Axiom', 'Principle', 'Guard' all have specific meanings within Dydo and with them we nail down what we speak about without having to describe them each time

**Applies when** to be written by Balazs.

**Can lose to** to be written by Balazs.

origin: [DECIDED, DYD-1100](https://linear.app/bodnar-balazs/issue/DYD-1100#comment-bdb6b643-f33d-4bd0-b801-c33566d63bca)

### Effort

#### dydo-effort-right-sized-bureaucracy

Bureaucracy has a right amount. Too little and the user becomes the bottleneck and chaos ensues; too much and work slows and tokens are wasted. Either way the result is worse.

**Applies when** to be written by Balazs.

**Can lose to** to be written by Balazs.

origin: [DECIDED, Part B](https://linear.app/bodnar-balazs/issue/DYD-1078#comment-9ac278c0-00f3-4688-9971-2693bfc14e38)

#### dydo-effort-right-agent

Use the right agent for the right task.

**Applies when** to be written by Balazs.

**Can lose to** to be written by Balazs.

origin: [DECIDED, Part B](https://linear.app/bodnar-balazs/issue/DYD-1078#comment-9ac278c0-00f3-4688-9971-2693bfc14e38)

### Review

#### dydo-review-high-impact

Review when it has a high impact: early enough so incorrect work isn't built upon, and late enough that the system can be observed.

**Applies when** to be written by Balazs.

**Can lose to** to be written by Balazs.

origin: [DECIDED, Part B](https://linear.app/bodnar-balazs/issue/DYD-1078#comment-9ac278c0-00f3-4688-9971-2693bfc14e38)

### Verification

#### dydo-verification-independent-evidence

Build confidence through complementary evidence and fresh judgement that catch different failures.

**Applies when** to be written by Balazs.

**Can lose to** to be written by Balazs.

origin: [DECIDED, Part B](https://linear.app/bodnar-balazs/issue/DYD-1078#comment-9ac278c0-00f3-4688-9971-2693bfc14e38)

## Related

- [dydo Glossary](./dydo-glossary.md) - Axiom, Principle and Case law

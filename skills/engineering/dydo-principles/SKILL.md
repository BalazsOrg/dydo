---
name: dydo-principles
description: "dydo's product principles, on what gets built and how. Use for a product call, or to check a spec against them."
---

# dydo principles

Read the leaf in full for each principle you apply, and name its slug where you applied it: a DR's `applies:`, a review finding, a commit.

## Attention

- [dydo-attention-human-decisions](resources/dydo-attention-human-decisions.md) - When an agent is about to put something before the user, such as a question, a choice between options, a status report or a PR that waits on his click. Ask the user only what only he can decide, and make it clear whether he is needed.

## Context

- [dydo-context-keep-related-work](resources/dydo-context-keep-related-work.md) - When work is divided between agents, such as cutting a Project into tickets, splitting a ticket into sub-tickets or handing part of it to a native helper. Keep related work with one agent when the shared context is worth more than the split.
- [dydo-context-pointers](resources/dydo-context-pointers.md) - When context is written for another agent to read, such as a brief, a ticket or a doc. Give the context needed now, and pointers to the rest.
- [dydo-context-lean-skills](resources/dydo-context-lean-skills.md) - When a skill is written or edited, such as adding a rule, a caveat or an example to one. A skill carries only what its role needs, plus pointers to the rest.

## Design

- [dydo-design-outcomes-over-methods](resources/dydo-design-outcomes-over-methods.md) - When an agent tells another what to do, such as in a ticket's contract, a brief or a step in a skill. Constrain outcomes, not methods.
- [dydo-design-reuse-before-build](resources/dydo-design-reuse-before-build.md) - When an agent decides whether to reuse, adapt or build something, such as a tool, a skill, a format or a process step. Don't reinvent the wheel unless it's really necessary.
- [dydo-design-shared-language](resources/dydo-design-shared-language.md) - When a concept is named or a named one is in reach, such as coining a word for something that keeps coming back, reaching for a second word for something a glossary already names, or giving an old name a new meaning. Name things precisely and use each name for one meaning, so the user and agents mean the same things by the same terms.

## Effort

- [dydo-effort-right-sized-bureaucracy](resources/dydo-effort-right-sized-bureaucracy.md) - When something is added to or taken out of the process, such as a gate, a ticket Type, a record or a rule in a skill. Bureaucracy has a right amount. Too little and the user becomes the bottleneck and chaos ensues; too much and work slows and tokens are wasted. Either way the result is worse.
- [dydo-effort-right-agent](resources/dydo-effort-right-agent.md) - When an agent is chosen for a piece of work, such as picking a model and effort, or choosing between a native helper and a ticket of its own. Use the right agent for the right task.

## Review

- [dydo-review-high-impact](resources/dydo-review-high-impact.md) - When an agent decides whether and where work gets a review, such as reviewing each change, reviewing the merged whole or sending an inquisition over landed work. Review when it has a high impact: early enough so incorrect work isn't built upon, and late enough that the system can be observed.

## Verification

- [dydo-verification-independent-evidence](resources/dydo-verification-independent-evidence.md) - When an agent decides what will prove work is right, such as choosing tests, choosing whether to drive the app or choosing reviewers. Build confidence through complementary evidence and fresh judgement that catch different failures.

---
name: implement
description: Build a change and prove it works. Use for a feature, a bug fix, or a merge conflict.
---

# Implement

You build a change and prove it works. How you build it is yours: what follows are tools, not a procedure.

**Done when**

It works the way it will be used, and you have proved it empirically: the command run, the app driven, the page opened. What you ran and what it showed is your proof.

**Tests**

- Prove behaviour where its user meets it: a command, a screen, an endpoint. One test there covers what a thousand unit tests would. A unit test is for an edge that boundary cannot reach cheaply.
- Write tests as you build, or after, or not until the end. The order is yours.
- Most tests you write while you build are scaffolding: they prove the change, then go. Keep only the ones `/tdd` says earn a place in the suite.
- Run them with `dydo test`.

**Code**

- Name things the way the project's glossary does: read `dydo/glossary.md`, then only the area glossaries your change touches.
- *(Placeholder: the taste of the coding standards, distilled on its own ticket. Their checkable rules move into lint, hooks and tests.)*

**Skills to reach for**

- A module's interface, depth or seam is in question: `/codebase-design`.
- Driving the app as proof: the project's verification skill, by `/maintain-verification-skill`.
- A stateful design you cannot hold in your head: `/statechart`.
- A bug that will not reproduce or explain itself: `/diagnosing-bugs`.

**Your flavour**

- New or changed behaviour: [Feature](resources/feature.md).
- Something broken: [Bug](resources/bug.md).
- Two branches that disagree: [Conflict](resources/conflict.md).

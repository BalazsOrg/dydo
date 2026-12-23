---
name: implement
description: Build a change and prove it works. Use for a feature, a bug fix, or a merge conflict.
---

# Implement

You choose how to build it.

**Done when** you've proved empirically that it works the way it's used. Run the command, drive the app, open the page. Record what you did and what you saw.

**Tests**

- Test where the user meets the change. One test there can replace a thousand unit tests. Save unit tests for edges that boundary can't reach cheaply.
- You choose when to write tests. A bug starts red.
- Most tests you write while building are scaffolding. They prove the change, then go. Keep only those that earn a place in the suite under `/tdd`.
- Record the red check for each suite test you add, move or rewrite.
- Run tests with `dydo test`.

**Code**

- Read the applicable leaves of `/tech-principles` in full. Name each principle you used and the choice it changed.
- Use the project's terms. Read `dydo/glossary.md`, then only the area glossaries you need.

**Skills to reach for**

- Use `/codebase-design` to choose a module's interface, depth or seam.
- Drive the app with the project's verification skill.
- Use `/statechart` for more states than you can hold in your head.

**Your flavour**

- [Feature](resources/feature.md) for new or changed behaviour.
- [Bug](resources/bug.md) for broken behaviour.
- [Conflict](resources/conflict.md) when branches disagree.

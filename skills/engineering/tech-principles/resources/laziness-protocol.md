---
name: principle-laziness-protocol
description: "Apply when refactoring, evaluating diff size, or tempted to add abstractions, layers, or signal threading. Bias toward deletion and the smallest change that solves the problem."
disable-model-invocation: true
---

# Laziness Protocol

- **Consolidate decisions.** Do not repeat the same choice in several places. Put it behind one source of truth and pass the result as a simple flag.
- **Minimize the diff.** Make the smallest change that solves the problem. Fewer lines beat "elegant" boilerplate.
- **Whatever you do, do it right.** We don't do "quick fixes" which generate technical debt. We go the extra mile, it will pay off with interest. Just because you see something is off now doesn't mean that it's time for a premature refactor or overengineering. It's ripe for that when the piece of code is mature enough and it largely performs the function it is meant to. If it's not ripe yet, make sure your observation is preserved in either a `TODO(remove-when: …)` comment or a should/nit ticket. A TODO when you can name what makes it ripe at that spot; a ticket when you can't, or when the fix reaches past it.

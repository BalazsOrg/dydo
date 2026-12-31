---
area: guides
type: folder-meta
---

# Guides

Task-oriented documentation: how to accomplish specific things in this project.

## Purpose

This folder answers "How do I DO this?" - step-by-step instructions for common tasks. Read these docs when you need to implement something specific.

## Contents

- [Changelog records and gate evidence](./changelog-evidence.md) - what belongs in Git and what the evidence guard refuses.
- **getting-started.md** - First-time setup walkthrough
- **customizing-roles.md** - Creating custom roles and permission sets
- **writing-good-briefs.md** - How to write effective dispatch briefs
- **troubleshooting.md** - Common errors and recovery patterns
- [Turn on DYTEST](./turn-on-dytest.md) - from nothing to the first merge that DYTEST covers
- [Testing Strategy](./testing-strategy.md) - where each kind of proof runs, and the gates it owes
- [Testing Facade](./testing-facade.md) - this repository's test runner, its grammar and manifest
- [Testing Measurements](./testing-measurements.md) - what this repository's gates measure, per stack and platform
- [Mutation Testing](./testing-mutation.md) - how to run a mutation campaign on dydo's code, and only behind its shield

## When to Add Docs Here

Add to `guides/` when documenting:
- Step-by-step procedures
- Development workflows
- Best practices for specific tasks
- Setup and configuration guides

For conceptual background, use `understand/`. For reference specs, use `reference/`.

---

## Related

- [About DynaDocs](../reference/about-dynadocs.md)
- [Writing Documentation](../reference/writing-docs.md)
- [Understand](../understand/_understand.md)
- [Reference](../reference/_reference.md)
- [Project](../project/_project.md)

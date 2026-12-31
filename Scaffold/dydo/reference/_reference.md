---
area: reference
type: folder-meta
---

# Reference

Technical specifications and lookup documentation.

## Purpose

This folder answers "What are the exact specs?" - detailed reference material for when you need precise information. Look things up here, don't read cover-to-cover.

## Contents

- [Feature Spec Convention](./feature-spec-convention.md) - rules for temporary shared intent
- [Stack Records](./stacks/_stacks.md) - lint rules a project can adopt, one page per stack

- **writing-docs.md** - Documentation conventions and validation rules
- **dydo-commands.md** - CLI command reference
- **linear-workspace-standard.md** - Canonical Linear workspace setup (reserved for its HITL pass)
- **about-dynadocs.md** - About the DynaDocs system
- [Animatic](./animatic.md) - the animatic skill's voice, renderer, style and stitcher
- [CLI Commands: Setup and Documentation](./dydo-commands-core.md)
- [CLI Commands: Guard](./dydo-commands-guard.md)
- [CLI Commands: Linear and Mode](./dydo-commands-linear.md)
- [CLI Commands: Archive and Clean](./dydo-commands-worktrees.md)
- [CLI Commands: Archive Clean](./dydo-commands-archive-clean.md)
- [CLI Commands: PR Readiness](./dydo-commands-pr-ready.md)
- [CLI Commands: Merge](./dydo-commands-delivery.md)
- [CLI Commands: Merging into the Default Branch](./dydo-merge-into-master.md)
- [CLI Commands: What dydo merge asks DYTEST](./dydo-merge-dytest.md)
- [CLI Commands: Validation, Testing and Utilities](./dydo-commands-utilities.md)


## When to Add Docs Here

Add to `reference/` when documenting:
- API endpoints and schemas
- Configuration options
- Command references
- Technical specifications

For conceptual explanations, use `understand/`. For how-to guides, use `guides/`.

---

## Related

- [About DynaDocs](./about-dynadocs.md)
- [Writing Documentation](./writing-docs.md)
- [Understand](../understand/_understand.md)
- [Guides](../guides/_guides.md)
- [Project](../project/_project.md)

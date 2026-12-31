---
area: project
type: folder-meta
---

# Changelog

Chronological record of completed work. Essential for debugging and understanding what changed when.

## When to Write an Entry

Create a changelog entry when:
- A task is approved
- Significant changes are deployed
- Bugs are fixed

## Folder Structure

Organize by year and date:
```
changelog/
├── 2025/
│   ├── 2025-01-15/
│   │   ├── auth-refactor.md
│   │   └── token-migration.md
│   └── 2025-01-20/
│       └── api-versioning.md
└── 2026/
    └── ...
```

Date folders are optional. Track only regular, non-executable UTF-8 `.md` files without NUL bytes.
Keep generated output outside Git. The folders `artifacts`, `coverage`, `evidence`, `logs`, `receipts` and
`testresults` are reserved, regardless of case. `dydo check`, `dydo pr-ready` and the PR guard read Git's
index, so stage a converted page with `git add` before checking again.

## File Format

Filename: `topic-name.md` (kebab-case)

Required sections:
- **Summary** - What was done and why
- **Files Changed** - Every file touched (critical for debugging)

---

## Related

- [Project](../_project.md) - Project navigation
- [Decisions](../decisions/_decisions.md) - Why choices were made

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

## Releases

Each release entry carries an `## Upgrade steps` section: the commands and edits an existing
project runs to adopt it, each one a person can follow by hand, and every skill renamed. The
`update-dydo` skill reads it and applies the steps its own steps do not cover. The section says
None when a release has no steps.

A release whose commits rename terms mechanically also carries `### Merge normalisations` under
its Upgrade steps: one numbered entry per rename, in the order to apply them, each naming its
source, replacement, matching rule, scope and exceptions. Every change the commit makes in that
scope fits the rule or is named as carried by the merge; every use it keeps fits an exception.
`update-dydo` applies them to temporary copies of base, ours and theirs before a three-way merge,
so a renamed line does not conflict with a project's edit to it.

When writing dydo's release entry, check the changes since the previous release for renames
outside the files `update-dydo` merges, such as a Linear project, a label or a file outside
dydo's control. Include each rename once under `### Manual renames` in `## Upgrade steps`,
even if the ticket's entry omitted it. Reuse any step already written for the release.

Write one self-contained numbered step per rename. Give the old and new names, where the item
lives and what else changes. Each step must tell the agent applying the update to get the user's
OK before making each change and to list unapproved changes as pending for the user.

For other upgrade steps, the ticket's author writes them under `## Upgrade steps` in the
ticket's entry. The release author carries them into the release entry. `update-dydo` reads
only release entries.

- [dydo 4.0.0 - One captain per ticket, new skills and a checked updater](./2026/2026-12-23/dydo-4-0-0-captains-and-one-way-of-working.md)
- [dydo 3.6.0 - Review severities, safe feature merges, statecharts and guard fixes](./2026/2026-10-29/dydo-3-6-0-severities-walkthroughs-inquisition-proof.md)
- [dydo 3.5.1 - Downstream update fixes](./2026/2026-10-27/dydo-3-5-1-downstream-update-fixes.md)
- [dydo 3.5.0 - Dispatch rule, decision skill and overnight mode](./2026/2026-10-23/dydo-3-5-0-dispatch-decisions-overnight-mode.md)
- [dydo 3.4.1 - Guard refusals as a deny decision](./2026/2026-10-18/dydo-3-4-1-guard-deny-decision.md)
- [dydo 3.4.0 - New-file nudges and --root](./2026/2026-10-17/dydo-3-4-0-new-file-nudges-and-root.md)
- [dydo 3.3.0 - Working specs and communication](./2026/2026-10-14/dydo-3-3-0-working-specs-and-communication-skills.md)
- [dydo 3.2.0 - Sitrep and skill voice](./2026/2026-10-10/dydo-3-2-0-sitrep-and-skill-voice.md)
- [dydo 3.1.5 - Skill release preparation](./2026/2026-10-05/dydo-3-1-5-skill-release.md)
- [dydo 3.1.3 - Map change memory](./2026/2026-10-04/dydo-3-1-3-map-change-memory.md)
- [dydo 3.1.2 - Map labels](./2026/2026-10-02/dydo-3-1-2-map-labels.md)
- [dydo 3.1.1 - Map polish](./2026/2026-09-27/dydo-3-1-1-map-polish.md)
- [dydo 3.1.0 - Linear project map](./2026/2026-09-25/dydo-3-1-0-linear-project-map.md)
- [dydo 3.0.0 - Linear PM and Notion runtime removal](./2026/2026-08-27/dydo-3-0-0-linear-pm-and-notion-runtime-removal.md)

---

## Related

- [Decisions](../decisions/_decisions.md) - Why choices were made

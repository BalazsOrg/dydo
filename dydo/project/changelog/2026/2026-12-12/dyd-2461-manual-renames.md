---
area: project
type: changelog
date: 2026-12-12
---

# DYD-2461 - Manual renames: one home for renames a project repeats by hand

## Summary

The `papercut` skill finds a team's Linear project by the name `Papercuts`
([DYD-1547](https://linear.app/bodnar-balazs/issue/DYD-1547)). dydo's own project was renamed from
`Agent friction`, but every other project keeps its old name until someone renames it, and no
upgrade step said so until review caught it
([DYD-1585](https://linear.app/bodnar-balazs/issue/DYD-1585)). `update-dydo` merges files; it
cannot rename a Linear project, a label or a file outside dydo's control.

The changelog's Releases rule now gives such renames one home: `### Manual renames` under a release
entry's Upgrade steps ([DYD-2461](https://linear.app/bodnar-balazs/issue/DYD-2461)). It also says
how a ticket's step reaches the release entry, as the coordinator decided for
[DYD-2358](https://linear.app/bodnar-balazs/issue/DYD-2358) question 4: the ticket writes it in its
own entry, and the release entry's author carries it in. Each manual rename's step says, read
alone, that its changes wait for the user's OK and are listed for the user as pending without it.

The ticket-captain's Implement resource carries the same path in full, so a project whose
changelog hub predates this rule still knows where to record such a rename and how it reaches the
release entry.

## Upgrade steps

The release captain carries this section into the 4.0.0 release entry's Upgrade steps. This entry
does not start that release entry, and `update-dydo` does not read it from here.

```markdown
### Manual renames

1. Papercuts project. A team with no `Agent friction` Linear project skips this step. Otherwise,
   ask the user's OK for the two Linear changes below, on the team of this repository, before
   making either. Make only the changes the user approves, and list each other one for the user
   as pending, unmade.
   - Rename the `Agent friction` project to `Papercuts`. The `papercut` skill finds the project
     by that name; until the rename, agents put their papercuts in their final report instead.
   - In its description, replace the filing rule with: "Load the `papercut` skill
     (`skills/productivity/papercut/SKILL.md`) and follow it. The skill owns the filing rule; this
     description does not repeat it."
```

No change in this entry renames a term mechanically across documents a project merges, so it has
no merge normalisations.

## Files Changed

`dydo/project/changelog/_changelog.md`,
`skills/roles/officers/ticket-captain/resources/implement.md`, and this entry.

## Related

- [Changelog](../../_changelog.md) - Releases, the Upgrade steps rule and Manual renames
- [DYD-2355 - Coverage is a metric](../2026-12-09/dyd-2355-coverage-metric.md) - the same carry-forward, for its steps

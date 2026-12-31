---
area: guides
type: guide
---

# Axioms, principles and decisions

Should a train app show yesterday's timetable when it can't refresh the data?
An old timetable might help a rider plan a transfer or make them miss it.

## Find what guides the choice

1. **Axioms** are assumptions you take as given. Change one only when the world
   it describes changes. The Rail team assumes riders lose signal in tunnels.
2. **Principles** follow from your axioms and tell you which values to weigh.
   Rail values both offline access and up-to-date information.
3. **Case law** shows why one value won in earlier circumstances. Look for
   decision records and case studies that weighed the same values. Case studies
   are optional. Use one as precedent only after the project owner approves it.

Check whether the facts that tipped the earlier decision still hold. Your
current axioms and principles take priority over past decisions. If they lead
you to a different choice, explain why.

To decide whether to write a principle, ask whether someone could reasonably
choose differently and still be right. If so, name what could outweigh it.
If there's only one correct answer and you can check it mechanically, put it
in a test or lint rule.

## Record the decision

In every new decision record, list the identifiers of the principles or axioms
you applied under `applies:`. If none applies, use `new-ground` there. For each
trade-off you resolved, say what won and why under `weighed:`. Omit that field
if there was no trade-off.

Rail chooses to show the last timetable with its download date.

```yaml
applies: [rail-access-offline, rail-data-freshness]
weighed:
  - rail-access-offline over rail-data-freshness, because riders in tunnels still need to plan transfers
```

## Keep your principles current

Use your project's `tech-principles` for engineering choices. The dydo skills
archive supplies the starting set. Use your own `<product>-principles` to
decide what to build and how it should work for users. When technical and
product values conflict, the project owner decides which takes priority.
dydo's own product principles are a read-only reference for how agents work.

Keep axioms in your docs. Under each axiom, list the principles that apply to
it. A principle can cite broader principles in `cites:` but never names an
axiom. Each chain must end at a principle listed under an axiom.

When a decision reveals a value worth keeping, use your project's copy of the
[`author-principles` skill](https://github.com/BalazsOrg/dydo/blob/4139b1d615468fc6fe2d5c47929838f3df54e2fe/skills/engineering/author-principles/SKILL.md)
to draft the change. The project owner must approve the exact text of every
change to axioms or principles before you make it.

## Related

- [When to write a decision record](../project/decisions/_decisions.md)
- [Guides](./_guides.md)

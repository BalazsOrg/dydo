# Skills

The 48 canonical dydo skills, sorted by kind:

- [`roles/`](roles/README.md) - 3 skills. The skills that carry an identity: `roles/officers/`
  hold something and never switch (coordinator, ticket-captain, chief-of-staff). Every agent
  dispatched onto a ticket is its ticket-captain.
- [`engineering/`](engineering/README.md) - 21 skills. The craft: diagnosing, shaping, designing
  and testing code.
- [`productivity/`](productivity/README.md) - 24 skills. Thinking, writing, and moving work along
  with the user.

A project copies 45 of the 48 skills. On supported Linux and Windows systems, the CLI installs
`statechart` separately. Only this repository needs `dydo-principles` and `verify-dydo`.

`setup-skills.mjs` walks the tree by rule, not by depth: a folder holding `SKILL.md` is a skill, and
any other folder under `skills/` is a category to walk into. It still projects every skill flat into
`.claude/skills/<skill>` and `.agents/skills/<skill>` - the category folders are a source-tree
convenience only; each host still sees one flat entry per skill with no category level.

Each skill's frontmatter carries `disable-model-invocation: true` when it is **user-invoked** (the
user names it explicitly); otherwise it is **model-invoked** (an agent may load it on its own
judgment). Each category README lists its skills with their invocation mode and one-line
description, taken from the skill's own frontmatter; `roles/README.md` lists the officers under
their own heading.

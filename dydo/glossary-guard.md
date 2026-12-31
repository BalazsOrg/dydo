---
area: general
type: reference
---

# Guard Glossary

Read this glossary when the topic touches the guard: which paths agents may read or write, and the
rules that warn them.

## Hook

Any code the guard runs on a host event, such as a tool call: a hook compiled into dydo, a project's
C# plugin, or a program in any other language. Once DR 075's migration lands, the guard is the only
hook a host registers, and it dispatches every other one. Some hooks never speak to the agent; those
that do are **Nudges**.

**See also:** [DR 075](./project/decisions/075-what-dydo-ships-stack-records-lint-packages-and-hooks.md)

## Nudge

A **Hook** that speaks to the agent with a helpful message, at one of three severities: `notice`,
`warn` or `block`. A block is always a nudge. Until DR 075's migration lands, a nudge is a pattern
plus a message in `dydo.json`, and the guard merges dydo's shipped `block` nudges in memory on every
evaluation, so `dydo.json` can neither remove nor downgrade them.

**See also:** [Guard System: Nudges](./understand/guard-system-nudges.md#layer-3-nudges),
[DR 075](./project/decisions/075-what-dydo-ships-stack-records-lint-packages-and-hooks.md)

## Off-Limits

The **Path Tier** whose patterns block a file tool or a known shell command that names a matching path,
reads included: secrets, credentials and dydo's `dydo/_system/**` machine state. It does not keep a secret
safe: a search of the folder around the file passes, and so does a command the guard has no rule for. A `## Whitelist` section carves narrow
exceptions to the configured patterns.

**See also:** [Files Off-Limits](./files-off-limits.md)

## Path Tier

One of the two path classes `dydo/files-off-limits.md` declares, **Off-Limits** and **Protected**,
both binding every agent.

**See also:** [Guard System: Path Tiers](./understand/guard-system-paths.md#layer-1-path-tiers)

## Protected

The **Path Tier** that every agent may read, and that no file tool or known shell command may write or
delete. Its patterns sit under
`## Protected Patterns` in `dydo/files-off-limits.md`, which a project may extend. dydo's own
members are `dydo/index.md`, `dydo/files-off-limits.md` and `dydo.json`, the last always protected;
dydo's own commands still rewrite what they manage. `dydo guard lift` opens a protected path, or the
whole tier, for writing until it expires; only the user runs it.

**See also:** [Guard System: Path Tiers](./understand/guard-system-paths.md#layer-1-path-tiers),
[dydo guard lift](./reference/dydo-commands-guard.md#dydo-guard-lift)

## Related

- [Glossary](./glossary.md) - the root glossary
- [Guard System](./understand/guard-system.md)

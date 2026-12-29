---
area: guides
type: guide
---

# Getting Started

The framework setup checklist: how an agent, or a user, builds dydo into a project from install to
the first claimable ticket, Linear workspace and host configuration included. Follow it top to
bottom. Every step says how to tell it is already done, so it also serves a project that has dydo
half set up.

## Prerequisites

- a Git repository for durable knowledge and reviewable proof;
- Claude Code or Codex, or both;
- Node.js, to run `setup-skills.mjs`;
- a Linear workspace with one team for the project's work.

## 1. Install or update dydo

```bash
dotnet --list-runtimes        # must show Microsoft.NETCore.App 10.0.16 or a later 10.x
dotnet tool install -g dydo   # to update: dotnet tool update -g dydo
dydo version
```

This needs a .NET SDK, 10 or later. What you get depends on the machine:

| Machine | Program | Also needs |
|---|---|---|
| macOS, or Linux with glibc 2.27 or later, on x64 or arm64 | native, with .NET built in | nothing |
| Windows, Alpine Linux, and every other | runs on your .NET | a .NET 10 runtime; for the network commands, 10.0.16 or a later 10.x |

**Look before you install or update.** Where dydo runs on your .NET, `dotnet --list-runtimes` should show
Microsoft.NETCore.App 10.0.16 or a later 10.x; SDK 10.0.405 and 10.0.116 are the first to bring it. An older .NET 10 has a
hole in its certificate checks. dydo starts on it and the guard works, but dydo warns, and the commands that use the network
refuse to run: `dydo map`, `survey`, `usage`, `merge` and `statechart resume`. With no .NET 10 runtime at all,
`dotnet tool` reports success, but dydo does not start and the guard is off. Afterwards, `dydo version` must print the new
version. When an update was cut off, there may be no `dydo` at all: run `dotnet tool update -g dydo` again.

The guard hook starts `dydo` by name, so it must be on your `PATH`; a tool that only a project's
`dotnet-tools.json` names is not. A NuGet mirror needs `dydo` and, in the same version, the package for each
platform that it names, such as `dydo.linux-x64` or `dydo.any`.

A security fix in .NET reaches the native program and the archives below only with a new dydo release, so update
dydo when one says so. Where dydo runs on your .NET, update .NET.

Without the SDK, take the archive for your platform from the
[latest release](https://github.com/BalazsOrg/dydo/releases/latest), which needs no .NET, and put `dydo`
on your `PATH`.
npm has no dydo after 3.5.1. If yours came from there, run `npm uninstall -g dydo` once the new one
is in place, and open a new shell.

Done when `dydo version` prints the latest release.

## 2. Initialize a fresh tree, or join an existing one

Fresh tree:

```bash
dydo init codex       # or: dydo init claude / dydo init all / dydo init none
```

Every mode creates the documentation tree and `AGENTS.md`, the one entry file Claude Code and Codex both read, and adds both skill projection folders
to `.gitignore` - `/.claude/skills/` for Claude Code and `/.agents/skills/` for Codex. The `claude`,
`codex` and `all` modes also wire the guard hooks for the chosen runtimes into committed files, so a
fresh clone is guarded. Claude Code must be 2.1.281 or later to read `AGENTS.md`. The [command reference](./../reference/dydo-commands-core.md#dydo-init) lists every file init
writes. Initialization creates durable Decisions, changelog and pitfalls documentation;
live work, FutureFeatures included, stays in Linear.

An existing tree, which has `dydo.json` at its root, is not re-initialized. The framework documents
under `dydo/` are the project's own from then on; edit them in place. Another machine or runtime
joining an already-initialized project runs `dydo init codex --join` or `dydo init claude --join`,
which wires the runtime without touching the documentation tree, writes this machine's allow list
for Claude Code, and keeps both skill projection lines in `.gitignore`.

## 3. Install the skills

Do this before the first agent session: the scaffolded `AGENTS.md` sends a session
that thinks with the user to the `co-thinker` skill, and every role is a skill. The skills do not
come with the package, and `dydo init` does not write them.

1. Copy `skills/`, `setup-skills.mjs` and `third-party-notices/` from the
   [dydo repository](https://github.com/bodnarbalazs/dydo) into the project root. A skill is one
   plain `skills/<category>/<name>/` folder: the roles under `roles/officers/`,
   every other skill under `engineering/` or `productivity/`. The notices carry the MIT licences of
   the adapted skills and travel with them.
2. Commit all three. From then on they are the project's own, edited in place; there is no compile
   step. To update them later, load the `update-dydo` skill.
3. Run `node setup-skills.mjs` from the project root. It walks the tree by rule, so a folder holding
   `SKILL.md` is a skill and any other folder a category, and links each skill flat into
   `.claude/skills/<name>/` and `.agents/skills/<name>/`. Every fresh clone runs it once.
4. The script always creates both folders, and init gitignores both regardless of which host is
   wired, so no single-host project needs to add the other folder's line itself.

Done when the Claude and Codex discovery roots contain whole-directory projections for every skill.
OpenCode may read those roots as well; that is untested, and dydo has no OpenCode init mode.

## 4. Connect Linear

Agents reach Linear through its official MCP server, which writes as the user who authorized it.
Check first: list the team's tickets over the MCP. If that answers, go to step 5.

Claude Code:

```bash
claude mcp add --transport http linear-server https://mcp.linear.app/mcp
```

then `/mcp` in a session to authorize.

Codex:

```bash
codex mcp add linear --url https://mcp.linear.app/mcp
```

which prompts the Linear login. A first-time Codex install needs `experimental_use_rmcp_client = true`
under `[features]` in `~/.codex/config.toml`.

## 5. Bring the workspace to the standard

The [Linear Workspace Standard](../reference/linear-workspace-standard.md) is the target. Compare
the team against it over the MCP and fix the differences. The MCP creates labels; statuses, project
statuses and templates are the user's clicks, so list exactly what is missing, with the standard's
names and order for statuses and names and colours for labels, and walk the user through it.

1. **Ticket statuses.** Use the standard's
   [seven statuses](../reference/linear-workspace-standard.md#setting-up) in the order listed.
   dydo 4.0.0 retires `Implementing`, `In Review` and `Ready to Merge`. If the team still has one,
   its workspace owner deletes it once no ticket is in it and no skill the team uses names it. Keep
   Sub-issue auto-close off.
2. **Project statuses.** `Backlog`, `Planning`, `Planned`, `In Progress`, `Completed`, `Canceled`.
3. **Labels.** The `Type` group with its ten labels, the `Mode` group with `AFK` and `HITL`,
   and the `Severity` group with `blocker` `#E5484D`, `should` `#FFB224` and `nit` `#8B8D98`;
   colours as listed in the standard. Retire what the standard does not name.
4. **Ticket templates.** One per Type, its body from the standard.
5. **Priority.** Nothing to create; the standard's guide says how the map holder uses it.

Done when the MCP read-back shows the standard's seven ticket statuses in order and matches the
standard for labels and templates. The workspace's project settings must also list the six Project
statuses, which no MCP tool reads.

An existing team can complete setup while it still keeps whichever of `Implementing`, `In Review` and
`Ready to Merge` it already has. No other extra ticket statuses are allowed.

## 6. Fill in the project's context

- `dydo/understand/about.md`: purpose and domain;
- `dydo/understand/architecture.md`: components and boundaries;
- `dydo.json`: the nudges and the scan exclusions;
  see [Configuration](../reference/configuration.md).

Done when `dydo check` no longer warns about uncustomized foundation documents.

## 7. Host configuration

The spawn tree needs three layers below the top-level session - the user's own, or a
coordinator's: ticket-captain, a sub-captain, and a native helper under it.

- Claude Code: `.claude/settings.json` contains `env.CLAUDE_CODE_MAX_SUBAGENT_SPAWN_DEPTH = "3"`.
- Codex: the project's `.codex/config.toml` contains `[agents]` with `max_depth = 3` and
  `max_concurrent_threads_per_session = 16`.

`dydo init claude`, `codex`, or `all` writes the selected project settings and rejects conflicting
managed values instead of replacing them. These settings express project configuration intent; they do
not prove host acceptance or available runtime capacity. Codex V2 and configuration reload behavior
remain host qualifications. Done when the selected files carry the keys.

## 8. Check

```bash
dydo check
dydo fix
```

Both clean. Then one live check: assign an existing ticket to yourself over the MCP and unassign it,
and read the team's statuses back. That proves the claim, the write path and the status set without
touching a status, which only a captain sets.

## Run work through Linear

The operating model is in the [Work Model](../understand/work-model.md): an idea goes to a
co-thinker, a ripe one becomes a Project through `to-project`, the Project's coordinator keeps
captains on its ready tickets (H4, H5), captains own tickets, and the user acts at the gates.

The writer's officer merges a change into the feature branch on a PASS. The same officer merges
a two-way PR into main AFK once its evidence is complete and the coordinator gives it a turn.
A one-way PR into main waits for the user to click Merge. A change is Done only after it merges:
when hosted CI is green on the merge SHA and, for source the project has DYTEST cover, DYTEST has a green
receipt on the merge tree.

The [Working-Tree Standard](./working-tree-standard.md) says which branch and worktree each of them
works in.

## Related

- [DynaDocs](../reference/about-dynadocs.md)
- [Linear Workspace Standard](../reference/linear-workspace-standard.md)
- [Configuration](../reference/configuration.md)
- [Customizing Roles](./customizing-roles.md)
- [Work Model](../understand/work-model.md)

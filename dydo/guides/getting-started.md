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

- A Git repository for durable knowledge and reviewable proof.
- Claude Code or Codex, or both.
- Node.js to run `setup-skills.mjs`.
- A Linear workspace with one team for the project's work.
- T3 Code for ticket dispatch and the thread link each captain puts on their ticket.
  You can install and run the local CLI without T3.

## 1. Install or update dydo

**Updating?** Start the new version in an empty folder before replacing your working copy.
Follow [Update the CLI](https://github.com/BalazsOrg/dydo/blob/master/skills/productivity/update-dydo/resources/cli.md).

For a fresh install from NuGet, you need .NET SDK 10 or later.

| Machine | Program | Also needs |
|---|---|---|
| macOS, or Linux with glibc 2.27 or later, on x64 or arm64 | native, with .NET built in | nothing |
| Windows, Alpine Linux, and every other | runs on your .NET | .NET 10 to start, 10.0.16 or a later 10.x for network commands |

Where dydo runs on your .NET, check `dotnet --list-runtimes` first. Look for Microsoft.NETCore.App
10.0.16 or a later 10.x. SDK 10.0.405 and 10.0.116 are the first to bring it. Without a .NET 10
runtime on those machines, installation can succeed but dydo will not start and the guard is off.
An older .NET 10 has a hole in its certificate checks. The guard works, but dydo warns and
`dydo map`, `survey`, `usage`, `merge` and `statechart resume` refuse to run.

```bash
dotnet tool install -g dydo
dydo version
```

Check that the new version prints. Retry an interrupted update at once, as it can leave you without `dydo`.

The guard hook starts `dydo` by name, so it must be on your `PATH`; a tool that only a project's
`dotnet-tools.json` names is not. A NuGet mirror needs `dydo` and, in the same version, the package for each
platform that it names, such as `dydo.linux-x64` or `dydo.any`.

A security fix in .NET reaches the native program and the archives below only with a new dydo release, so update
dydo when one says so. Where dydo runs on your .NET, update .NET.

Without the SDK, use a self-contained archive from the
[latest release](https://github.com/BalazsOrg/dydo/releases/latest) on Windows x64, or on macOS
or Linux with glibc 2.27 or later on x64 or arm64. Put `dydo` on your `PATH`.
There is no Alpine archive. On Alpine, use the .NET SDK and runtime above to install the tool.

npm has no dydo after 3.5.1. If yours came from there, run `npm uninstall -g dydo` once the new one
is in place, and open a new shell.

Done when `dydo version` prints the latest release.

## 2. Initialize a fresh tree, or join an existing one

Fresh tree:

```bash
dydo init codex       # or: dydo init claude / dydo init all / dydo init none
```

Every mode creates the documentation tree. If `AGENTS.md` exists, init keeps it. Make sure it
links to `dydo/index.md`. Otherwise init writes the entry file for you. Claude Code needs
2.1.281 or later to read it. Both skill folders go in `.gitignore`, `/.claude/skills/` for
Claude Code and `/.agents/skills/` for Codex.

Commit the hooks for the hosts you selected, `.claude/settings.json` and/or `.codex/hooks.json`.
If Git ignores one, init and `dydo validate` warn that new clones will miss it.
**Everyone using Codex** must open or reopen the project and review and trust the hooks after
setup, joining or a change to the hooks. Until then Codex runs without the guard.
The [command reference](../reference/dydo-commands-core.md#dydo-init) lists what init writes.

An existing tree, which has `dydo.json` at its root, is not re-initialized. The framework documents
under `dydo/` are the project's own from then on; edit them in place. Another machine or runtime
joining an already-initialized project runs `dydo init codex --join` or `dydo init claude --join`,
which wires the runtime without touching the documentation tree, writes this machine's allow list
for Claude Code, and keeps both skill projection lines in `.gitignore`.

## 3. Install the skills

Install the skills before the first agent session. The scaffolded `AGENTS.md` names `co-thinker`
and every role is a skill. `dydo init` leaves installation to you.

For a fresh copy, run this from the project root in Bash (Git Bash on Windows). Use a new directory
outside the project for `<clone>` and the release matching `dydo version` for `<tag>`. For updates,
use the `update-dydo` skill instead.

This checks every destination before extracting. If it lists conflicts, stop before linking.
Keep your files, including uncommitted work. Open `<clone>/dydo-skills.tar` outside the project.
Follow `skills/productivity/update-dydo/SKILL.md` inside that archive to compare the two copies
and choose what to keep, take or merge.

```bash
git clone --no-checkout https://github.com/BalazsOrg/dydo "<clone>" &&
git -C "<clone>" archive -o dydo-skills.tar "<tag>" -- skills setup-skills.mjs third-party-notices \
  ":(exclude,glob)skills/**/test/**" ":(exclude,glob)skills/**/tests/**" \
  ":(exclude)skills/engineering/dydo-principles" ":(exclude)skills/engineering/verify-dydo" \
  ":(exclude)skills/engineering/statechart" &&
(
  archive="<clone>/dydo-skills.tar"
  paths=$(tar -tf "$archive") || exit 1
  blocked=0
  while IFS= read -r item; do
    path=${item%/}
    [[ -e $path || -L $path ]] || continue
    [[ $item == */ && -d $path && ! -L $path ]] && continue
    printf 'Already exists: %s\n' "$path" >&2
    blocked=1
  done <<< "$paths"
  (( blocked == 0 )) && tar -xkf "$archive"
)
```

This leaves out dydo's own `dydo-principles` and `verify-dydo`, upstream test trees and
`statechart`. Keep your own skills' tests and the adapted skills' MIT notices.

On Linux x64 or Arm64 and Windows x64, run `dydo statechart install-skill --root "<absolute project path>"`
with the matching CLI. It writes the receipt that a plain copy lacks. On Windows use a path such
as `C:/Work/My Project`. If you already copied `skills/engineering/statechart/` without its
receipt, move the whole folder outside `skills/` first and keep it. See the
[platform commands and recovery](../reference/dydo-commands-core.md#dydo-init).

Once the installer succeeds, or directly on macOS, run `node setup-skills.mjs`. It links each
skill into `.claude/skills/` and `.agents/skills/`. Run it once per clone. Commit `skills/`,
`setup-skills.mjs` and `third-party-notices/`, including the installed `.statechart-skill.json`
receipt. Leave the installed statechart folder unchanged. Edit the other skills in place.

Done when the Claude and Codex discovery roots contain whole-directory projections for every skill.
OpenCode may read those roots as well; that is untested, and dydo has no OpenCode init mode.

## 4. Connect Linear

Agents reach Linear through its official MCP server, which writes as the user who authorized it.
List the team's tickets over the MCP. If the request succeeds, go to step 5. An empty list is fine.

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
the team against it over the MCP and fix the differences. The MCP creates labels; statuses are the
user's clicks, so list exactly what is missing, with the standard's names and order, and walk the
user through it.

1. **Ticket statuses.** Use the standard's
   [seven statuses](../reference/linear-workspace-standard.md#setting-up) in the order listed.
   dydo 4.0.0 retires `Implementing`, `In Review` and `Ready to Merge`. If the team still has one,
   its workspace owner deletes it once no ticket is in it and no skill the team uses names it. Keep
   Sub-issue auto-close off.
2. **Labels.** The `Type` group with its ten labels, the `Scope` group with its four, the `Mode` group
   with `AFK` and `HITL`, and the `Severity` group with `blocker`, `should` and `nit`. The colours are
   yours to choose. Keep any other label the team uses.
3. **Priority.** Nothing to create; the standard's guide says how the map holder uses it.

Done when the MCP read-back shows the seven ticket statuses in order, the four label groups and
both Linear projects for this team, `CI findings` and `Papercuts`. Create whichever is missing.
If `Agent friction` awaits its rename to `Papercuts`, leave that to the upgrade and avoid a duplicate.
dydo asks for no ticket templates and no Project statuses of its own.

An existing team can complete setup while it still keeps whichever of `Implementing`, `In Review` and
`Ready to Merge` it already has. The owner can keep the team's custom statuses.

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

Init and `--join` reject conflicting spawn limits. They turn native memory off even if set to
`true`, with `autoMemoryEnabled` in Claude settings and `memories = false` under `[features]` in
Codex. Check the selected files for those settings. The files alone cannot prove runtime
capacity or hook trust.

## 8. Check

```bash
dydo check
dydo fix
```

Once both are clean, read the team's statuses over the MCP. This checks read access only.
Leave tickets and assignments alone during setup.

Check writes when a captain takes the first real ticket. Read it back and confirm it is
`In Progress` with the captain's thread link titled `T3 · <role> · <model>`. If Linear
cannot attach the link, look for it alone in a top-level comment.

## Run work through Linear

The operating model is in the [Work Model](../understand/work-model.md): an idea goes to a
co-thinker, a ripe one becomes a Project through `to-project`, the Project's coordinator keeps
captains on its ready tickets (H4, H5), captains own tickets, and the user acts at the gates.

After a PASS on any target, only the user merges one-way or reserved PRs.
The writer's officer merges the rest. Once checks pass, the officer merges into the feature
branch or waits for the coordinator's turn into the default branch.

Before agents can merge into the default branch, the owner must put
[`guardPaths`](../reference/dydo-merge-into-master.md#the-list) in `dydo.json` on that branch.
Init leaves this choice to the owner. List the paths whose changes need your click, such as CI
workflows and migrations. Each entry must match a file there. Until then, you merge into main
yourself.

A change is Done only after it merges:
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

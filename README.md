# Dydo

## What it is
Dydo is my opinionated workflow to build software projects with agents.
It has:
- Skills
	- Telling agents how to get work done, what roles they should play and how they should interact with the other agents
- A CLI tool which
	- Scaffolds the docs and wires the guard hook into Codex and Claude Code
	- Has a nudge system which uses Regex patterns in a guard hook to deny/warn on agent actions with helpful messages like
		- Don't hand-edit migrations, use "X" instead.
		- Don't invoke "this command" like this use it "like this"
	- Provides other handy commands like
		- Proxies a python swiss-army knife test runner script
		- Checks for broken links in the docs
- Documentation structure
	- [Diátaxis](https://diataxis.fr/) inspired structure
		- Guides
		- Reference
		- Understand
		- Project
		- Root glossary, listing the area glossaries
	- Auto generated placeholder files like
		- About
		- Architecture

## How to use it
Don't. Seriously. Build your own system.
Because it should reflect:
- How you work
- What you work on
- With what stack
- What "good" (code) looks like to you

So I suggest you cherry pick ideas, fork the project, point your agent at it, steal what you need.
You can use it as is (as I use it), but it will reflect MY values and not necessarily yours.
It is built to be customizable, but only to a degree. If you still want to give it a try as is point your agent to [Getting Started](https://github.com/BalazsOrg/dydo/blob/master/dydo/guides/getting-started.md) and follow their instructions.

## Axioms
Everything in Dydo follows from seven axioms, and every change is judged against them ([the full page](https://github.com/BalazsOrg/dydo/blob/master/dydo/law/dydo/axioms.md)):
1. I can't scale; agents can.
2. Align intent: the system is an extension of my will, values and taste.
3. An agent's context is finite.
4. Everything evolves, so the system stays modular and light.
5. Efficiency: the best result for the time and tokens spent.
6. Agents are set up for success: the easy path is the right path.
7. Agents can verify their own work, so by the time a PR reaches me I have very high confidence it's correct.

## Overview
So how does dydo work in practice?

I break the work with a software product into many Linear projects. Each project is a map, where the tickets are the nodes, they are marked with statuses and labels. Every open project has a coordinator: a mechanical agent that keeps the Ticket Captains moving, watches that they're alive and paces the merges. Anything needing judgement goes to a fresh agent on its own ticket: re-charting the map goes to a captain on a Wayfinding ticket, hard calls to a council, and only what's worth my time comes to me. Every agent dispatched onto a ticket is its Ticket Captain, whether the ticket is a change, a review, a bug or a question; it does the work itself or splits it among sub-captains, and hands lookups to native helpers.

Each ticket is either AFK or HITL
- AFK is completed without me if everything goes according to plan
- HITL happens with my direct involvement and guidance

These are the types of tickets:
- Feature
	- Some new feature is being built or improved upon
- Bug
	- A bug gets reported, then it gets reproduced and fixed
- Enablement
	- Some user-involved setup which other work depends on (creating an api key)
- Review
	- An independent verdict on another agent's work, at one scope: from a quick evidence check of one change up to an inquisition, the audit where sub agents not only look at the code like reviewers, but also try to come up with ways which it could break and they test these hypotheses out to verify them. A blocker it finds becomes a bug under the ticket it judged
- Grilling
	- An agent asks me questions about my intent and vision, I understand and weigh the choices and out of these sessions come Decision Records, plans and further tickets which can be navigated
- Wayfinding
	- When the route towards a destination is in fog, a captain charts the next tickets towards it
- Prototype
	- An interactive session where throwaway code gets created mostly for UI decisions, the winner code may become preserved as a starting guide for the actual implementation
- Question
	- When some decision is needed which is not answerable from any previous artifact (implementation plan, DR, docs, etc.) work stops until it's resolved so things don't go in incorrect ways
- Research
	- When some question needs to be answered there is a research work where an agent sends out native helpers then verifies the evidence and presents the findings
- Walkthrough
	- Happens each time before the feature is merged back to master (or when requested), this is the final, hands-on review where things get spot checked by me and I get in touch with the codebase so I understand what's going on and if I don't like something I'll send it back to be fixed

Here are some nice charts about the workflow:

One Project, from idea to landing:

```mermaid
flowchart TD
  classDef human fill:#f6d365,stroke:#8a6d00,color:#000
  classDef session fill:#e9ecef,stroke:#6c757d,color:#000
  classDef officer fill:#cfe2ff,stroke:#2c5aa0,color:#000
  classDef subcaptain fill:#d4edda,stroke:#2e7d32,color:#000
  classDef reviewer fill:#f8d7da,stroke:#a71d2a,color:#000

  H0([user: an idea]):::human --> CT[co-thinker]:::session
  CT -->|ripe| TP([user: to-project, Project in Backlog]):::human
  TP --> AD[map holder: the captain on the governing Wayfinding ticket]:::officer
  AD -->|Project Planning| PP[the Wayfinding captain charts with wayfinder: the map, first tickets]:::officer
  PP -->|route charted| H1([user approves, Project Planned]):::human
  H1 --> OP[coordinator opens the feature branch, then dispatches captains and sets merge order]:::officer
  OP <-->|"one captain per pickable AFK ticket: commission · done &lt;key&gt;: merged"| IC[ticket-captain]:::officer
  OP -->|all merged: the coordinator opens the Inquisition ticket| IQ[ticket-captain of the inquisition: rounds from zero until one finds no blocker and no should]:::officer
  IQ --> OP
  OP -->|landing: default branch merged into the feature, gates, a Merge-confidence council| LM[ticket-captain of the landing]:::officer
  LM -->|the coordinator opens the landing walkthrough| WT[Walkthrough Ticket: the user walks the landing candidate, with its ticket captain]:::officer
  WT -->|not accepted: findings become tickets, a fix captain re-cuts, another landing follows| OP
  WT -->|accepted| MR{Who merges into the default branch?}
  MR -->|one-way or reserved| UM([user merges]):::human
  MR -->|otherwise| OM[writer's officer merges the two-way PR on the coordinator's turn]:::officer
  UM --> END([done]):::human
  OM --> END
```

One ticket, inside its captain's loop:

```mermaid
flowchart TD
  classDef officer fill:#cfe2ff,stroke:#2c5aa0,color:#000
  classDef subcaptain fill:#d4edda,stroke:#2e7d32,color:#000
  classDef reviewer fill:#f8d7da,stroke:#a71d2a,color:#000

  AD[coordinator]:::officer <-->|"commission, then done &lt;key&gt;: merged"| IC[ticket-captain: claims, cuts parts that carry its Type, posts every SHA]:::officer
  IC <-->|"1 the change"| CW
  IC <-->|"2 a Review ticket beside the work, one per round; a FAIL's blockers become Bugs under the ticket judged"| RC
  IC -->|"3 after PASS the user merges one-way or reserved PRs, the officer runs dydo merge for the rest"| MG[Done on green hosted CI on the merge SHA and, for source DYTEST covers, its green receipt on the merge tree]:::officer
  subgraph SUB [the sub-captains]
    CW[1 writer captain<br>builds and proves the contract<br>returns its commit SHA, red proof, gates]:::subcaptain
    RC{{2 reviewer: code or docs<br>returns review block}}:::reviewer
  end
```

and here's the Linear setup dydo and the agents expect: [Linear Workspace Standard](https://github.com/BalazsOrg/dydo/blob/master/dydo/reference/linear-workspace-standard.md)

## Installation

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

Claude Code must be 2.1.281 or later to read `AGENTS.md`, the one entry file dydo writes.

## Quick start

Run from the project root:

```bash
dydo init codex       # or: dydo init claude / dydo init all / dydo init none
dydo check            # validate the documentation tree
dydo fix              # repair supported documentation issues
```

Every mode writes `dydo.json` and creates the `dydo/` documentation tree. If you already have
`AGENTS.md`, init leaves it alone. Make sure it links to `dydo/index.md`. Otherwise init writes
that entry file for Claude Code and Codex. Live work, FutureFeatures included, stays in Linear.

`claude`, `codex` and `all` wire the selected hosts and set their agent spawn depth. Commit the
hook files init writes so teammates get them. Everyone using Codex must open or reopen the
project, review the new or changed hooks and trust them before the guard runs. `none` wires no host.

Fill in `dydo/understand/about.md` and `dydo/understand/architecture.md`, then adapt
`dydo.json` to the project. Use `dydo init <integration> --join`
when wiring another host or machine into an existing project. The full checklist, Linear workspace
and host configuration included, is
[Getting Started](https://github.com/BalazsOrg/dydo/blob/master/dydo/guides/getting-started.md).

## Install the skills

Install skills before the first agent session. `dydo init` leaves this to you. For a fresh install,
run the following from the project root in Bash (Git Bash on Windows). Use a new directory outside
the project for `<clone>` and the release matching `dydo version` for `<tag>`. For updates, use
`update-dydo` to keep your edits.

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

Keep the MIT notices with the adapted skills. The archive leaves out `dydo-principles` and
`verify-dydo` (both specific to this repository), upstream test trees and the separately installed
`statechart`. Keep your own skills' tests.

**Linux x64 or Arm64 and Windows x64.** The CLI installs `statechart` with the receipt it checks
on use. If you already copied that folder without a receipt, move the whole folder outside
`skills/` and keep it for comparison. Leave an unchanged installation in place. If the installer
reports edits, keep the edited folder outside `skills/` before retrying.

```bash
# Linux
dydo statechart install-skill --root "$(pwd -P)" &&
  node setup-skills.mjs
```

```bash
# Windows (Git Bash)
project_root=$(pwd -P) &&
  windows_root=$(cygpath -am "$project_root") &&
  dydo statechart install-skill --root "$windows_root" &&
  node setup-skills.mjs
```

**macOS.** Skip the statechart installer. Run `node setup-skills.mjs` for the ordinary skills.

After setup succeeds, commit `skills/`, `setup-skills.mjs` and `third-party-notices/`. Keep
`skills/engineering/statechart/` and its `.statechart-skill.json` receipt unchanged. Edit the
other skills in place. The script links them into `.claude/skills/` and `.agents/skills/`.

The script always creates both folders, and `dydo init` and every `dydo init <integration> --join`
add both to `.gitignore` in every mode - `/.claude/skills/` for Claude Code and `/.agents/skills/`
for Codex. Each clone runs `node setup-skills.mjs` once. The script is safe to rerun. It checks its whole plan
before creating anything, stops at the first collision it names, and never replaces host
configuration or unrelated skills. OpenCode may read the same two folders; that is untested, and
dydo has no OpenCode init mode.

## Commands

| Command | Description |
|---|---|
| `dydo init <integration>` | Initialize for `claude`, `codex`, `all`, or `none` |
| `dydo init <integration> --join` | Wire another host or machine into an existing project |
| `dydo adopt <version>` | Record the dydo release the project adopted (`dydoVersion` in `dydo.json`) |
| `dydo check [path]` | Validate documentation |
| `dydo fix [path]` | Repair docs only, including with `fix .` at the project root |
| `dydo index [path]` | Refresh an unedited generated index or list links missing from an authored page |
| `dydo graph <file>` | Show document graph connections |
| `dydo graph stats [--top N]` | Rank documents by incoming links |
| `dydo guard` | Evaluate one tool call against the hook rules and nudges (run by the hooks) |
| `dydo guard lift <minutes> [path]` | Open one protected path, or the whole protected tier, for writing until it expires (user only) |
| `dydo validate` | Validate local configuration and nudges |
| `dydo code-check [args]` | Run the project's check runner configured in `dydo.json`, passing the arguments through |
| `dydo test [args]` / `dydo test gate [args]` / `dydo test dashboard [args]` | Run `dytest run`, `dytest gate` or `dytest dashboard` with the same arguments (needs DYTEST `v0.2.0` on PATH: `pipx install --force 'git+https://github.com/BalazsOrg/dytest.git@v0.2.0'`) |
| `dydo mode show` / `dydo mode set <flag> <value>` | List or set this machine's mode flags (`overnight`) |
| `dydo archive clean [<worktree>...] [--all]` | Remove linked worktrees, archiving their uncommitted work first (`--dry-run` previews; formerly `dydo clean`) |
| `dydo pr-ready [path] [--opening] [--body <file>]` | Check a tree is committed and pushed before a PR opens (`--body` also checks the PR body, `--opening` one whose review is pending) |
| `dydo map [--no-browser]` | Serve a read-only map of a Linear Project on localhost (needs `LINEAR_API_KEY`) |
| `dydo survey <project>` | Print what is free to pick up in a Linear Project (needs `LINEAR_API_KEY`) |
| `dydo survey board <project>` | Print a Linear Project's open work, its findings and what waits on you |
| `dydo usage [--json]` | Show which provider has quota left now, read through a local CLIProxyAPI |
| `dydo completions <shell>` | Print a completion script for `bash`, `zsh`, or `powershell` |
| `dydo version` | Print the version |
| `dydo help` | Print the command summary |

Options, examples and exit codes are in the
[command reference](https://github.com/BalazsOrg/dydo/blob/master/dydo/reference/dydo-commands.md).

## License

MIT - see LICENSE.

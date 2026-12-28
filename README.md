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
It is built to be customizable, but only to a degree. If you still want to give it a try as is point your agent to [Getting Started](https://github.com/bodnarbalazs/dydo/blob/master/dydo/guides/getting-started.md) and follow their instructions.

## Axioms
Everything in Dydo follows from seven axioms, and every change is judged against them ([the full page](https://github.com/bodnarbalazs/dydo/blob/master/dydo/law/dydo/axioms.md)):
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
  TP --> AD[map holder: the coordinator, with a captain on a Wayfinding ticket]:::officer
  AD -->|Project Planning| PP[the Wayfinding captain charts with wayfinder: the map, first tickets]:::officer
  PP -->|route charted| H1([user approves, Project Planned]):::human
  H1 --> OP[map holder commissions first captain to open feature; wires merge order]:::officer
  OP <-->|"one captain per pickable AFK ticket: commission · done &lt;key&gt;: merged"| IC[ticket-captain]:::officer
  OP -->|all merged: the coordinator opens the Inquisition ticket| IQ[ticket-captain of the inquisition: rounds from zero until one finds no blocker and no should]:::officer
  IQ --> OP
  OP -->|landing: main merged into the feature, gates, a Merge-confidence council| LM[ticket-captain of the landing]:::officer
  LM -->|the coordinator opens the landing walkthrough| WT[Walkthrough Ticket: the user walks the landing candidate, with its ticket captain]:::officer
  WT -->|not accepted: findings become tickets, a fix captain re-cuts, another landing follows| OP
  WT -->|accepted| MR[the landing captain merges into main: AFK when two-way, on the user's click when one-way]:::officer
  MR --> END([done]):::human
```

One ticket, inside its captain's loop:

```mermaid
flowchart TD
  classDef officer fill:#cfe2ff,stroke:#2c5aa0,color:#000
  classDef subcaptain fill:#d4edda,stroke:#2e7d32,color:#000
  classDef reviewer fill:#f8d7da,stroke:#a71d2a,color:#000

  AD[map holder]:::officer <-->|"commission, then done &lt;key&gt;: merged"| IC[ticket-captain: claims, cuts parts that carry its Type, posts every SHA]:::officer
  IC <-->|"1 the change"| CW
  IC <-->|"2 a Review ticket beside the work, one per round; a FAIL's blockers become Bugs under the ticket judged"| RC
  IC -->|"3 on a PASS the captain runs dydo merge; no ticket and no review for the merge"| MG[Done on green hosted CI on the merge SHA and, for source DYTEST covers, its green receipt on the merge tree]:::officer
  subgraph SUB [the sub-captains]
    CW[1 writer captain<br>builds and proves the contract<br>returns its commit SHA, red proof, gates]:::subcaptain
    RC{{2 reviewer: code or docs<br>returns review block}}:::reviewer
  end
```

here's the whole flow as statecharts, every state and arrow citing the spec: [the dydo statechart](https://github.com/bodnarbalazs/dydo/blob/master/claims/statechart/README.md)
and here's the Linear setup dydo and the agents expect: [Linear Workspace Standard](https://github.com/bodnarbalazs/dydo/blob/master/dydo/reference/linear-workspace-standard.md)

## Installation

```bash
dotnet tool install -g dydo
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

Claude Code must be 2.1.281 or later to read `AGENTS.md`, the one entry file dydo writes.

## Quick start

Run from the project root:

```bash
dydo init codex       # or: dydo init claude / dydo init all / dydo init none
dydo check            # validate the documentation tree
dydo fix              # repair supported documentation issues
```

Every mode writes `dydo.json`, the `dydo/` documentation tree and `AGENTS.md`, the one entry file Claude Code and Codex both read. The `claude`, `codex`
and `all` modes also wire `dydo guard` as a hook for the chosen hosts, set the host's agent spawn
depth, and add the host's skill folder to `.gitignore`. `none`
wires no host. Initialization creates durable Decisions, changelog and pitfalls documentation;
live work, FutureFeatures included, stays in Linear.

Fill in `dydo/understand/about.md` and `dydo/understand/architecture.md`, then adapt
`dydo.json` to the project. Use `dydo init <integration> --join`
when wiring another host or machine into an existing project. The full checklist, Linear workspace
and host configuration included, is
[Getting Started](https://github.com/bodnarbalazs/dydo/blob/master/dydo/guides/getting-started.md).

## Install the skills

The skills do not come with the package, and `dydo init` does not write them. Each skill
is one plain `skills/<category>/<name>/` folder in the [dydo repository](https://github.com/bodnarbalazs/dydo).
Before the first agent session:

1. Copy `skills/`, `setup-skills.mjs` and `third-party-notices/` from the dydo repository into
   the project root, leaving out each skill's test tree. The notices carry the MIT licences of the
   adapted skills and travel with them. Clone the repository outside the project, then run from
   the project root, `<tag>` being the release to install:

   ```bash
   git clone https://github.com/bodnarbalazs/dydo <clone>
   git -C <clone> archive -o dydo-skills.tar <tag> -- skills setup-skills.mjs third-party-notices ":(exclude,glob)skills/**/test/**" ":(exclude,glob)skills/**/tests/**" ":(exclude)skills/engineering/dydo-principles"
   tar -xf <clone>/dydo-skills.tar
   ```

   A skill's test tree is any `test` or `tests` folder inside its `skills/<category>/<name>/`
   folder. dydo keeps the trees of its own skills in its repository and runs them there; a skill
   only the project has keeps its own tests. dydo's own `dydo-principles` skill stays behind too: it is dydo's law, not a project's skill.
2. Commit them. They are the project's own from then on: edit them in place. To update them
   later, load the `update-dydo` skill.
3. Run `node setup-skills.mjs`. It links every skill folder, flat, into `.claude/skills/` and
   `.agents/skills/`.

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
| `dydo fix [path]` | Apply supported documentation repairs |
| `dydo index [path]` | Overwrite `index.md` with a fixed navigation page |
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
[command reference](https://github.com/bodnarbalazs/dydo/blob/master/dydo/reference/dydo-commands.md).

## License

MIT - see LICENSE.

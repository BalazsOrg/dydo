# DynaDocs (dydo)

Own your project's durable knowledge, use Linear for live work, and author shared methods as native
skills for Claude Code and Codex.

dydo is a documentation, skill-authoring, and guardrail framework for AI coding assistants. It keeps
reviewed project knowledge in Git, authors each role as a native skill folder, and applies
project rules through hooks. Linear owns live Projects and tickets; Claude Code and Codex own agent
identity, delegation, scheduling, and worktree isolation.

## What it provides

- A structured knowledge tree for architecture, decisions, guides, plans, audits, and changelog;
  FutureFeatures live in Linear.
- One canonical `skills/<category>/<name>/` tree (`roles/officers/`, `engineering/`, `productivity/`), walked by rule rather than depth and exposed flat through host-native discovery
  paths (no category level) by the dependency-free `setup-skills.mjs`, with no compile step. Both
  live in the dydo repository, not in this package.
- `dydo guard` to apply off-limits paths, dangerous-command checks, and configurable nudges.
- `dydo check`, `dydo fix`, `dydo index`, and `dydo graph` to maintain the documentation graph.

dydo does not create, update, poll, cache, or mirror Linear objects. Put current work in Linear and keep
only durable knowledge and reviewed proof in Git.

## Installation

dydo is not published to npm after 3.5.1. Install it from NuGet.

```bash
dotnet tool install -g dydo
```

Read [what your machine needs](https://github.com/bodnarbalazs/dydo#installation) first: on some, dydo runs on
your .NET. It needs a .NET 10 runtime to start, and 10.0.16 or a later 10.x for the commands that use the network.

## Quick start

Run from a project root:

```bash
dydo init codex       # or: claude, all, none
dydo check            # validate documentation
dydo fix              # repair supported documentation problems
```

Fill in `dydo/understand/about.md` and `dydo/understand/architecture.md`, then adapt
`dydo.json`. Use `dydo init <integration> --join` when wiring
another runtime or machine into an existing project.

## Skills

The skills do not come with this package, and `dydo init` does not write them. Before the first
agent session, copy `skills/`, `setup-skills.mjs` and `third-party-notices/` (the MIT notices of
the adapted skills travel with them) from the
[dydo repository](https://github.com/bodnarbalazs/dydo) into the project root, leaving out each
skill's test tree: any `test` or `tests` folder inside a `skills/<category>/<name>/` folder, which
dydo keeps and runs in its repository. With the repository cloned outside the project, run from the
project root, `<tag>` being the release to install:

```bash
git clone https://github.com/bodnarbalazs/dydo <clone>
git -C <clone> archive -o dydo-skills.tar <tag> -- skills setup-skills.mjs third-party-notices ":(exclude,glob)skills/**/test/**" ":(exclude,glob)skills/**/tests/**" ":(exclude)skills/engineering/dydo-principles"
tar -xf <clone>/dydo-skills.tar
```

A skill only the project has keeps its own tests. dydo's own `dydo-principles` skill stays behind too: it is dydo's law, not a project's skill. Commit the files, and run
`node setup-skills.mjs`. The script always creates both `.claude/skills/` and `.agents/skills/`, and
`dydo init` and every `--join` add both to `.gitignore` in every mode. Edit the
canonical `skills/<category>/<name>/` folder directly; there is no compile step or automatic
reconciliation. OpenCode may read the same two folders; that is untested, and dydo has no OpenCode
init mode.

## Commands

| Command | Purpose |
|---|---|
| `dydo init <integration>` | Scaffold or join a project. |
| `dydo adopt <version>` | Record the dydo release the project adopted. |
| `dydo check`, `dydo fix`, `dydo index`, `dydo graph` | Maintain the documentation tree. |
| `dydo guard` | Evaluate hook rules and nudges. |
| `dydo validate` | Validate local configuration and nudges. |
| `dydo code-check` | Run the project's check runner configured in `dydo.json`. |
| `dydo test` | Run `dytest run`, `dytest gate` or `dytest dashboard` (needs DYTEST `v0.2.0` on PATH). |
| `dydo mode` | List or set this machine's mode flags. |
| `dydo archive clean` | Remove linked worktrees, archiving their uncommitted work first. |
| `dydo pr-ready` | Check a tree is committed and pushed before a PR opens. |
| `dydo map` | Serve a read-only map of a Linear Project on localhost. |
| `dydo survey` | Print what is free to pick up in a Linear Project, or with `board` its open work. |
| `dydo usage` | Show which provider has quota left now, read through a local CLIProxyAPI. |
| `dydo completions`, `version`, `help` | Shell and utility commands. |

See the full [command reference](https://github.com/bodnarbalazs/dydo/blob/master/dydo/reference/dydo-commands.md).

## License

MIT - see LICENSE.

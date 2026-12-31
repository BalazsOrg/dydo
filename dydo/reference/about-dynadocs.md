---
area: reference
type: reference
explains:
  - Program.cs
  - Commands/CliParsing.cs
  - Commands/DydoRootCommand.cs
  - Commands/Check*.cs
  - Commands/Fix*.cs
  - Commands/Index*.cs
  - Commands/Graph*.cs
  - Services/Doc*.cs
  - Services/MarkdownParser*.cs
  - Services/Frontmatter*.cs
  - Utils/FrontmatterParser.cs
  - Services/AnchorExtractor*.cs
  - Services/LinkExtractor*.cs
  - Services/LinkResolver*.cs
  - Utils/PathUtils*.cs
  - Utils/PathContainment.cs
  - Models/DocFile.cs
  - Models/Frontmatter.cs
  - Models/Link*.cs
  - Models/Validation*.cs
  - Models/Violation*.cs
  - Services/IndexGenerator*.cs
  - Services/Explains*.cs
  - Rules/**
  - Commands/InitCommand*.cs
  - Commands/ReleasedEntryPoints.cs
  - Commands/StatechartCommand.cs
  - Services/Statechart/StatechartSkill.cs
  - Services/Statechart/StatechartRequest.cs
  - Services/Statechart/StatechartAssets.cs
  - Services/Statechart/StatechartInventory.cs
  - Services/Statechart/StatechartLifetime.cs
  - Services/Statechart/PosixStatechartLifetime.cs
  - Services/Statechart/PosixStatechartFiles.cs
  - Services/Statechart/StatechartFlow.cs
  - Services/Statechart/StatechartDownloads.cs
  - Resources/Statechart/dependency-lock.json
  - npm/lib/platform.js
  - Services/FolderScaffolder*.cs
  - Services/ScaffoldTree*.cs
  - Services/ClaudeGuardWiring.cs
  - Commands/GuardCommand*.cs
  - Services/OffLimitsService*.cs
  - Services/GuardLift*.cs
  - Services/Bash*.cs
  - Services/BashAnalysis/*.cs
  - Services/ShellReader*.cs
  - Services/ShellDialect.cs
  - Services/ShellScript.cs
  - Services/CommandPosition*.cs
  - Services/DydoInvocationScanner*.cs
  - Services/PrCallScanner*.cs
  - Services/FileOperation*.cs
  - Utils/GlobMatcher.cs
  - Models/HookInput*.cs
  - Models/ToolInputData.cs
  - Models/WriteTarget*.cs
  - Commands/ValidateCommand*.cs
  - Services/ValidationService*.cs
  - Services/Config*.cs
  - Utils/ConfigFileLocator.cs
  - Models/DydoConfig.cs
  - Models/StructureConfig.cs
  - Models/NudgeConfig.cs
  - Models/TestingConfig.cs
  - Commands/MapCommand*.cs
  - Commands/SurveyCommand*.cs
  - Services/Map/**/Linear*.cs
  - Services/Map/**/Map*.cs
  - Services/Map/Contract/**
  - Services/Survey/**
  - DynaDocs.csproj
  - npm/package.json
  - setup-skills.mjs
---

# DynaDocs (dydo)

Own your project's knowledge, use Linear for live work, and let native coding agents execute.

DynaDocs is a documentation, skill-authoring, and guardrail framework for AI coding systems. It keeps
durable project knowledge explicit and versioned, authors shared methods as native skills for
Claude Code and Codex, and enforces project rules through hooks.
Linear owns the live Initiative/Project/ticket graph; the coding platform owns sessions, worktrees,
delegation, and scheduling.

This project is an opinionated personal harness, not a compatibility-first product. It evolves with the
needs of the projects using it and deliberately removes machinery that native runtimes or dedicated
work-management tools now do better.

## The Project That Remembers

Decisions, architecture, guides, audits, assimilation briefs, and changelog live
as Markdown in Git. They are human-readable, reviewable, linkable at an exact commit, and written for AI
consumption as much as for people.

Linear holds volatile work state: Initiatives, Projects, tickets, optional Milestones and Cycles, status,
priority, assignee, dependencies, current updates, and review state. dydo does not copy that graph into
Markdown. Linear links to durable repository artifacts; knowledge discovered during execution flows
back into the appropriate Decision, guide, plan, audit, or assimilation brief.

FutureFeatures are distinct unscheduled strategic possibilities in Linear. They stay in `FutureFeature`
until the user promotes or cancels them; durable knowledge they uncover flows into dydo. The
[Linear Workspace Standard](./linear-workspace-standard.md) defines the promotion paths.

## Stop Doing Agent Work Yourself

The user should spend attention on intent and value choices. Agents implement, test, document,
review, coordinate, and audit from independently reviewable contracts.

- Officers hold one thing and never switch: the ticket-captain, the default officer, holds a ticket,
  the coordinator a Project and the chief-of-staff the board (H1, H4). They keep Linear current.
- The coordinator decides mechanically only; every judgement goes to a fresh agent's ticket (H5).
- A Project's map holder is the captain on its governing Wayfinding ticket, which charts it
  with `wayfinder` (DYD-1621 f3449013, DYD-1663).
- Every agent dispatched onto a ticket is its ticket captain, doing the work by its Change,
  Verdict, Findings or Answer resource and the `implement`, `review` or `research` skill; lookups go to native helpers, which hold no ticket.
- Every other skill, `co-thinker` among them, is a plain skill any session loads when the work needs
  it.
- A fresh agent independently reviews each implementation ticket before the user harmonizes it.
- The [Working-Tree Standard](../guides/working-tree-standard.md) governs Project integration,
  an Inquisition's audit, proof and record branches, and landing.

Branches, worktrees, sessions, subagents, commits, PRs, and reviewer attempts are execution evidence
linked to a ticket. They are not additional work types.

## What dydo Provides

### 1. Durable, AI-friendly knowledge

A structured tree (`understand/`, `guides/`, `reference/`, and durable `project/` knowledge) with
validation, auto-fixing, indexes, and graph tooling. This is the context that compounds across sessions.

### 2. One skill, native on each host

A skill is one plain `skills/<category>/<name>/` folder in the cross-vendor format, sorted by kind:
the roles under `roles/officers/`, every other skill under `engineering/` or
`productivity/`. `node setup-skills.mjs` walks the tree by rule (a folder holding `SKILL.md` is a
skill, any other folder a category) and
exposes it flat (no category level) through Claude Code and Codex discovery roots. OpenCode may read
those roots too; that is untested, and dydo has no OpenCode init mode. There is no compile step or
generated agent definition. The host runtime owns agent identity and orchestration.

`dydo init` leaves skill installation to you. Copy the ordinary skills from the repository.
Install `statechart` separately on supported Windows and Linux systems. On macOS, set up
the ordinary skills directly.

On Windows, use Git Bash for this recipe. PowerShell's `pwd` doesn't support `-P`.

For a fresh copy, run these commands from your project root. Replace `<clone>` with a new
directory outside the project and `<tag>` with the release tag that matches your dydo CLI.
If you already copied the skills, skip this command block to preserve your local edits.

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

Keep `third-party-notices/` with the adapted skills for their MIT notices. The archive excludes
`statechart`, dydo's own `dydo-principles` and `verify-dydo` skills, and any `test` or `tests` folder
inside an upstream skill. Keep the tests of any skill unique to your project.

If you previously copied `skills/engineering/statechart/` without a `.statechart-skill.json`
receipt, move the whole folder outside `skills/` and keep it for comparison. Full setup links
every skill it finds but cannot create the receipt. The installer refuses to overwrite a
copy without one.

Run only the setup instructions for your platform from the project root.

**macOS.** Skip `dydo statechart install-skill`. It can write the receipt before it fails
to link the skill. If a failed attempt created `skills/engineering/statechart/`, move that
whole folder outside `skills/` and keep it, even if it has a receipt. Leave an existing
project installation intact. Setup can link it, but `dydo statechart` cannot check models
on macOS.

After moving a copied or stranded `statechart`, check `skills/engineering/` before running
setup. If it still contains other skills, even in nested categories, leave it in place.
Otherwise, move the entire `engineering/` folder, including its README and any local files,
to a separate unused location outside `skills/`. Setup stops at a category with no
subdirectories, even if it contains files.

```bash
node setup-skills.mjs
```

**Windows x64, Linux x64 and Linux Arm64.** The CLI installs its bundled `statechart` skill
and writes the receipt. When you use the skill to check a model, dydo verifies the receipt
and the installed files.

- Leave an unchanged installation in place. The CLI verifies the current version or updates
  an older one whose files still match its receipt.
- If dydo reports local edits, it leaves them untouched. Move the whole folder outside
  `skills/` and keep it for comparison before trying again.

From the project root, pass its absolute path to the dydo CLI that matches the copied release.
The installer links only `statechart` for both hosts. Once it succeeds, run setup for all skills.

**Windows x64 (Git Bash).** `pwd -P` gives the physical path. For example, `cygpath -am`
converts `/c/Work/My Project` to the drive-qualified path `C:/Work/My Project`. The quotes
keep the whole path together as one argument to `--root`.

```bash
project_root=$(pwd -P) &&
  windows_root=$(cygpath -am "$project_root") &&
  dydo statechart install-skill --root "$windows_root" &&
  node setup-skills.mjs
```

**Linux x64 and Linux Arm64.**

```bash
dydo statechart install-skill --root "$(pwd -P)" &&
  node setup-skills.mjs
```

**After setup succeeds**, commit `skills/`, `setup-skills.mjs` and `third-party-notices/`.
If `statechart` is installed, include its receipt and keep its files unchanged. Editing them
breaks verification.

The setup script creates both `.claude/skills/` and `.agents/skills/`. `dydo init` and every
`dydo init <integration> --join` add both to `.gitignore` in every mode.

### 3. Enforced project rules

`dydo guard` checks every tool call its hook matcher names, native subagents' calls included.
Off-limits paths and dangerous commands hard-block; project nudges add configurable notices,
warnings, and blocks.

### 4. An opinionated scaffold

`dydo init claude`, `dydo init codex`, or `dydo init all` creates the knowledge tree, guard wiring,
and runtime entry files; `dydo init none` creates the tree and `AGENTS.md` without guard wiring. It
does not create a second live work graph; use Linear for work
management, including FutureFeatures.

## How Work Runs

1. **Shape intent** - record durable decisions and create the appropriately sized Linear ticket or Project.
2. **Write the contract** - an atomic ticket may be its own contract; shared multi-ticket behavior
   has one current feature-spec anchor linked from its tickets.
3. **Execute tickets** - native agents work in isolated branches/worktrees and attach governing commits,
   tests, reviews, and delivery evidence to the ticket.
4. **Run the inquisition** - only the first round's root Review needs user confirmation.
   The user moves it from `Backlog` to `Todo`. Each round starts from zero with a fresh feature
   map. Reviewers read each slice, then test and drive changed behaviour. The root reviewer
   files Bugs. Landing requires a round that finds no blocker and no should.
5. **Inspect and land** - the landing candidate, the feature branch with the default branch merged in, gets its
   merge review, then the user walks it in the last Milestone's Walkthrough; each earlier Milestone
   had its own. The landing waits for the user's acceptance. After a PASS on any target,
   only the user merges one-way or reserved PRs. The writer's officer merges the rest.
   An empty landing Walkthrough closes the Project once it lands. Findings reopen the lap in the same Project.

No dydo command writes, polls, provisions, or mirrors Linear. Two commands read it, on demand and
with the user's `LINEAR_API_KEY`: `dydo map`, a view of one Project that keeps one disposable saved
map per opened Project for comparison on revisit, and `dydo survey`, a plain-text view of one
Project's open work that keeps nothing. Agents use
Linear's official MCP, UI, API, and integrations for live work.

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

## Quick Start

```bash
dydo init codex       # or: dydo init claude / dydo init all / dydo init none
dydo check            # validate the documentation tree
dydo fix              # repair supported documentation issues
```

Fill in `dydo/understand/about.md` and `dydo/understand/architecture.md`, then adapt
`dydo.json` to the project. Use `--join` when wiring another
runtime or machine into an existing project. Install the skills as described above before the first
agent session: the `AGENTS.md` entry point sends a thinking session to `co-thinker`.

## Customize

- **Nudges** - project regex rules and messages in `dydo.json`, matched against shell command
  lines or, with `"match": "new-file"`, against the paths of files a write tool is about to create
- **Skills** - Edit ordinary project skills in place under `skills/<category>/<name>/`.
  `setup-skills.mjs` links them by name on both hosts without merging upstream changes.

Leave the installed `skills/engineering/statechart/` folder unchanged. Its files must match
the release identified by the `.statechart-skill.json` receipt. If you edited them, follow the
recovery steps above to keep your changes for comparison.

## Folder Structure

```
project/
|-- dydo.json                    # Integrations, scan exclusions, nudges, testing
|-- AGENTS.md                    # Entry point for Claude Code and Codex
|-- setup-skills.mjs             # Copied from the dydo repository; creates the host projections
|-- skills/                      # Copied from the dydo repository; roles/officers/, engineering/, productivity/
|-- third-party-notices/          # Copied from the dydo repository; MIT notices of the adapted skills
|-- .claude/skills/              # Per-skill Claude projections; ignored by init in every mode
|-- .agents/skills/              # Per-skill Codex projections; ignored by init in every mode
`-- dydo/
    |-- index.md                 # Knowledge map
    |-- understand/              # Domain concepts and architecture
    |-- guides/                  # How-to guidance
    |-- reference/               # Exact commands and specifications
    |-- project/                 # Durable knowledge and delivery proof
    |-- _system/                 # types.json and local runtime state
    `-- _assets/
```

## Command Reference

See [dydo Commands Reference](./dydo-commands.md) for the surviving documentation, guard,
validation, testing, and utility commands.

## License

MIT - see LICENSE.

## Related

- [dydo Glossary](./dydo-glossary.md) - Locked work and knowledge vocabulary
- [dydo Commands Reference](./dydo-commands.md) - Local CLI surface

---
area: reference
type: reference
explains: ["Models/*Config*.cs", "Services/Config*.cs", "Services/ClaudeGuardWiring.cs", "Commands/InitCommand*.cs", "Services/DocScanner.cs"]
---

# Configuration Reference

Complete reference for the active `dydo.json` configuration, runtime hooks, documentation scanning,
and customization. The configuration has no Linear client or schema: live work is managed
through Linear's official surfaces.

## dydo.json

`dydo.json` lives at the project root and is created by `dydo init`.

A `dydo.json` is UTF-8, with or without a byte-order mark, or UTF-16 or UTF-32 marked by one. It is
malformed when it exists but its bytes are not valid in that encoding or do not parse, when its fields have
the wrong types, when it holds an explicit `null` where a field has a value (`structure`,
`structure.root`, `nudges`, a nudge, a `scanExclude` entry), or when its `structure.root` cannot
name a folder (a character no path or file name can hold, a part longer than a file name can be:
255 bytes, or 255 UTF-16 units on Windows, or a path that runs through a file). A malformed `dydo.json` is an error, never an absent file or a default: the
guard refuses every call until it is fixed, with
`BLOCKED: dydo guard could not initialize (dydo.json …)`; `dydo check`, `fix`, `index` and `graph`
stop with an error naming `dydo.json`, and `dydo validate` reports it as an error; and `dydo pr-ready`, like the guard's check on a PR call,
reports the tree not ready. A `dydo.json` that cannot be opened reads the same way.

`dydo check`, `fix`, `graph`, `index` without a path and `dydo pr-ready`'s `explains:` warnings do not
take the `dydo.json` of an enclosing project into a nested repository: without its own, that
repository has its own `docs/`, or no docs folder. These are not nested repositories and belong to the
project above them: an ordinary folder, a submodule, a linked worktree of the enclosing repository,
a folder whose `.git` git cannot read, and the project's docs folder kept as a repository. Where the
`dydo.json` above cannot be read, a repository with an `index.md` at its top counts as that docs
folder. `--root` names the project at or above the directory given, across repositories.

`dydo token-limit` and the token-limit gate of `dydo pr-ready` read the nearest `dydo.json` above,
across repositories, for the limit and the ignore file. One that cannot be read and lies outside the
repository they work in, as a superproject's does for a submodule, does not stop either command: it is
named in a warning, the limit is taken as if it were not there, and `pr-ready`'s `explains:` warnings
are skipped if they needed it. Inside the repository, it is an error. The guard and the other commands also read the nearest `dydo.json` above.

An empty `structure.root` is not malformed: it means the default root, `dydo`, everywhere. Nor is
a well-formed root whose folder does not exist, though `dydo check` reports that folder. A root whose folder holds no `files-off-limits.md`
gives no project off-limits patterns.

### Active schema

```json
{
  "version": 1,
  "dydoVersion": "3.5.0",
  "structure": {
    "root": "dydo"
  },
  "integrations": {
    "claude": true,
    "codex": true
  },
  "scanExclude": [
    "_system/.local/",
    "agents/"
  ],
  "nudges": [],
  "testing": {
    "runner": ["python", "scripts/code_check.py"]
  },
  "clean": {
    "archiveSizeCapMb": 1024
  },
  "archive": {
    "reserveBytes": 5368709120,
    "reservePercent": 10
  }
}
```

### Fields

| Field | Type | Purpose |
|---|---|---|
| `version` | integer | Configuration schema version. |
| `dydoVersion` | string | The dydo release whose skills and documents the project last adopted. A fresh `dydo init` writes it, `--join` leaves it alone, and `dydo adopt <version>` sets it after an update (the `update-dydo` skill runs it). |
| `structure.root` | string | Documentation root; defaults to `dydo`. |
| `integrations.claude` | boolean | Whether Claude Code integration is wired. |
| `integrations.codex` | boolean | Whether Codex integration is wired. |
| `scanExclude` | string[] | Paths excluded from documentation scanning. |
| `nudges` | object[] | Project guard rules. |
| `guardPaths` | string[] | Files, folders and globs, from the project root, that guard the default branch. A PR that changes one, or any `dydo.json`, is one-way, and `dydo merge` leaves it to the user. Without the field, `dydo merge` merges nothing into the default branch. See [Merging into the Default Branch](./dydo-merge-into-master.md#the-list). |
| `testing.runner` | nonempty string[] | Executable followed by fixed arguments for `dydo code-check`. The executable is the first item; later empty arguments are preserved. |
| `tokenLimit.tokens` | positive integer | Most tokens (bytes ÷ 4) a file a change adds or changes may hold, for the `dydo pr-ready` gate and the guard's edit-time nudge ([DR 069](../project/decisions/069-file-token-limit.md)). Defaults to 5000. |
| `tokenLimit.ignoreFile` | string | Path, from the project root, of the limit's ignore file. Defaults to `token-limit.ignore`. See [dydo pr-ready](./dydo-commands-pr-ready.md#dydo-pr-ready). |
| `clean.archiveSizeCapMb` | positive integer | Size cap, in megabytes, of the archive's uncommitted-work entries: a worktree whose work would pass it is not cleaned. No entry is removed for its size. Defaults to 1024. |
| `survey.shouldDays` | positive integer | Days an open should may stand under a Done parent before `dydo survey board` lists it as `old-should`. Defaults to 7. |
| `archive.reserveBytes` | nonnegative integer | Minimum remaining bytes after the safe-delete archive and independent proof scratch; defaults to 5368709120 (5 GiB). |
| `archive.reservePercent` | finite number, 0–100 | Minimum remaining percentage of the allocation volume; defaults to 10. The larger byte/percentage reserve wins. |

Older 2.x configuration may still contain repository work-path, `skills` or `frameworkHashes`
fields. The 3.x runtime ignores those unknown properties safely. A fresh initialization emits
`structure.root` and no retired fields. A role is a plain skill folder, not a configuration entry.

`testing` is optional. When present, it must be an object containing a nonempty `runner` array of
strings, whose first item is a nonblank executable. For a bare name such as `python`, dydo searches
only absolute directories on `PATH`. It skips relative entries such as `.venv/bin`. Activate the
virtual environment to put its absolute directory first, or give the executable's path explicitly,
such as `./.venv/bin/python` or `./run.sh`. The launcher starts that executable directly from
the directory containing the nearest `dydo.json`, appends the caller's arguments without shell parsing,
and inherits the terminal streams.

`archive` is optional. The nearest existing `dydo.json` supplies these settings; the command never
rewrites it to insert defaults. Invalid values refuse before allocation. Archive deletion checks space
before fetch, immediately after fetch, and before archive/proof writes. Output prints archive bytes,
independent-proof scratch bytes, available/total bytes, both settings and the computed reserve.
Dry-run never fetches; missing remote objects make its estimate a lower bound. Remote transfer size
is not promised before transfer. Space checks cannot reserve space against unrelated writers.

`clean` is optional. Every `dydo archive` subcommand that removes something reads `clean.archiveSizeCapMb` from the nearest `dydo.json` and refuses to
run, exit `2`, when it is not a positive whole number; without the field the cap is 1024 MB. It covers only the
uncommitted-work entries of [dydo archive clean](./dydo-commands-archive-clean.md#dydo-archive-clean). Once they are full, a worktree with uncommitted work stays until the setting is raised or entries reach their 90 days.

`survey` is optional. `dydo survey board` reads `survey.shouldDays` from the nearest `dydo.json` and refuses to
run, exit `2`, when it is not a positive whole number. See [CLI Commands](./dydo-commands-linear.md#board).

## Work-management boundary

There is no Linear token, object schema, cache path, poll interval, webhook, or synchronization field in
the active configuration. Linear owns Initiatives, Projects, tickets, FutureFeatures, optional Milestones and Cycles,
along with live workflow state. Git owns Decisions, guides, audits, assimilation
briefs, and changelog.

## Hook configuration

Commit the guard hooks that `dydo init` and `--join` wire for your hosts. Claude Code uses
`.claude/settings.json` and Codex uses `.codex/hooks.json`
([DR 056](../project/decisions/056-claude-guard-in-committed-settings.md)). If Git ignores one,
new clones miss that hook. Each Codex user must open or reopen the project, review the new
or changed hooks and trust them before the guard runs.
Claude Code's gitignored `.claude/settings.local.json` gets narrow Bash and PowerShell entries
for `dydo archive clean`, its old name `dydo clean`, and `dydo merge`. For example, setup writes
`Bash(dydo archive clean:*)` and `PowerShell(dydo archive clean:*)`. Keep that file separate
from the committed settings. Codex's `.codex/rules/dydo.rules` covers the same commands with
prefix rules for `archive`, `clean` and `merge`. Keep project rules in a separate file such as
`.codex/rules/project.rules` because init and join rewrite `dydo.rules`. Both hosts
must reach the same allow or block outcome. The parity gate, both hosts in bash on Linux, passed in the
dydo repository on 2026-11-05 (DYD-426); writing allow rules or shipping guard blocks does not establish
parity. The merge-route hard blocks shipped in DYD-425; see [Guard System](./../understand/guard-system-enforcement.md#also-enforced)
for the blocked routes and accepted residuals
([DR 061](../project/decisions/061-agents-merge-only-into-feature-branches.md)).

The `PreToolUse` hook sends matched tool calls to `dydo guard`. Exit `0` with empty stdout allows
the action; exit `0` with one `permissionDecision: "deny"` object on stdout blocks it, a contract
that survives Codex running hooks through PowerShell (see [Guard System](../understand/guard-system.md)). Codex includes `apply_patch` in its matcher because file edits use that tool.

## Model and effort at dispatch

`dydo.json` carries no model and no effort, and a skill binds neither. The delegating coordinator or
Ticket Captain chooses the model - and the effort where the host exposes one - for each task it hands
out. There is no generated agent file carrying a default.

| Host | What the caller sets | Left to the session |
|---|---|---|
| Claude Code | the model on each Agent call | effort from the session |
| Codex | model and supported reasoning effort on each spawn | - |

A role reached as a skill inherits the session's model and effort. An explicit spawn value is the
last word over the host's agents defaults.

### Claude Code precedence

From 2.1.251 onward a subagent's model resolves in this order:

1. the per-invocation `model` on the Agent call;
2. the agent file's `model`, where `inherit` means the main conversation model;
3. the `CLAUDE_CODE_SUBAGENT_MODEL` environment override;
4. the parent model.

Earlier versions place the environment override first. Organization policy may substitute another
model for a blocked one, so the model that runs is not always the model that was asked for.

Claude Code exposes no per-Agent-call effort argument: effort belongs to the session (`--effort`)
and to the environment variable that outranks it, and an agent file's own `effort` overrides the
session but not that variable. dydo writes no agent file, so the session's effort stands for every role.

### Codex precedence

A subagent's model and reasoning effort each resolve in this order:

1. the explicit spawn value;
2. the matching agents default in `[agents]`;
3. the parent value.

A custom agent file's `model` or `model_reasoning_effort` then overrides whatever that produced.
An explicit task choice supplies model and supported reasoning effort together: a model chosen
without an effort takes that model's own default, which is rarely the one the task wanted.

### Identity is three separate fields

| Field | Meaning | Where it comes from |
|---|---|---|
| requested model, requested session effort | what the caller asked for | the dispatch argument itself |
| configured model, configured effort | what files and settings declare | the agent file, host configuration |
| effective model, effective effort | what actually ran | host telemetry only |

A prompt, or a child's report of its own identity, never proves an effective value. Where no
trustworthy telemetry exposes one, the honest record is `unproved`: Claude Code's session metadata
attributes an effective model, while neither host's documented machine-readable output promises an
effective effort. A claim that depends on host behaviour names the host versions the native canary
evidence observed.

## Nudges

Each nudge has a regular-expression `pattern`, a `message`, a `severity` (`notice`, `warn`, or
`block`). Notices inform, warnings require a deliberate retry,
and blocks reject the action. Nudges enforce project process; they do not create or update work records.
The pattern is matched case-insensitively, and `$1`, `$2` and so on in the message take the
matching capture groups.

A `warn` on a command is passed by retrying the same command: its pass-through marker names the pattern and the command with whitespace runs collapsed, so a different command matching the same nudge is warned on its own. See [Layer 3: Nudges](./../understand/guard-system-nudges.md#layer-3-nudges).

An optional `match` picks what the pattern is matched against:

| `match` | Pattern is matched against |
|---|---|
| absent or `"command"` | The shell command line of a shell tool call (Bash, PowerShell, Codex's shell tools). |
| `"new-file"` | The path of each file a write tool is about to create. |

A `new-file` nudge reads the target of Claude's Write, Edit, MultiEdit and NotebookEdit
(`file_path` or `notebook_path`) and every `*** Add File:` and `*** Move to:` path in a Codex
`apply_patch`. Each target is resolved against the hook's `cwd` and matched as a path relative to the
project root (the directory holding `dydo.json`), with forward slashes, such as `tools/x.py`. A target
outside the project root never matches. It fires only when the target exists neither as a file nor as
a directory, so edits to existing files pass. When several targets match, the first in call order
fires and fills the message's capture groups. Severities behave as for command nudges; a `warn`
blocks the first write and lets the retried write through, with a pass-through marker separate from
any command nudge of the same pattern. It applies to main sessions and subagents alike, after the
off-limits and protected checks.

```json
{
  "pattern": "^tools/(?!one-off/)",
  "message": "New tools go under tools/one-off/ unless the user asked for a permanent one.",
  "severity": "warn",
  "match": "new-file"
}
```

A file created through a shell command, including an `apply_patch` run inside a shell, is invisible
to `new-file` nudges; only command nudges see that call. The shipped default nudges are all command
nudges and stay in force whatever new-file nudges a project adds. A dydo release older than this
field ignores `match` and would treat the entry as a command nudge, so adopt the release before
adding one. `dydo validate` reports any other `match` value.

## Customization points

- `skills/<category>/<name>/` - the only editable skill folders. Run `node setup-skills.mjs` to create the
  Claude and Codex discovery projections; init gitignores both roots, in every mode. OpenCode is not a supported host: it may read both roots,
  but that is untested and there is no OpenCode init mode.
- `dydo/files-off-limits.md` - the two universal path tiers: **off-limits** patterns, which file tools
  and known shell commands may not open, and `## Protected Patterns`, which they may read but not write or delete
  until the user opens them for a limited time with [dydo guard lift](./dydo-commands-guard.md#dydo-guard-lift).
  Whitelist entries lift off-limits patterns only; [Guard System](../understand/guard-system.md) owns
  how each tier binds.

A role's canonical folder is its source. Edit it in place; there is no compile step and no automatic
reconciliation.

## Documentation exclusion layers

| Layer | Owner | Question |
|---|---|---|
| Scan boundary | `Services/DocScanner.cs` and `scanExclude` | Should the path enter the documentation set? |

These layers answer different questions and are intentionally separate. Use off-limits rules for paths
no agent should open, not scan exclusions. Neither keeps a secret safe
([Path Tiers](../understand/guard-system-paths.md)).

## Related

- [Getting Started](../guides/getting-started.md)
- [CLI Commands](./dydo-commands.md)
- [Scaffold and Customization](../understand/scaffold-and-customization.md)
- [Guard System](../understand/guard-system.md)

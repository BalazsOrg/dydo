---
explains:
  - Commands/GuardCommand*.cs
  - Commands/GuardLiftCommand.cs
  - Services/GuardLift*.cs
area: reference
type: reference
---

# CLI Commands: Guard

[CLI Commands Reference](./dydo-commands.md)

## Guard Command

### dydo guard

Evaluate one tool call against the two path tiers, the dangerous-command rules, and the project's
nudges. Runtime hooks invoke this command automatically; the argument form is for diagnostics.

If a check times out, the call is refused. Submit the same call again for a fresh check.
For one command split over lines, remove the continuation and keep it on one line.
For several writes, submit each command separately and use literal paths. In Bash, join
dependent commands with `&&`. See [restore options and project references](../understand/guard-system-nudges.md)
before dropping a lock or script restriction in response to an install warning.

```bash
# Hook mode
echo '{"session_id":"manual","tool_name":"Edit","tool_input":{"file_path":"src/file.cs"}}' | dydo guard

# Diagnostic mode
dydo guard --action edit --path src/file.cs
dydo guard --command "git status"
```

`--host claude` marks the Claude Code hook `dydo init` writes; it is not a diagnostic argument, so
the call still reads its payload from stdin. The Codex hook carries no marker. An argument starting
with `@`, such as a PowerShell here-string `--command "@'…'@"`, is text and gets a verdict; the guard
never reads it as a response file.

In hook mode (a PreToolUse payload on stdin, no arguments) exit `0` with empty stdout allows the
action, and exit `0` with one `permissionDecision: "deny"` object on stdout blocks it; the reason
carries the `BLOCKED:` text, which still goes to stderr too. See [Guard System](../understand/guard-system.md)
for why a block is not exit `2`. `--post-write` marks the PostToolUse hook `dydo init` writes. As
written there, that call never blocks, and neither does a PostToolUse payload the guard can parse. It then exits `0`
and writes at most one JSON object to stdout. Its `additionalContext` field can carry the
skill-comment nudge, the token-limit nudge, or both
([Guard System: Hook and Integration](../understand/guard-system-hook.md#after-a-write-lands)). In diagnostic mode (the CLI-argument examples above) exit `0`
allows and exit `2` blocks with `BLOCKED:` on stderr. **Off-limits** paths block
a file tool or known shell command that names them, reads too; others pass. **Protected** paths they may read, but not write
until the user opens them with [dydo guard lift](#dydo-guard-lift). Both tiers bind on every caller; [Files Off-Limits](../files-off-limits.md) declares
them, their glob syntax, and the whitelist that lifts off-limits patterns. Nudges are configured in
`dydo.json` - see [DynaDocs](./about-dynadocs.md). A nudge matches shell command lines by default; one
with `"match": "new-file"` matches the project-relative path of a file that Write, Edit, NotebookEdit
or a Codex `apply_patch` is about to create, and never fires for a file that already exists or for a
file a shell command creates.
A plain `gh pr create`, `gh pr new` or `gh pr ready` is blocked while the tree fails the tree checks
of [dydo pr-ready](./dydo-commands-pr-ready.md#dydo-pr-ready).

The merge-route hard blocks apply to every caller, top-level or sub-agent. They refuse raw
`gh pr merge` into any base, `gh api` REST and GraphQL merge calls, and `git push` updates to
`master`, `main` or the branch the local `origin/HEAD` names. They also refuse default-branch
changes through `gh repo edit --default-branch` or a `gh api` PATCH of the repository with a
`default_branch` field. Each refusal directs the caller to [dydo merge](./dydo-commands-delivery.md#dydo-merge) for a reviewed
PR. Only that command may land one on the default branch, under
[its own rules](./dydo-merge-into-master.md), and the guard leaves that judgement to it. These text checks
stop accidents, not rogue agents. They read no other raw API call, so
one that moves a branch or commits a file to it passes.

### dydo guard lift

Open protected files for writing for a limited time
([DR 075 §9](../project/decisions/075-what-dydo-ships-stack-records-lint-packages-and-hooks.md)). Only
the user runs it, from their own terminal: the guard refuses it in every agent tool call, on Claude
and Codex shell tools and in the sub-agent lane, anywhere in a chain, pipe or subshell.

```bash
dydo guard lift 30 dydo.json   # open one path for 30 minutes
dydo guard lift 15             # open the whole protected tier for 15 minutes
```

`<minutes>` is a positive whole number; anything else exits non-zero. The optional path is relative
to the project root or absolute. With a path, the lift opens that one file, as the filesystem tells
files apart: on Linux `dydo.json` does not open `DYDO.JSON`. Without one, it opens the whole
protected tier of the repository. A path may lie outside the tier, such as a lint config: the lift
then opens it for any hook that asks, such as DR 075 §10's lint-config check. While the lift holds,
every write route the protected tier blocks for that path goes through: Edit, Write, NotebookEdit,
Codex `apply_patch`, and shell writes, deletes, moves, copies and permission changes.

A lift changes no tier: off-limits and protected match every path exactly as they do without one.
It only answers, for a path the protected tier already holds, whether a lift opens it. To answer, it
reads the path from where the call runs (Codex's `workdir`, the hook's working directory, git's
`-C`), asks the lift of the repository holding it, and names it from that checkout's root.

A lift never opens off-limits. Naming an off-limits path exits `2`, a whole lift leaves off-limits
closed, and the lift query answers no for a path in a lift record's folder, or for one that, named
from the root of the checkout holding it, is off-limits to the project asking, under that
checkout's `files-off-limits.md`, or in its `dydo/_system`. A worktree nested in the main
checkout's `dydo/_system/.local/worktrees/` is a checkout of its own, so the outer `dydo/_system`
does not hold its files. A lift relaxes no other guard layer: dangerous commands, git safety, merge
routes, nudges and host memory still bind. It holds from the moment the user runs it and expires on
its own; nothing closes it.

Each lift is one JSON line appended to `<git common dir>/dydo/guard-lift.log`, with its path or
`"whole": true`, the lift time and expiry in UTC, and the working directory. The path is named from
the root of the checkout that holds it, so one line names the same file in every worktree; a path
outside the repository is named absolutely. The record sits in the git common dir, so one lift
covers the main checkout and every worktree of the repository. A project outside git keeps its record
in `dydo/_system/.local/guard-lift/` under its root, whatever `structure.root` names, where the
built-in off-limits tier holds it, and no other project reads it: a lift there holds for that project
alone, the one it is run in or the one that holds the absolute path it names. A whole lift there opens
that project's own folder only, told apart as the filesystem tells folders apart. The `dydo` folder of any git dir is off-limits to every
agent, read from where the call runs, on every route the guard reads a path through: file tools,
`apply_patch` and search paths, every file operation the shell analyzer reads (redirects, `tee`,
`cp`, `mv`, `rm`, `chmod`, `ln`, …), and git's path-valued options (`-f`, `--file`, an
`include.path=` after `-c`, and the folders of `-C`, `--git-dir` and `--work-tree`). A shell copy or
link into a git dir itself is refused too, since it can put a forged `dydo` folder there, and so is
a move that names one, whose source the shell analyzer does not tell from its destination. Changing
a git dir's mode, deleting it or copying from it passes. A path the shell analyzer does not read as
a file operation, such as a `git grep` path operand, is not caught, as for every off-limits path.
The command prints the paths it opened, the expiry in local time and UTC, and whether the lift
covers every worktree.

---

## Related

- [CLI Commands Reference](./dydo-commands.md)

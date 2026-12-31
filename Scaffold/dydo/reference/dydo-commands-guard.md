---
area: reference
type: reference
---

# CLI Commands: Guard

[CLI Commands Reference](./dydo-commands.md)

## Guard Command

### dydo guard

Evaluate one tool call against the two path tiers, the dangerous-command rules, and the project's
nudges. Runtime hooks invoke this command automatically; the argument form is for diagnostics.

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
carries the `BLOCKED:` text, which still goes to stderr too. A block is not exit `2` because Codex on
Windows runs hooks through PowerShell, which turns exit `2` into exit `1`, and Codex then lets the tool
run. In diagnostic mode (the CLI-argument examples above) exit `0`
allows and exit `2` blocks with `BLOCKED:` on stderr. **Off-limits** paths block
a file tool or known shell command that names them, reads too; others pass. Agents may read
**protected** paths. Only the user can run `dydo guard lift` from their own terminal to allow
writes to protected files for a limited time.
Both tiers bind on every caller; [Files Off-Limits](../files-off-limits.md) declares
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

---

## Related

- [CLI Commands Reference](./dydo-commands.md)

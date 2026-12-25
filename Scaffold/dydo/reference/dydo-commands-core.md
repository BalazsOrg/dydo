---
area: reference
type: reference
---

# CLI Commands: Setup, Documentation and Guard

[CLI Commands Reference](./dydo-commands.md)

## Setup Commands

### dydo init

Create the project's durable knowledge tree and wire a runtime's guard hook.

```bash
dydo init <integration>              # claude, codex, all, or none
dydo init <integration> --join       # wire this machine, or an added runtime, into an existing project
```

Every mode writes `dydo.json`, scaffolds the `dydo/` folders with their framework documents,
`files-off-limits.md` and `_system/types.json`, writes the `AGENTS.md` entry point (never `CLAUDE.md`), and adds
`dydo/agents/`, `dydo/_system/.local/`, `/.claude/skills/` and `/.agents/skills/` to `.gitignore`. A
documentation or entry-point file that already exists is left as it is. A fresh init records the
running dydo version in `dydo.json` as `dydoVersion`. `none` stops there: no runtime integration.
The runtime modes add, per selected host:

| Host | Files | What they carry |
|---|---|---|
| `claude` | `.claude/settings.json` (committed) | a `PreToolUse` hook running `dydo guard --host claude` on the matched tools, `env.CLAUDE_CODE_MAX_SUBAGENT_SPAWN_DEPTH = "3"` and `"autoMemoryEnabled": false` |
| `claude` | `.claude/settings.local.json` (gitignored) | the allow entries `Bash(dydo:*)`, `PowerShell(dydo:*)`, `Bash(dydo clean:*)`, `PowerShell(dydo clean:*)`, `Bash(dydo merge:*)` and `PowerShell(dydo merge:*)` |
| `claude` | `.gitignore` | `.claude/settings.local.json`, `/.claude/skills/` and `/.agents/skills/` |
| `codex` | `.codex/hooks.json` | a `PreToolUse` hook running `dydo guard` on the matched tools |
| `codex` | `.codex/rules/dydo.rules` | exec-policy `prefix_rule`s allowing `dydo archive`, `dydo clean`, and `dydo merge` under `dydo` or `dydo.exe`, which Codex loads when the project's `.codex/` layer is trusted; dydo rewrites the file on every init and `--join` |
| `codex` | `.codex/config.toml` | `[agents]` with `max_depth = 3` and `max_concurrent_threads_per_session = 16` |
| `codex` | `.gitignore` | `/.claude/skills/` and `/.agents/skills/` |

`all` selects both hosts. Only tool calls the hook's matcher names reach `dydo guard`. The guard
hook is committed for both hosts, so a fresh clone is guarded; `settings.local.json` holds only
this machine's allow list. Init keeps one dydo guard entry where dydo's earlier one stood, removes other dydo guard entries,
a Stop entry running `dydo guard --stop` and any dydo hook in `settings.local.json`, and leaves
hooks it did not write alone. A JSON file init or `adopt` edits keeps its text: unchanged values
keep their bytes, key order and unknown keys, the file keeps its BOM, line endings and trailing
newline, and a file with nothing to change is not written. When
`.claude/settings.json` or `.codex/config.toml` already holds a conflicting value for a key init
manages, init stops with an error before it writes anything. Init and `--join` also append a
`dydo completions` line to the shell profile they detect, when they detect one.

`--join` targets an already-initialized project: a fresh clone, or a second runtime added later. It
writes the selected hosts' rows above, and the entry point when it is missing, without re-scaffolding
or overwriting the tree, and records the integration in `dydo.json`. It leaves `dydoVersion` alone and
never adds it: a teammate's newer CLI has not adopted that release's skills and documents. `dydo adopt`
records it.

Claude Code 2.1.281 or later reads `AGENTS.md` when no `CLAUDE.md` is in the way. With `claude` or
`all`, init and `--join` therefore remove a `CLAUDE.md` that is dydo's own generated copy (equal to
`AGENTS.md` or the template). A `CLAUDE.md` you wrote is kept, with a warning that it hides
`AGENTS.md`; move its content into `AGENTS.md`, or put `@AGENTS.md` at its top. `CLAUDE.local.md` and `.claude/CLAUDE.md` are never removed, and each gets its own warning:
`CLAUDE.local.md` needs `@AGENTS.md` at its top (or Project instructions set to
`claude-md-and-agents-md`); `.claude/CLAUDE.md` needs `@../AGENTS.md` at its top.

A skill is a folder under `skills/<category>/<name>/`. There is no compile step.
`dydo init` leaves skill installation to you. Copy the ordinary skills from the repository.
Install `statechart` separately on supported Windows and Linux systems. On macOS, set up
the ordinary skills directly.

On Windows, use Git Bash for this recipe. PowerShell's `pwd` doesn't support `-P`.

For a fresh copy, run these commands from your project root. Replace `<clone>` with a new
directory outside the project and `<tag>` with the release tag that matches your dydo CLI.
If you already copied the skills, skip this command block to preserve your local edits.

```bash
git clone https://github.com/bodnarbalazs/dydo "<clone>"
git -C "<clone>" archive -o dydo-skills.tar "<tag>" -- skills setup-skills.mjs third-party-notices \
  ":(exclude,glob)skills/**/test/**" ":(exclude,glob)skills/**/tests/**" \
  ":(exclude)skills/engineering/dydo-principles" ":(exclude)skills/engineering/statechart"
tar -xf "<clone>/dydo-skills.tar"
```

Keep `third-party-notices/` with the adapted skills for their MIT notices. The archive excludes
`statechart`, dydo's own `dydo-principles` skill and any `test` or `tests` folder inside an
upstream skill. Keep the tests of any skill unique to your project.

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

The setup script creates both `.claude/skills/` and `.agents/skills/`. Init adds both to
`.gitignore` in every mode, including `none`.

### dydo adopt

Record the dydo release whose skills and documents the project has adopted.

```bash
dydo adopt 3.5.0                     # or v3.5.0; the leading v is dropped
```

Sets `dydoVersion` in `dydo.json`, rewriting the file the way `--join` does. The `update-dydo` skill
runs it once an update is proven. The value is a release like `3.5.0` or `3.5.0-beta.3`. Anything else, a missing
`dydo.json`, or one that does not parse, exits `2` and leaves the file as it was.

---

## Documentation Commands

### dydo check

Validate documentation naming, frontmatter, titles, links, and project-specific rules. It also validates
the off-limits file, legacy FutureFeature shape under `project/future-features/`, uncustomized
foundation docs (warning), and `dydo.json` itself; config errors count toward exit `1`. A doc dydo
cannot parse, such as one nested too deep, is an error, and every other doc is still checked.

```bash
dydo check
dydo check <path>
dydo check --root <dir>          # check the project containing <dir>, not the current one
dydo check --root <dir> <path>   # <path>: absolute or cwd-relative (not root-relative), inside that docs tree
```

For each decision record it checks, `check` looks up the slugs in `applies:` and on both sides of each
`weighed:` entry. It leaves missing fields alone and accepts `new-ground` in `applies:`. The slugs of
`<name>` are declared in three places, which count even when you check a single file:

- the entries of `skills/engineering/<name>-principles/SKILL.md`
- the second-level headings of the document titled `<name> Axioms`
- the table in the document titled `<name> Retired Principles`

An unknown slug is an error only when all three are there, dydo reads every part of them, none
mentions the slug and no `resources/<slug>.md` sits beside the index. Otherwise it is a warning that
says why dydo cannot be sure. In the index, dydo reads `## ` groups that hold nothing but
`- [<slug>](resources/<slug>.md)` entries. A retired slug passes in `applies:` and warns in
`weighed:`. The shipped `dydo Principles` reference confirms a `dydo-` slug but never rules one out.

With `--base <ref>`, compare changes since the merge base with that ref and warn when
declared `explains:` paths changed without their explanatory doc. Warnings name the doc
and paths and do not change the exit code.

Exit `0` means no errors. Exit `1` means validation errors were found. Exit `2` means a tool error,
such as a `<path>` outside the docs tree or a `--root` in no dydo project.

### dydo fix

Apply supported documentation repairs.

```bash
dydo fix
dydo fix <path>
```

Repairs include filename normalization, wikilink conversion, and restoration of required scan
exclusions. A doc dydo cannot parse is listed and left alone. Review the Git diff afterward.

### dydo index

Regenerate documentation indexes from the configured structure.

```bash
dydo index
dydo index <path>
```

### dydo graph

Show incoming and outgoing documentation links for one file.

```bash
dydo graph <file>
dydo graph <file> --incoming
dydo graph <file> --degree 2
dydo graph <file> --root <dir>
```

### dydo graph stats

Show repository-wide documentation graph statistics.

```bash
dydo graph stats
dydo graph stats --top 20
dydo graph stats --root <dir>
```

---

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
every operation, reads included. **Protected** paths are readable by any tool and writable by none,
Bash included. Both tiers bind on every caller; [Files Off-Limits](../files-off-limits.md) declares
them, their glob syntax, and the whitelist that lifts off-limits patterns. Nudges are configured in
`dydo.json` - see [DynaDocs](./about-dynadocs.md). A nudge matches shell command lines by default; one
with `"match": "new-file"` matches the project-relative path of a file that Write, Edit, NotebookEdit
or a Codex `apply_patch` is about to create, and never fires for a file that already exists or for a
file a shell command creates.
A plain `gh pr create`, `gh pr new` or `gh pr ready` is blocked while the tree fails the tree checks
of [dydo pr-ready](./dydo-commands-delivery.md#dydo-pr-ready).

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

---
explains:
  - Commands/InitCommand*.cs
  - Commands/AdoptCommand.cs
  - Commands/Check*.cs
  - Commands/FixCommand.cs
  - Commands/IndexCommand.cs
  - Commands/GraphCommand.cs
  - Commands/StatechartCommand.cs
  - Services/DecisionCitationCheck.cs
  - Services/ExplainsCheck.cs
  - Services/IndexGenerator.cs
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
  - DynaDocs.csproj
  - setup-skills.mjs
area: reference
type: reference
---

# CLI Commands: Setup and Documentation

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
documentation or entry-point file that already exists is left as it is. In an existing `AGENTS.md`,
add a link to `dydo/index.md` if needed. A fresh init records the
running dydo version in `dydo.json` as `dydoVersion`. `none` stops there: no runtime integration.
The runtime modes add, per selected host:

| Host | Files | What they carry |
|---|---|---|
| `claude` | `.claude/settings.json` (committed) | a `PreToolUse` hook running `dydo guard --host claude` on the matched tools, a `PostToolUse` hook running `dydo guard --host claude --post-write` on `Write\|Edit\|MultiEdit` for the skill-comment and token-limit nudges, `env.CLAUDE_CODE_MAX_SUBAGENT_SPAWN_DEPTH = "3"` and `"autoMemoryEnabled": false` |
| `claude` | `.claude/settings.local.json` (gitignored) | the allow entries `Bash(dydo:*)`, `PowerShell(dydo:*)`, `Bash(dydo archive clean:*)`, `PowerShell(dydo archive clean:*)`, `Bash(dydo clean:*)`, `PowerShell(dydo clean:*)`, `Bash(dydo merge:*)` and `PowerShell(dydo merge:*)` |
| `claude` | `.gitignore` | `.claude/settings.local.json`, `/.claude/skills/` and `/.agents/skills/` |
| `codex` | `.codex/hooks.json` | a `PreToolUse` hook running `dydo guard` on the matched tools, and a `PostToolUse` hook running `dydo guard --post-write` on `apply_patch\|Edit\|Write` for the skill-comment and token-limit nudges |
| `codex` | `.codex/rules/dydo.rules` | exec-policy `prefix_rule`s allowing `dydo archive`, `dydo clean`, and `dydo merge` under `dydo` or `dydo.exe`, which Codex loads when the project's `.codex/` layer is trusted; dydo rewrites the file on every init and `--join`, and first copies text it did not write to `dydo.rules.bak` |
| `codex` | `.codex/config.toml` | `[agents]` with `max_depth = 3` and `max_concurrent_threads_per_session = 16`, and `[features]` with `memories = false` |
| `codex` | `.gitignore` | `/.claude/skills/` and `/.agents/skills/` |

`all` selects both hosts. Only tool calls the hook's matcher names reach `dydo guard`. Commit the
hook files for the hosts you use. Init, `--join` and `dydo validate` warn if Git ignores one,
since new clones would miss it. Each Codex user must open or reopen the project and review and
trust the new or changed hooks before the guard runs. The Claude allow list stays local
([DR 056](../project/decisions/056-claude-guard-in-committed-settings.md)).

Init keeps one dydo guard entry where the first stood, including your extra settings such as
`timeout`. It removes duplicate dydo guard entries, a Stop entry running `dydo guard --stop`
and dydo hooks in `settings.local.json`. Other hooks stay. Claude's two settings files must
be separate from each other and from Codex's hooks. If two paths point to one file,
separate them and repeat the same command.

Keep your own Codex rules in a separate file such as `.codex/rules/project.rules`.
Codex's current thread limit takes precedence over the old `max_threads`. Init keeps
either setting at 16 or higher and stops on a lower effective limit. If init cannot edit
a dotted, inline or quoted memory setting, use a plain `[features]` table with an unquoted
`memories` key.

A JSON file init or `adopt` edits keeps its text. Unchanged values keep their bytes, key order and
unknown keys. The file keeps its BOM, line endings and trailing newline. A file with nothing to
change is left alone. A conflicting spawn limit or unreadable host JSON or TOML file stops init
before it writes anything. This includes JSON with comments or trailing commas. Init and `--join`
turn native memory off even if set to `true` for either host. They also add a `dydo completions`
line to the detected shell profile.

Before the first write, init and `--join` recheck `dydo.json`, `.gitignore` and the selected
hosts' settings, hooks and rules. `dydo adopt` rechecks `dydo.json`. If a file changed,
dydo names it and stops with exit code 2. Review the change and run the same command again.
Avoid editing these files during setup. An edit between the last check and a write can still be lost.

`--join` targets an already-initialized project: a fresh clone, or a second runtime added later. It
writes the selected hosts' rows above and a missing entry point linking to the configured docs
root's `index.md`, without re-scaffolding
or overwriting the tree, and records the integration in `dydo.json`. It leaves `dydoVersion` alone and
never adds it: a teammate's newer CLI has not adopted that release's skills and documents. `dydo adopt`
records it.

Claude Code 2.1.281 or later reads `AGENTS.md` when no `CLAUDE.md` is in the way. With `claude` or
`all`, init and `--join` therefore remove a `CLAUDE.md` that is dydo's own generated copy (equal to
`AGENTS.md` or the template), unless `AGENTS.md` is a link, which may lead back to it. A `CLAUDE.md` you wrote is kept, with a warning that it hides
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
and writes the receipt, and verifies both when you use the skill to check a model.

- Leave an unchanged installation in place. The CLI verifies the current version or updates
  an older one whose files still match its receipt.
- If dydo reports local edits, it leaves them untouched. Move the whole folder outside
  `skills/` and keep it for comparison before trying again.

From the project root, pass its absolute path to the dydo CLI that matches the copied release.
The installer links only `statechart` for both hosts. Once it succeeds, run setup for all skills.

**Windows x64 (Git Bash).** `cygpath -am` converts the physical path, such as
`/c/Work/My Project`, to the drive-qualified `C:/Work/My Project`. Keep the quotes.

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
cannot parse, such as one nested too deep, is an error, and every other doc is still checked. The folder
that `structure.root` in `dydo.json` names must be there and have an `index.md`: otherwise `check` reads no doc, whatever path
it was given, says which folder or file is missing and exits `1`. `fix`, `index` and `graph` then stop with exit `2` and change
nothing, and none of them turns to another folder. A missing `index.md` alone is what `dydo index` writes. When no root is named, dydo looks for the project's
`dydo/index.md`, then `docs/index.md`, then a single indexed child of `docs/`. Multiple candidates at that last step
require an explicit `structure.root`. A component folder cannot shadow the project's docs.
With neither a `dydo.json` nor an indexed docs folder, `check` exits `2`. If a configuration names
no root and no docs folder is found, `check` warns that it checked no documents. It still checks the configuration.
`check` skips reference-style Markdown links and `graph` does not count them.
Heading anchors include the words in inline code, emphasis and link labels.
Relative links can point to evidence files such as `run.log` and to Markdown pages elsewhere in the
project, such as a package README. Missing files and missing Markdown headings still fail.
Empty code fences leave the links after them visible. A title needs a nonempty `#` heading outside
examples and comments. A repeated `applies:` or `weighed:` key gets a warning on the duplicate line.
Findings about `files-off-limits.md` name the configured docs folder.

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
If a linked worktree inherits its docs from the parent, the comparison uses the linked worktree's branch.

Exit `0` means no errors, `1` validation errors and `2` a tool error, such as a `<path>` outside
the docs tree or a `--root` in no dydo project.

### dydo fix

Apply supported documentation repairs.

```bash
dydo fix
dydo fix <path>
```

Fix normalizes filenames and converts wikilinks. Before renaming, it looks for incoming links in project Markdown,
including pages outside the docs. It keeps linked names and lists the referring files and lines (exit 1).
At the project root, `dydo fix .` selects all docs. Other project folders containing the docs also select all docs.
A named file outside the docs, an unrelated folder or an excluded path is refused (exit 2). The scanner skips symbolic links.
Fix warns when a project file or folder cannot be checked for incoming links. Review those paths before committing a rename.
Required exclusions apply even when missing from `dydo.json`. Ask the owner to add entries reported by `check` or `fix`.
Fix keeps the initial underscore of navigation pages. If it cannot suggest a valid filename, it leaves
the file for you to rename. A wikilink to a heading becomes a link to its anchor only if that anchor exists.
Fix and index leave undecodable files alone. Make a backup copy and save the page as UTF-8 in place.
Moving an index away can change which folder dydo finds. Repeat the original command from the same
directory with the same arguments. Review the Git diff afterward.

### dydo index

Generate the project's root `index.md`. A supplied path must name that same docs folder.
Index refreshes its own unchanged output and accepts an exact match for the page it would generate.
It keeps authored pages, including edits to generated pages, and exits 2. It suggests only destinations without a working link
and says when none are missing. Unedited pages generated by 3.5 and 3.6 also refresh. Navigation links appear only for pages in the scan.

```bash
dydo index
dydo index <path>
```

### dydo graph

Show incoming and outgoing documentation links for one file. An existing path from the current folder takes precedence over project and docs paths.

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

## Related

- [CLI Commands Reference](./dydo-commands.md)

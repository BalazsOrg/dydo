---
name: update-dydo
description: Update this project's dydo to the latest release, keeping every project tweak, and prove the update took effect.
disable-model-invocation: true
---

# Update dydo

**Before any edits**, record `git status --short -uall` in each checkout you will change. Recheck
before staging or activating. If work is unrelated or uncertain, leave files and index untouched.
In that case, report any interrupted update and its partial edits, then restart in a fresh worktree
at the intended base. Defer other dirty checkouts.

Compare the project, tags and fresh reference install. Follow each release's changelog.
Exclude off-limits paths from comparisons, base searches and merges. List them for the user and continue.

Run in the user's top-level session. Sub-agents cannot run `dydo adopt`. CLI installation
and protected edits need the user.

**Choose the safe way yourself.** By default keep the project's edits, files, folders and
settings. Report and continue. Ask only about step 4 collisions, principle drafts, local rule
destinations, protected edits (including the entry file and `dydo.json`), hook trust,
over-limit files and changes outside the project, such as a shared host profile.
**In Linear,** add missing labels and label groups. Create projects only as Upgrade steps
direct. Report both. Ask before renaming, deleting or moving anything. Leave statuses to the user.

Report to the user even if you stop early. In every report, including step 4's "current" message,
name the comparison release or explain why you couldn't identify it. Use only the evidence you
have so far. For each skill file with upstream changes, project edits or exceptions, give
the path and any exception, including exclusions. List which upstream changes were applied,
which remain outstanding and which project edits were kept in that file. Say which comparisons
remain unknown and why, including where evidence conflicts. Count only known unapplied upstream
changes as outstanding. Limit "current" to files you proved current against that release.

## Steps

1. **Fetch.** Clone https://github.com/BalazsOrg/dydo into a temp directory outside the project.
   Read a file at a tag with `git show <tag>:<path>`.
2. **New and CLI.**
   - New = the latest release tag: `gh release view -R BalazsOrg/dydo --json tagName`. No
     signed-in `gh`: the newest `v*` tag by version in the clone's `git ls-remote --tags origin`,
     skipping pre-releases (a `-` after the version) and peeled `^{}` refs. Read this skill at new:
     when it differs from the text you follow, follow new's from step 1, plus any rule the
     project added.
   - CLI = `dydo version`. Older than new, or `npm ls -g dydo` lists it: follow
     [Update the CLI](resources/cli.md), read at new, and tell the user. From here on `dydo` is the
     updated CLI.
3. **Reference install.** Make an empty temp folder outside the project, with no `dydo.json` in
   any folder above it, and run `cd <temp> && dydo init all` as one command: init installs into
   its working directory and in the project refuses as already initialized; the guard passes a
   dydo command after `cd`. It asks nothing; its files are what the new release writes. It may add
   dydo's shell completion block to the user's shell profile once; tell the user.

   A tag's **sources** are the docs folder and entry-point template its `init` code embeds or
   copies; `git grep` at each tag finds them. The reference shows where each lands.
4. **Bases.** The merge set is every file a tag up to new tells a project to copy in its
   `README.md`, or holds among its sources, paired with the project file where the README or the
   reference puts it, except every upstream skill's **test tree**: the files a tag up to new holds
   in a `test` or `tests` folder inside a `skills/<category>/<name>/` folder. dydo keeps and runs
   those upstream; every other test file under `skills/` is the project's and stays. Leave out
   `skills/engineering/dydo-principles/` and `skills/engineering/verify-dydo/`, which belong
   to dydo's own repository. Keep and list any project copies. Exclude these and all of
   `skills/engineering/statechart/` from the merge, test cleanup and mode or blob comparisons.
   Only the matching CLI updates statechart and its receipt in step 7.

   Each file's base is the upstream text it derives from: match each revision in
   its project history (`git log --follow`), line endings normalised, against that upstream file
   at each tag, moves followed, templates rendered as `init` does. An exact match proves its tag;
   similarity is not ancestry. A revision no tag holds may still be upstream's: match it against every
   commit of the clone that touched the file or its source (`git log --all -- <path>`). A match
   proves that commit as the base, and the page is dydo's, not the project's own.

   A **recorded update** to tag T is the commit setting `dydoVersion` to T, the commits its record
   names with it, and that record (commit messages, PR).

   Check the project history before using any of the three proofs below. If the project's own
   tailored skill or doc occupied the path before upstream first shipped the file, a recorded
   update can establish the file's first base only if the record shows how the user chose to
   handle the project and upstream versions at that path and how the update applied that choice.

   Subject to that rule, the update proves T for the revision it left at a file's path when
   any one of these holds:
   - **Written**: its commits wrote that revision, and the record lists the file, or a folder
     holding it, merged.
   - **Kept**: the record names the file kept.
   - **Unchanged**: the record lists the file, or a folder holding it, merged, and upstream's file
     is unchanged from the file's proven base, or with none from its first tag, to T.

   A folder listed merged proves nothing alone. None holds for a file the record lists, by name or
   by a folder holding it, as skipped, base unknown or left to the user. A revision an update's
   commits wrote that none proves, the record missing or contradicting itself or the history,
   leaves the base unknown whatever older revisions match. Base = the newest proven tag or commit,
   not after new.

   Nothing at the path, at a rename's source or in their history: new upstream if new holds it;
   else skip it.

   **Collision.** Check destinations before writing, including untracked and ignored paths.
   Find the first tag shipping each file at new, even a skipped release. A project file predating
   it or without history collides unless it has a proven base or a record of what the user chose
   and how it was applied. List collisions before merging, including unresolved ones from earlier updates.
   Keep the project's file until the owner decides. A `SKILL.md` collision holds the whole folder,
   new resources included. In an adopted skill a resource collision holds just that file.
   Carry folder decisions into later updates. Keep skips every path until the user changes
   their choice. Take or merge covers the whole folder. Show each missing dependency beside the
   instruction that needs it. In step 9 record each path's choice and outcome or mark it pending.

   Leave any other project file with no proven ancestor alone and list it for manual
   reconciliation, base unknown. If every base is new and there are no additions or collisions,
   tell the user the project is current and go to step 7.
   **Old** (reported only) = `dydo.json`'s adopted release, else the commonest base, a guess.
5. **Upgrade steps.** For each release after the oldest base, up to new, read the
   `## Upgrade steps` of its entry in the Releases list of `dydo/project/changelog/_changelog.md`
   at the new tag, else its Changed and Removed sections. A step about files applies to those
   whose base predates its release. Skip what this skill does: CLI install, merge, normalisations,
   activation, adopt; and any step that fetches an older copy of this skill. Where the steps of two
   releases disagree, the newer release wins. Run each other step where its text puts it: acting on
   merge results, after step 6; on `init` output or the new wiring, after step 7; else before step 6.
6. **Merge** file by file. Skip all paths step 4 holds or the user chose to keep.

   **Principles.** Verbatim imports and unchanged local text are automatic. If you compose
   principle text during the merge, keep the draft outside the project. Get the project owner's
   approval of its exact text before writing it, activating or adopting the update.

   Merge each proven file three ways using step 4's base, the project as ours and the new tag
   as theirs. Include upstream deletions.

   Normalise line endings to LF first; a CRLF checkout against `git show`'s LF otherwise reads as
   an edit on every line. Write each result back with the project file's line endings.
   Then apply the `### Merge normalisations` of each release after the file's base, up to new, in
   release order, to temporary copies of base, ours and theirs, and merge the copies. Keep the
   originals. Review each copy's diff against its original: restore any exception it rewrote.
   - Project never changed it: take upstream's.
   - Upstream never changed it: keep the project's.
   - Both changed: `git merge-file ours base theirs`, resolve keeping the project's intent, list it.
   - Upstream renamed it (an Upgrade step names the rename, or its whole folder moved): merge the
     project's edits into the new path, delete the old one, list the move. A file the rename
     dropped follows the deletion rule. Git's rename detection also pairs identical files across
     unrelated skills; a pair neither test confirms is a deletion plus an addition. Rename each
     live reference (instructions, skill text, entry file); keep historical records and quotations.
   - Add files step 4 classified as new upstream.
   - Upstream deleted it: remove it if the project never edited it; otherwise keep it and list it.
   - Project deleted a file upstream changed: leave it deleted and list it.
   - Follow and list any later Upgrade step settling a deletion. Before removing a retired skill,
     compare the whole folder with its base. Show each local rule and proposed destination with
     step 6's questions. Keep the source and both versions of a colliding successor until the
     user decides each rule's fate and you verify the result. Defer activation while unresolved.
   - Test tree files (step 4) the project tracks: compare each with every version dydo's tags hold
     at its path, line endings aside. `git rm` one that equals any of them, and list it. Any other
     holds the project's text: keep it and list it.
   - Remove directories the deletions leave empty.
   - A skill, or a doc under the docs root, that only the project has: leave it alone.

   **Modes.** Give each file the update wrote, and each one the project never edited, its mode at new,
   which `git ls-tree -r <new>` shows. A copy made with `git show <tag>:<path> > <path>` loses it, and
   earlier updates lost it that way, so a file that differs from upstream only in mode has no project
   edit. Set `chmod +x` for `100755` and `chmod -x` for `100644`. Where `git config core.fileMode` is
   `false`, as on Windows, set it in the index: `git add --chmod=+x <path>`, or `--chmod=-x`.

   **Entry file.** If the project deleted `AGENTS.md` or deferred its replacement, leave it
   absent and list it with the protected files. Otherwise, ours is the file derived from a
   rendered entry point, with its first heading and most of its lines. Several derive:
   merge the one at the reference's entry
   path first, then the others' edits into that. None derives: render the new one fresh. Write the
   result where the reference writes the entry point. A non-derived file there is the user's: put
   the result at its top, keep their text below and list it; when their text already covers the
   entry point, leave theirs and list it. Render the base and new entry points as `init` does, trailing
   newlines trimmed, naming the project from ours' first heading (init wrote the folder name
   there; the folder may since be renamed or cloned), or the folder name with no ours.

   **Protected files.** The guard blocks writes to the Protected Patterns in the docs root's
   `files-off-limits.md`. For each one the merge changes, write the result to a temp file outside
   the project, for the user to apply.

   Then run the Upgrade steps step 5 put after the merge.

   **Files over the token limit.** Run `dydo token-limit --base <the branch the update merges into>`.
   It skips unchanged skills shipped by dydo. Undo needless edits and minimise the rest.
   Propose splitting hand-written files, including tests and tailored skills. An exception
   needs a separate ticket, council review and then the project owner's approval. This PR
   cannot grant it, even with a ticket to split later. List pending or declined decisions.

   Only files nobody writes by hand can get a new entry in this PR. With the user's OK,
   put the exact path under a `#` reason in the ignore file the command names. Have the
   reviewer check it. Move or drop existing entries for files the update moves or removes.

   **Ask once.** Group principle drafts, rule choices, protected diffs and over-limit files
   with sizes and proposals. For each collision, show the path and both versions. Ask the owner
   whether to keep the project's, take upstream's or merge. Apply only their decision and
   repeat the affected checks.
7. **Activate** the update's own checkout. In every checkout, including after landing, if
   `AGENTS.md` is absent by choice or awaiting a decision, defer activation and adoption.
   `--join` would recreate it. Report the block and stop.
   For each host `dydo.json` wires, run
   `dydo init <host> --join`. On Linux x64 or Arm64 and Windows x64, run
   `dydo statechart install-skill --root "<absolute project path>"` once before setup. Use
   the physical path, such as `C:/Work/My Project` on Windows. Leave a receipted installation
   in place for the CLI to verify or update. For an unreceipted copy or reported edits, keep
   the whole folder outside `skills/` for comparison before retrying. Never overwrite local
   work or install into an off-limits path. Report a blocked install and leave it pending.
   On macOS skip the installer and keep an existing project installation. After success, or
   directly on macOS, run `node setup-skills.mjs` from the root. A duplicate skill name across
   categories or a conflicting host path stops even unrelated links. Show both paths, keep both
   copies and defer adoption until the user resolves the conflict. Rerun setup and prove the links.
   Defer other checkouts in `git worktree list` unless the user names them. Join edits committed
   files. From the project root set `prefix=$(git rev-parse --show-prefix)`. For each checkout
   list what to run in that same subfolder once `git -C "<checkout>" show "HEAD:${prefix}dydo.json"`
   records `dydoVersion` new (without `v`) or later. For Codex, ask the user to reopen the project
   and trust the changed hooks before they can run. Then run step 5's post-activation steps.
8. **Prove.** The update is done only when all of these hold:
   - where the installer ran, stage the entire statechart folder, including `.statechart-skill.json`,
     unchanged. Preserve its line endings on every checkout.
   - every link `setup-skills.mjs` makes into `skills/` resolves to a `skills/**/<name>/SKILL.md`
     (read its host folders from the script; it leaves other entries alone);
   - each host links every new skill (including renames) outside step 4's exclusions, every
     project skill and `statechart` where installed;
   - every skill the entry file names, backticked or in prose, exists under `skills/`;
   - every file `git ls-files ":(glob)skills/**/test/**" ":(glob)skills/**/tests/**" ":(exclude)skills/engineering/statechart" ":(exclude)skills/engineering/dydo-principles" ":(exclude)skills/engineering/verify-dydo"`
     lists is the project's own or an edited copy kept in step 6. None matches a shipped version.
   - each protected file the user applied equals its merge result, line endings aside;
   - every file step 6 gave a mode has it, and each one without project edits has new's blob too.
     Compare rendered files with their renderings. Stage only the update's changes, then
     compare `git ls-files -s -- <paths>` in the project with `git ls-tree -r <new> -- <paths>` in
     the clone, each file paired as in step 4. Report every mismatch with both sides, then repair
     it; a blob that differs only in line endings stays. List, never repair, a path the project
     deleted, a file with base unknown, a protected file not applied and a path left to the user;
   - `dydo token-limit --base <the branch the update merges into>` exits 0, or names only files listed
     for the user with their answer, or as still waiting for it. `dydo pr-ready` refuses the pull
     request until each has an entry or is under the limit;
   - every Upgrade step step 5 kept is applied or listed for the user;
   - `dydo check` exits 0; warnings are fine. Where the update removed or moved the target of a
     link, put in the new target the Upgrade steps name and leave the words, in old records too;
   - every category of [What to compare](resources/what-to-compare.md), read at new, is walked, each
     finding resolved or listed for the user;
   - compare `git status --short -uall` with the start in each checkout activated in step 7.
     Only the update's changes may be present.
     List each untracked leftover of a path upstream removed for the user to delete.

   With every proof holding, run `dydo adopt <new>`. Then stage the version change without
   staging unrelated edits. From the project root verify `git show :./dydo.json` has
   `dydoVersion` new without its `v`.
   If the user must stage it, report the block and wait for that proof before handoff.
9. **Report** to the user: old, new and CLI versions; files taken from upstream; files merged with
   both sides' edits; files with base unknown, to reconcile; protected files they applied;
   protected and off-limits files for them to handle; renamed skills moved and references renamed;
   files left for them to decide; leftovers to delete; test trees removed; each kept test file
   by path on every update; mode and blob mismatches;
   files over the token limit, each with its size, the user's answer and any entry added; what you
   added in Linear; choices you made for them; upgrade steps applied; project tweaks kept;
   checkouts step 7 deferred, each with what to run there; dydo defects found; the step 8 output.
   Name the machine-local files, the git-ignored ones `init` and `setup-skills.mjs` write
   (`.gitignore`, the reference install): after pulling, each teammate needs a CLI at new or
   later, then runs `dydo init <host> --join` and `node setup-skills.mjs` subject to step 7.

   **After landing on the default branch**, fast-forward the main checkout to it. Agents
   load skills there. If dirty, diverged or on another branch, leave it and report the block.
   On a version change repeat step 7's join and hook trust there. On a skill addition, removal
   or rename rerun `node setup-skills.mjs` there. Leave other worktrees deferred.

   The commit is the user's: hand them a commit message and PR text holding the report's file
   lists, exceptions included (skipped, base unknown, left to them, protected not applied), the
   record the next update's step 4 reads. Once they have committed and pushed it, run
   `dydo pr-ready <the tree the PR comes from> --base origin/<the PR's target branch>`. Use
   the same target as for `dydo token-limit`. Fix what it lists until it prints `ready:`.

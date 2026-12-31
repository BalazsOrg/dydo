# What to compare

The reference is step 3's install. Per category, find what is there and compare it with the
reference or the new tag. A difference is upstream's, to take, or a project tweak, to keep and list.

**Host configs**, memory settings included. Find every host config folder and profile: the
project's own (the folders the reference writes), the hosts' config-dir env vars
(`CLAUDE_CONFIG_DIR`, `CODEX_HOME`) and the home folders (`ls -d ~/.claude* ~/.codex*`).
Compare each setting the reference writes with the project's and each
profile's. A setting only the project or a profile has is a tweak: keep and list it. A profile
value contradicting what the reference writes in the project (turning back on what the project
turns off, say): leave it and list both. List each host memory folder holding notes for this
project, found from the host's settings and docs; the release entries say what to do with them.

**Hooks.** Per host, list every hook in every file it reads hooks from, in the project and each
profile, found from the host's docs and those folders (committed and local settings, say). Each host
runs each dydo hook once, where the reference `init` wires it. A copy runs a command the reference
or a base's tag wires, elsewhere: remove and list it, or in a shared profile, show the user and ask.
Any other hook running a dydo command is a tweak: keep and list it. Remove only one whose subcommand
`dydo --help` does not list, or passing an option `dydo <cmd> --help` does not list, an option
without its value, or more positional arguments than that help documents, or missing a required one.

Name every other project hook or tool and what it does. One overlapping a dydo command (see
`dydo --help`): run both on the project tool's own tests or recorded inputs. Keep it either
way. dydo covers every case: list it as one the user can drop. dydo covers less or behaves
differently: report each such case as a dydo defect with its repro.

**Tooling.**
- Adaptations of dydo's own tooling: project files, beyond the skills and docs it took, derived
  from a dydo repo file at a tag up to new (a copy of `code_check.py` or `run_tests.py`, say),
  whatever their name. Follow that file from each one's base (step 4) to new (`git log --follow`,
  `git diff --find-renames <base> <new>`); list upstream's edits, rename or deletion to carry over.
  Upstream split the file, leaving a forwarder or nothing at its path: keep the project's copy
  whole, with its edits. `git show --stat` on the commit that shrank the file names the split
  files; compare the copy with them together, and list their changes.
- CLI: `dydo version` equals new.
- Skill projection: step 8's link lines.
- Entry file: where the reference writes it; step 7's `init` warnings name others for the user.
- Codex hook trust: the user confirms Codex trusted the changed hooks.

**Skills.** In the clone, run
`git diff --no-renames --name-status <oldest base> <new> -- skills/ ":(exclude,glob)skills/**/test/**" ":(exclude,glob)skills/**/tests/**" ":(exclude)skills/engineering/dydo-principles" ":(exclude)skills/engineering/verify-dydo" ":(exclude)skills/engineering/statechart"`
to list additions and removals outside step 4's exclusions. Use step 6's rename rule to identify
moves. Compare with the project's skills to find local ones.

**Linear workspace.** Through whatever Linear connection the session has, read the team's ticket
statuses, label groups and labels, and compare them with the Linear Workspace Standard the reference
writes (`reference/linear-workspace-standard.md` in its docs root): the names and order of its
statuses, and its Type, Scope, Mode and Severity labels. It sets no colours, ticket templates or
Project statuses. List each difference. Create the missing label groups and labels and list them;
renaming, deleting and moving is asked, as the skill says. List missing or misordered ticket statuses for the user's clicks. A team value only the project
has is a tweak: keep and list it. A project that keeps no work in Linear has nothing to compare; with
no Linear connection in the session, list the category for the user and skip it.

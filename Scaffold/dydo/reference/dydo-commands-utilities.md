---
area: reference
type: reference
---

# CLI Commands: Validation, Testing and Utilities

[CLI Commands Reference](./dydo-commands.md)

## Validation Command

### dydo validate

Validate `dydo.json` deserialization and nudge definitions: each nudge's pattern, message,
severity, audience, and `match` (absent, `command`, or `new-file`).

```bash
dydo validate
dydo validate --root <dir>
```

When `dydo.json` records `integrations.claude: true`, validate also checks that the committed
`.claude/settings.json` runs the guard: some `PreToolUse` hook's `command` is exactly
`dydo guard --host claude`, the one [`dydo init`](./dydo-commands-core.md#dydo-init) writes, whatever its matcher. A guard
only in `.claude/settings.local.json`, or a bare `dydo guard`, does not count. When the file is
missing, cannot be read, does not run the guard, or is not valid settings JSON, validate prints one
warning against `.claude/settings.json`. That file can't confirm the guard for a fresh clone.
The check says nothing about local settings. The fix is
`dydo init claude --join`. Make an unreadable file readable first. Fix the JSON first when the file
is not valid JSON, is not an object, or has a `hooks` that is not an object or a
`hooks.PreToolUse` that is not an array, because `dydo init claude --join` refuses such a file.
The warning alone leaves the exit code `0`. The guard's daily validation prints the same warning
and still allows the tool call.

For each enabled host, validate warns if Git ignores its hook file, `.claude/settings.json`
or `.codex/hooks.json`. New clones will miss it. Review and commit the file to share it.
A tracked file needs no warning even if it matches an ignore rule. Without Git or outside a
repository, validate skips this check. Warnings alone leave the exit code `0`.

This validates dydo's local configuration. It does not validate or provision Linear.

---

## Testing Command

`dydo code-check` and `dydo test` run only when their name is the first word after `dydo`. After
any other word they print an error and exit `2`.

### dydo code-check

Run the project's own check runner, the one its `dydo.json` names.

```bash
dydo code-check
dydo code-check --force-run
```

The nearest `dydo.json` must contain `testing.runner`: a nonempty string array whose first item is
the executable and whose remaining items are fixed arguments. For a bare name such as `python`,
dydo searches only absolute directories on `PATH`. It skips relative entries such as `.venv/bin`.
Write a file of the project's own as a path, such as `./run.sh` for one beside `dydo.json`.

`dydo code-check` starts the runner directly in the configuration directory and appends every caller
argument exactly as supplied. `--force-run` above is such an argument: dydo's example runner defines it,
and dydo itself has no such option. The exit code is the runner's; configuration, startup, and
cancellation failures exit `2`. Ctrl+C ends the runner and everything it started at once, so the runner gets no time to
clean up; run the runner itself with Python when you need that.

`dydo gap-check` is the command's old name. It stays as a compatibility alias through 4.0.0: it runs the
same runner with the same arguments, output, exit code and cancellation. Only dydo's own error lines
differ, because they start with the name the caller typed. Help and shell completion show only
`dydo code-check`.

### dydo test

Run tests through DYTEST, which installs separately. dydo pins DYTEST `v0.2.0` by its full tag
URL, never a branch:

```bash
pipx install --force 'git+https://github.com/BalazsOrg/dytest.git@v0.2.0'
dytest --version            # dytest 0.2.0
```

```bash
dydo test [args]            # runs: dytest run [args]
dydo test gate [args]       # runs: dytest gate [args]
dydo test dashboard [args]  # runs: dytest dashboard [args]
```

dydo starts the `dytest` on PATH, never one in the current folder, in the current directory and passes every argument after `test`
exactly as supplied, `--help` included. `dytest` writes straight to the caller's stdout and stderr,
and its exit code is dydo's. dydo adds no gate configuration and no fallback runner. When no
runnable `dytest` is on PATH, each form prints one line naming where DYTEST comes from and the
pinned install command above, and exits `2`. dydo does not check the installed version. Linux only.

---

## Utility Commands

### dydo statechart

```bash
dydo statechart SPEC.tla [--config FILE] [--view FILE] [--out DIR] [--skill DIR]
```

Runs on Windows and Linux; other platforms are refused, and the skill's own
launchers remain available there. Linux means any glibc distribution on x64 or Arm64;
a musl system, such as Alpine, is refused. On Linux it keeps its temporary files in
`TMPDIR`, or `/tmp` without one. Captures the caller and original model inputs.
Missing prerequisites produce a locked JSON plan and saved request with exit `3`;
the initial invocation starts no installer. A verified ready invocation checks the
model without installing. Only complete checker verdicts `0` and `1` publish output.
`dydo statechart`, `resume` and `install-skill` run only when `statechart` is the first word after
`dydo`. After any other word they print an error and exit `2`, never a verdict.

### dydo statechart resume

```bash
dydo statechart resume --request ABSOLUTE_REQUEST_JSON
```

Submit the exact saved continuation through the host\'s normal installation
authorization mechanism. Resume verifies saved inputs and identities, installs
missing locked prerequisites into the planned managed roots, proves readiness and
continues the captured chart. A local flag or receipt is never host approval.
Failures preserve the pending request; changed inputs require a fresh plan.
Completed requests return the recorded verdict only while their output still matches.
Managed dependencies live in a folder named for their dependency lock. A dydo whose lock
changed installs into a new folder and keeps the old one, which another installed dydo
may still use; remove an old lock folder only when no installed dydo uses that lock.
Extracted assets are kept per release and payload for the same reason.

### dydo statechart install-skill

```bash
dydo statechart install-skill --root ABSOLUTE_PROJECT
```

Installs this executable's embedded statechart skill into the explicitly named
project and projects it into both agent discovery roots. The skill's receipt records
its installed files; after a dydo update, a skill whose files still match that record
is replaced with this release's. A receipt without that record is replaced only when
its files are already this release's. Foreign skills, local edits and any project setup
script stay untouched, and the refusal names the changed files and the remedy.
`--skill DIR` on chart invocation verifies the installed skill's exact release,
protocol, payload and file identities before checking; an unchanged skill from an
earlier release is refused with the `install-skill` command that updates it.

### dydo statechart doctor

```bash
dydo statechart doctor
```

On Windows, verifies and extracts the installed binary's exact statechart payload,
then inspects local Node/Java candidates and an explicit TLC jar without downloads.
Probes run hidden under registered native ownership. Diagnostic JSON distinguishes
candidate compatibility from verified checking readiness. Exit `2` means checking
readiness is not established; it is never a chart verdict or installation approval.
This operation changes no PATH, home settings or managed prerequisites.

### dydo completions

Generate a completion script for the requested shell.

```bash
dydo completions bash
dydo completions zsh
dydo completions powershell
```

### dydo version

```bash
dydo version
```

### dydo help

```bash
dydo help
```


## On an Older .NET

Where dydo runs on the installed .NET, it starts on any .NET 10. One older than 10.0.16 has a hole in its certificate checks
(CVE-2026-133284). There, and on a .NET whose version dydo cannot read or does not know to have the fix, two things change:

- Every command prints one `WARNING:` line on stderr. Stdout stays as it is. `dydo guard` prints none, because a host may
  give the guard's stderr to the model as its answer. `dydo _complete`, which the shell calls for completions, prints none either.
- The commands that use the network do nothing, say so by name with the cure, and exit `2`: `dydo map`, `dydo survey`,
  `dydo usage`, `dydo merge` and `dydo statechart resume`.

The guard gives the same answers as on a current .NET. The cure is .NET runtime 10.0.16 or a later 10.x.

This is about dydo's own process, and connections within the machine count. The server behind `dydo map` is one: it reads
Linear for its pages, any program on the machine can reach it, and before 10.0.15 one crafted request could crash it on Linux
and macOS (CVE-2026-109475). The pipe between a statechart run and its own child process is no network. Programs that dydo
starts, such as `git`, `gh` and Node, bring their own TLS, and dydo starts them as always. The native programs hold a current
.NET, so none of this happens there.

## Exit Codes

| Code | Meaning |
|------|---------|
| `0` | Success or action allowed |
| `1` | Validation errors or command failure |
| `2` | Tool error or guard block |

## Related

- [CLI Commands Reference](./dydo-commands.md)

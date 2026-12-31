---
explains: ["Commands/ValidateCommand.cs", "Commands/CodeCheckCommand.cs", "Commands/TestCommand.cs", "Commands/StatechartCommand.cs", "Services/Statechart/**", "Commands/CompletionsCommand.cs", "Commands/UsageCommand.cs", "Services/Usage/**", "Commands/DydoRootCommand.cs", "Commands/HelpCommand.cs", "Services/NetworkGate.cs"]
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

### dydo usage

Show which provider has quota left now and when the others come back, read through the CLIProxyAPI
running on this machine. It is read-only.

```bash
dydo usage
dydo usage --json    # one JSON object instead of text
```

Each provider gets one line, the one to use first at the top, with its accounts under it. An account
is named by its provider and a number, never by its name or e-mail address, and times are UTC.

Read the first matching row for each account.

| State | `--json` | Meaning |
|---|---|---|
| `no room, …` | `out` | A window is spent, the provider says its limit is reached, or the proxy is cooling the account down |
| `unknown` | `unknown` | The weekly percentage is missing, even if the five-hour window has quota left |
| `low` | `low` | A window has less than 20% left |
| `room now` | `room` | The weekly window and every other reported window have at least 20% left |

- A provider's state is its best account's. Within a state, the soonest weekly reset comes first,
  then the most quota left.
- Accounts with no room are ordered by their return time instead, `back` or `not before`, the soonest
  first. Those whose return is not known come last, the most weekly quota left first.
- Providers are listed in the order of their first accounts. Among providers with no room, that can
  differ from the order of the times on their own lines.
- `no room` is followed by what is known of the return:
  - `back <time>`: every window is reported, and so is the end of each block. The account is back when
    the last one ends.
  - `not before <time>`: something is not reported. This is the latest reset among the spent windows;
    the account cannot be back earlier, and may be back later.
  - `return time not known`: no spent window reports a reset.
- A cooldown whose reported end has passed is said to be past it. That time counts as no end of the
  block, so no `back` follows from it.
- A provider's line gives the earliest of its accounts' times, in that account's words. When the
  return of one of them is not known, only a `back` counts, because that account may be back first.
- `expiring soon` marks weekly quota that is left and resets within 24 hours: use it or lose it.
- A field that is missing, or holds a sentinel such as `-1`, is said to be not reported. Once a
  window's reset has passed, its old percentage is dropped.
- A provider can rate-limit the usage request itself (HTTP 429). That account is then `unknown`,
  which does not mean its quota is spent.
- It does not show when a subscription ends, nor limits that apply to one model only.
- Usage is read for Claude and Codex accounts. Any other provider is listed as `other`, because its
  name may be private. Disabled accounts are left out.

`--json` prints `checkedAt`, `error` and `providers`, each with `provider`, `state`, `backAt`,
`notBefore` and `accounts`; an account has `account`, `state`, `backAt`, `notBefore`, `expiringSoon`,
`cooling`, `coolingUntil`, `problem` and `windows`, each
with `window`, `leftPercent` and `resetsAt`. Anything not reported is `null`. `cooling` says the proxy
is cooling the account down, and `coolingUntil` is the end it gives for that, passed or not: `null`
when it gives none, and for an account it is not cooling down.

It exits `0` once the accounts are listed, even when all are `unknown`, and `2` when the proxy is
not running, refuses the key or sends an unreadable account list, or when the key file cannot be used.

The proxy answers only to its management key, which dydo reads from
`~/.local/share/cliproxyapi/management.key`. That key can also change the proxy's settings and
accounts, so dydo sends it only to `127.0.0.1:8317`, in two fixed calls that list the accounts and
read each one's usage, and never prints it. No option changes the address or the file.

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
  `dydo usage`, `dydo merge` and `dydo statechart resume`. `dydo usage --json` says it in its `error`.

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

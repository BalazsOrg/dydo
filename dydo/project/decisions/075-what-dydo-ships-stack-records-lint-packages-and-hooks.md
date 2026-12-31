---
area: project
type: decision
status: accepted
date: 2026-12-08
applies: [dydo-design-reuse-before-build, dydo-efficiency, dydo-everything-evolves, dydo-attention-human-decisions, dydo-easy-path]
weighed:
  - dydo-design-reuse-before-build over dydo-efficiency, because third-party lint rules stay plain-text records the project switches on itself, and dydo packages only the rules no existing tool can express
  - dydo-efficiency over dydo-design-reuse-before-build, because the guard becomes a warm daemon that runs hooks in-process instead of one host-spawned process per hook
---

# 075 - What dydo Ships: Stack Records, Lint Packages and Hooks

> **Amended 2026-12-12:** [the speed-budget amendment below](#amendment-2026-12-12---the-speed-budget-is-a-test-in-dydo) replaces §3's speed budget with one speed test per implementation in dydo's own suite, and [the CSS amendment below](#amendment-2026-12-12---what-stylelint-covers-in-css) corrects the claim in Context and §2 that stylelint covers CSS fully. The earlier text remains as history.

> **Amended 2026-12-24:** [the note in §3](#3-dydos-lint-packages-q25-q30--a-q32--a) puts `eslint-plugin-dydo` on the GitHub release instead of npm, from 4.0.0 on.

dydo ships lint rules in two ways. Third-party rules (StyleCop, Roslynator, IDE rules, ESLint
plugins, stylelint) are **stack records**: plain-text pages under `dydo/reference/stacks/<stack>.md`
naming each rule, why, and the exact line that turns it on. The project decides which to adopt and
writes them into its own config. Rules no existing tool can express are written by dydo and ship as
**one lint package per ecosystem** (`Dydo.Analyzers` on NuGet, `eslint-plugin-dydo` on npm),
carrying only dydo's own rules, on at error. Adopting a rule or a hook includes making the project
pass it in the same change. On the hook side, **the guard is the only registered host hook**: it
dispatches every **hook**, and the regex nudges in `dydo.json` retire into hooks. A **nudge** is a
hook that speaks to the agent. The guard becomes a thin AOT client in front of a warm daemon, so a
harmless tool call costs milliseconds, not today's 140 to 360 ms. This amends
[DR 068](./068-gate-set-mutation-over-coverage-changed-files-only.md) G5 for lint and hook adoption,
[DR 049](./049-skills-are-the-source-retire-the-compiler.md) decision 6's "nudge system (regex
plus a helpful message)", and DR 074 §12's approval trailer for the lint config (decision 10).
Decided by Balazs in the [DYD-1919](https://linear.app/bodnar-balazs/issue/DYD-1919) grilling
session on 2026-12-06 to 2026-12-08, Q1 to Q33. Recorded under DYD-1919. **Approved** by Balazs
on 2026-12-08.

---

## Context

DYD-1918 turned on SA1402, IDE0211 and RCS1060 in dydo's own build. DYD-1919 asked how such rules
reach the C# projects dydo sets up, and the session widened to everything dydo ships and maintains.
The [DYD-2083](https://linear.app/bodnar-balazs/issue/DYD-2083) rulings
(DR 074, proposed on [DYD-2085](https://linear.app/bodnar-balazs/issue/DYD-2085)) added two requirements: the comment lint is
dydo-owned code for C# and TS/JS ("dydo owns it 100%"), and agents must not be able to loosen it
([DYD-2087](https://linear.app/bodnar-balazs/issue/DYD-2087)).

Measured on Balazs's machine before the hook decisions:

| Process start, hook JSON on stdin | Time |
|---|---|
| C binary | 0.6 to 0.9 ms |
| Native AOT C# probe | 1.8 ms |
| `python3` | 9 ms |
| `node` | 15 ms |
| `dydo version` | 31 ms |
| `dydo guard` (3.6.0), Read | 137 ms |
| `dydo guard` (3.6.0), Bash `ls` | 358 ms |

Claude Code and Codex both spawn a process per hook call, with JSON on stdin. They share no hooks
standard, and neither has a "warn" outcome: a hook can block, allow, ask, or add context.

An existing-tools survey for DR 074's comment rule found nothing in C# that bans comments by
allowlist, requires a reason on `#pragma warning disable`, forbids doc comments off the published
surface, or caps their length. ESLint covers only directive reasons
(`eslint-comments/require-description`, `@typescript-eslint/ban-ts-comment`). stylelint covers CSS
fully (`comment-pattern`, `comment-word-disallowed-list`).

> **Amended 2026-12-12** ([below](#amendment-2026-12-12---what-stylelint-covers-in-css)): stylelint
> does not cover CSS fully. No stylelint rule reads a comment inside a CSS value, an at-rule's
> parameters or a selector.

## Decision

### 1. What dydo ships (Q1)

Skills; the docs scaffold; the CLI, whose agent-facing commands include the guard; DYTEST, from
4.0.0; stack records; the lint packages; hooks; the entry file and host settings; the Linear
standard; and the guard's own rules. The default gate configuration stays with
[DYD-971](https://linear.app/bodnar-balazs/issue/DYD-971).

### 2. Stack records (Q2, Q13, Q26 = b)

- One Markdown page per stack under `dydo/reference/stacks/`: `dotnet.md`, `typescript.md`,
  `python.md`. Each entry names the rule, the tool that provides it, why it is worth having, and the
  exact line that turns it on (for example `dotnet_diagnostic.IDE0211.severity = error`).
- The project decides which rules to adopt and writes them into its own config files. In Balazs's
  words, the downstream "decides which ones to turn on and off". dydo bundles no third-party
  configuration and pins no third-party package versions.
- dydo's own packages appear on the same pages like any other tool.
- CSS comments go to stylelint, recorded on the TypeScript page (Q33). Most projects use Tailwind,
  so this applies only where a project has `.css` files.

> **Amended 2026-12-12** ([below](#amendment-2026-12-12---what-stylelint-covers-in-css)): CSS
> comments stay with stylelint only as far as its rules reach. None reads a comment inside a value,
> an at-rule's parameters or a selector. That gap is accepted, and dydo writes no CSS comment rule.

### 3. dydo's lint packages (Q25, Q30 = a, Q32 = a)

- `Dydo.Analyzers` (NuGet) and `eslint-plugin-dydo` (npm) carry **only rules dydo wrote**, for gaps
  no maintained rule fills. They ship on at error and release with dydo through the pipeline it
  already has. The first is DR 074's comment rule, owned by
  [DYD-1609](https://linear.app/bodnar-balazs/issue/DYD-1609).
- Where an existing rule covers part of a need, that part stays with the existing rule as a stack
  record. Balazs: "we do not want to reinvent the wheel."
- **Speed budget**, part of done: measured on dydo and HRSI, the C# analyzer costs no more than the
  median StyleCop rule enabled there (`dotnet build -p:ReportAnalyzer=true`), and the ESLint rule
  no more than the median rule in that project's `TIMING=1` table. CI fails above it.

> **Amended 2026-12-12** ([below](#amendment-2026-12-12---the-speed-budget-is-a-test-in-dydo)): the
> speed budget above no longer holds. The budget is one speed test per implementation in dydo's
> own suite. It runs on a fixed fixture that passes the rule and compares the rule with a few
> ordinary reference rules in the same run. It fails above 2× their median. Adopters measure
> nothing.

Rejected: (b) running the rule inside dydo as a hook and gate, which breaks DR 074's "fails the
build" and is invisible to IDEs and CI; (c) copying analyzer source into each project, which makes
`update-dydo` three-way merge code.

**Amendment (2026-12-24, [DYD-4214](https://linear.app/bodnar-balazs/issue/DYD-4214)):** 4.0.0
publishes nothing to npm. Balázs: "Actually I think I wanted to skip npm last time, it's too much
hassle and no one uses this thing, but me and I have nuget ready, so it's just busy work." So
`eslint-plugin-dydo` is a file on each dydo release on GitHub, and the stack records give its address.
That way of doing it is the coordinator's choice. The package can move to npm later; the address of
an earlier release keeps working.

### 4. Adoption includes passing (Q3)

Adopting a lint rule or a hook includes making the project pass it, in the same change. Balazs: "if
someone imports a new lead rule and leaves the build failing, that's just laughable and stupid."
("Lead rule" is as he wrote it, most likely dictation for "lint rule".)
This amends DR 068 G5's changed-files-only reasoning for lint and hook adoption; G5 still governs
the other static gates.

### 5. Hooks and nudges (Q12, Q16, Q18, Q11, Q22)

- A **hook** is any code the guard runs on a host event: compiled into dydo, a project's C#
  plugin, or a program in any other language (decision 8). A **nudge** is a hook that speaks to the
  agent with a helpful message. A block is always a nudge. Some hooks never speak.
- A nudge's severity is `notice`, `warn` or `block`. When several hooks answer one call, the
  strongest severity wins and every message is shown.
- **Warn** is dydo's own: the first attempt is refused with the message, and the same attempt is
  allowed on retry. The register is keyed by session, hook and normalized input.
- The regex nudges and the `dydo.json` `nudges` key retire. Each shipped nudge becomes a hook, and
  `update-dydo` converts a project's own nudges. Anti-indirection stays, as a shipped hook (Q4).

### 6. The guard is the only host hook (Q5 = b, Q8, Q10, Q14, Q15, Q29)

- The guard is the single hook registered with each host (Claude Code, Codex), and it dispatches
  every hook. Hooks live in `hooks/`, with a common folder and one per stack. PreToolUse and
  PostToolUse are wired now, and other events when a hook needs them.
- A hook may name one host (`claude` or `codex`), and the guard skips it on the other. A hook that
  names no host runs on both.
- Three layers keep it the only one:
  - `.claude/settings.json`, `.claude/settings.local.json`, `.codex/hooks.json` and
    `.codex/config.toml` are protected files.
  - `dydo check` fails if any other hook is registered in the project, and lists hooks in the
    home profile.
  - A block nudge on writes to those files points the agent to the `create-dydo-hook` skill.
- `create-dydo-hook` explains how to write a hook. Only the user invokes it, and only `retro`
  references it.

### 7. The hook contract (Q9 = a, Q19, Q20, Q23)

- A hook reads normalized JSON for the event and answers `{severity, message}`. It may also run
  commands and modify files.
- A hook that does not bite costs under 1 ms. A biting hook gets 2 s by default, raisable per hook.
- A broken hook fails open, loudly: a notice on every call until it is fixed. The safety layers
  (path tiers, off-limits, dangerous commands, anti-indirection) never fail open.

### 8. The guard runs as a client and a warm daemon (Q22, Q28 = a, Q29 = a, Q31 = a, Q24)

- The host hook is a thin Native AOT client. It forwards stdin to the daemon over a local socket,
  or a named pipe on Windows, reachable only by the user, and prints the answer.
- The daemon is dydo running JIT: one per user, keeping state per project root, exiting after
  10 idle minutes. The client starts it when it is absent. It holds the config and the warn
  register, and checks versions with the client after `update-dydo`.
- dydo's shipped hooks are compiled into the daemon. A project's C# hooks are a class library in
  `hooks/` that the daemon builds when its sources are newer and loads as a plugin; a build failure
  is the loud notice of decision 7. A hook in any other language runs as a process, at what the
  host would charge to run it anyway.
- **Fallback:** if the daemon can't be reached or started in time, the client runs the full guard
  itself. Every fallback call shows a notice to the agent and a `systemMessage` to the user, and is
  logged; `dydo check` reports the count since the last check.
- 4.0.0 must be measurably faster than 3.6.0 on Balazs's machine
  ([DYD-2091](https://linear.app/bodnar-balazs/issue/DYD-2091)).

Rejected: one host-registered process per hook, whose cost multiplies per hook; Node as the hook
runtime, at 15 ms a start; one daemon per worktree, which would keep twenty processes warm.

### 9. `dydo guard lift` (Q7 = a)

`dydo guard lift <minutes> [path]` opens protected files for writing for a limited time. It covers
the protected tier and the lint-config hook of decision 10 (Q27 reuses Q7's lift), never
off-limits. Only the user can run it: it is blocked in any agent tool call. Every lift is logged
and expires on its own. It is the mechanism DYD-1866 and DYD-2087 use.

### 10. The lint config can't be loosened (Q27 = b)

- A compiled shipped hook blocks edits that loosen the lint: removing a dydo package line,
  overriding a dydo rule's severity, or widening a dydo rule's options or allowlists. Its block
  message tells the agent the change needs Balazs and a `guard lift`. A new suppression gets a
  warn. `dydo check` applies the same test to the files as they stand, which catches edits made
  through the shell.
- A deliberate change goes through `guard lift`, and the hook lets it through while the lift
  holds. This amends DR 074 §12's clause that a change
  takes Balazs's approval as a DR 073 §5 commit trailer. The DR 073 §5 trailer still governs
  principle-skill changes.

Q27 chose the mechanism, a hook and a check rather than protecting whole files, and did not narrow
what DR 074 §12 (DYD-2083 ruling 14) put under guard: "the analyzer and ESLint severity, and the
rule's options and allowlists". In his DYD-2083 Q12 answer, Balazs asked to "make the thing into
a restricted file so that to edit it agents need a 'guard lift'". DR 074 substituted the trailer
only because guard lift had been removed with the identity layer, and decision 9 brings it back.
The coordinator ruled both points from these three sources on 2026-12-08.

### 11. The dangerous-command list (Q6 = c)

The current list stays until the shell-analysis rebuild, which decides it from the measured overlap
with the hosts' own auto-mode checks. Path tiers stay.

## Consequences

- `dydo init` scaffolds `dydo/reference/stacks/`, `hooks/`, and the single guard registration per
  host. `update-dydo` merges them like any other scaffold file.
- DYD-1919 becomes the stack-record and lint-package mechanism. SA1402, IDE0211 and RCS1060 ship as
  records on `dotnet.md`.
- DYD-1609 ships through `Dydo.Analyzers` and `eslint-plugin-dydo` and drops CSS from its ESLint
  rule.
- New work: the client and daemon with the hook dispatcher; migrating the shipped nudges and
  converting projects' nudges; `guard lift` with the three guard-only layers; `create-dydo-hook`.
- The guard docs (`guard-system*.md`) and the configuration reference's Nudges section are rewritten
  when that work lands.
- The glossary gains **Hook** and **Nudge** as defined in decision 5.

## Open points

1. The DYD-2091 speed target is set once the daemon is measured.
2. How `dydo check` tells a loosening made under a lift from one made without, once the lift has
   expired, was not ruled. [DYD-2087](https://linear.app/bodnar-balazs/issue/DYD-2087) settles it
   before building the check, from the lift log decision 9 keeps, and asks Balazs if the log
   cannot carry it.

## Amendment 2026-12-12 - the speed budget is a test in dydo

**Status: accepted.** Decided by Balazs in the DYD-2478 decision round, recorded on
[DYD-2473](https://linear.app/bodnar-balazs/issue/DYD-2473#comment-01f449ba-84d6-4b99-9eae-4462e1b39f9d).
Measured, §3's baseline was degenerate: dydo enables one StyleCop rule, HRSI none, and HRSI's
ESLint table holds three rules. Asked to choose a fixed baseline and a ceiling for the per-project
measurement, he asked, verbatim: "Why not just have a simple test measure it? Why CI check?" The
proposal that followed was one speed test in dydo's own suite, with nothing measured by adopters.
His answer, verbatim: "yes, do that." This replaces §3's speed budget.

- The budget is one speed test per implementation, the C# analyzer in `Dydo.Analyzers` and the
  ESLint rule in `eslint-plugin-dydo`. Each is part of dydo's normal test suite, so CI runs it like
  any other test.
- Each test runs the comment rule and a few ordinary reference rules in the same process and run,
  on a fixed fixture of dydo's code that passes the rule. The references are StyleCop analyzers
  for C# and ESLint core rules for the ESLint rule. A ratio taken in one run cancels the
  machine's speed.
- A test fails when the comment rule costs more than 2× the median of its reference rules.
- The fixture passes the rule because §4 makes the passing state the one an adopter stays in. A
  slow variant of the rule must fail the test.
- Adopters measure nothing. Dropped: the separate CI budget steps, per-project measurement,
  StyleCop added to an adopter's measuring build, and HRSI's timing table as a baseline.
  [HRSI-235](https://linear.app/bodnar-balazs/issue/HRSI-235) no longer re-measures.
- [DYD-2469](https://linear.app/bodnar-balazs/issue/DYD-2469) built both tests: the C# one against
  eight StyleCop analyzers, the ESLint one against twelve core rules.

## Amendment 2026-12-12 - what stylelint covers in CSS

**Status: accepted.** Decided by Balazs in the DYD-2478 decision round, recorded on
[DYD-2305](https://linear.app/bodnar-balazs/issue/DYD-2305#comment-f03b2dee-3147-47e1-8462-09d67fbb28e8),
option (b), accept the gap. His ruling, verbatim: "I'd say that we can let that go. We barely use
css files (because we use tailwind mostly). So reviewers can take care of this. (but they
shouldn't be told explicitly, it's so not important)". This corrects Context's "stylelint covers
CSS fully" and §2's CSS line.

- stylelint does not cover CSS fully. No stylelint rule reads a comment inside a declaration
  value, an at-rule's parameters or a selector, so prose there passes every stylelint rule. The
  DYD-1919 review proved it for values and at-rule parameters on stylelint 18.2.0
  ([DYD-2304](https://linear.app/bodnar-balazs/issue/DYD-2304)). It holds for selectors since the
  `selector-disallowed-list` pattern that read them was dropped for rejecting allowed forms
  ([DYD-2309](https://linear.app/bodnar-balazs/issue/DYD-2309)).
- The gap is accepted. dydo writes no CSS comment rule, DYD-1609 does not take CSS back, and the
  Consequences line that drops CSS from its ESLint rule stands.
- No reviewer rubric, brief or skill names the gap.

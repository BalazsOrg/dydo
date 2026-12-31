---
area: guides
type: guide
---

# Adding a dydo Command

When you add a command or required option, update the command tree, tests, help and reference together.

## Required surfaces

| Surface | Required change |
|---|---|
| `Commands/DydoRootCommand.cs` | Register the top-level command; `Program.cs` runs this tree. |
| `Commands/GuardCommand.WorkerLane.cs` | Classify the command: add it to `WorkerAllowedDydoSubcommands` or to `TopLevelOnlyDydoSubcommands`. |
| `Commands/<Name>Command.cs` | Define the command and handler behavior. |
| `Commands/HelpCommand.cs` | Include the command path in agent-facing help when appropriate. |
| `DynaDocs.Tests/` | Exercise the command factory. Give every test a `Feature`, one level and at least one job. |
| `dytest.profile.json` | Register a new feature if needed and check that `gate.sources` gives each new C# source the right owner. |
| `dydo/reference/dydo-commands.md` | Link the command to its reference page. Document each option there and show required flags in examples. |
| `Scaffold/dydo/reference/dydo-commands.md` | Update the matching index entry and linked reference page. |

`IndexGraphHelpTests` and `GuardRoutesWorkerLaneTests` build the registered tree through
`DydoRootCommand.Create()`, which calls the command factories. `IndexGraphHelpTests` looks for
each name in its hand-kept `documented` list as the first word of a `dydo help` line. Add the
command to that list. Check any subcommand paths shown in the help text by hand.

## Classify the command for sub-agents

A call carrying `agent_id` is a native in-process sub-agent (Claude's `Agent`, Codex's `spawn_agent`),
and the guard lets it run only the dydo commands on `WorkerAllowedDydoSubcommands`. A T3 `delegate_task`
child carries no `agent_id`, so the guard reads it as top-level: never use one to test this lane. Decide for the new command: a sub-agent may run it (read-only,
or a gate or step its skill hands to a sub-agent), or it stays with the top-level session
(`TopLevelOnlyDydoSubcommands`: setup, generation, the hook, a server). The guard compares the first word
after `dydo`, so a command's verbs share its decision; check that every verb is one a sub-agent may run
before allowing the command.

Add the command to the matching list in `dydo/understand/guard-system-hook.md`, then copy it to
`SpecAllowed` or `SpecTopLevel` in `GuardRoutesWorkerLaneTests`. The test fails until those lists
match the registered command names and each command is on exactly one guard list.

Review engineering skills and officer instructions for sub-agents by hand. For each `dydo`
command they ask a sub-agent to run, check that the guard allows it and the worker-lane journey
covers its command word. The journey uses the `SKILL_COMMANDS` tuple in
`skills/engineering/verify-dydo/scripts/control_dydo.py`. See [Guard System](../understand/guard-system.md).

## A command that uses the network

dydo also starts on a .NET with a known hole in its certificate checks, and there it must
[keep off the network](../reference/dydo-commands-utilities.md#on-an-older-net). So open every connection, one within the
machine too, through `Services/NetworkGate.cs`, and let the command first stop on `NetworkGate.Refuses("<command>")`. Add the
command to `OldRuntimeProcessTests` and to that section of the reference.

`NetworkGateTests` reads the compiled code. It fails on a network call elsewhere, and on any .NET assembly that dydo did not
use before. When the new one opens no address by itself, add it to the list in `DynaDocs.Tests/Services/NetworkUse.cs`; .NET's XML
and data readers do open one. The test does not see a call by reflection, a file on a network share, or what a started
program or a native library does, so keep those off the network yourself.

## Product-boundary check

Before adding a command, confirm the capability belongs inside dydo. Local documentation, validation,
native skill authoring, guard, configuration, and utility operations fit the product boundary.
Linear work management does not: do not add commands that create, update, poll, provision, or
mirror Linear objects. The read-only Linear readers fit: `dydo map`, with its on-demand reads and
disposable saved-map cache, under [DR 052](../project/decisions/052-dydo-map-read-only-linear-view.md),
and `dydo survey`'s on-demand reads under
[DR 063](../project/decisions/063-dydo-survey-read-only-lane-digest.md).

Transition-only commands must be labeled as historical migration compatibility in active docs and must
not be presented as the current work model.

## Authored and projected files

A skill is a plain `skills/<category>/<name>/` folder; edit only that canonical source. `setup-skills.mjs` creates
host discovery links and is not a dydo CLI command.

`dydo init` writes missing reference pages from `Scaffold/dydo/`. Check the changed command
by hand in both indexes above. Follow each link and compare the command path and options on
both pages with `dydo <command> --help` from the build you changed. Check that the examples
include every required flag.

Do not hand-edit the protected `dydo/index.md`, `dydo/files-off-limits.md` or `dydo.json`; the user
owns them and the guard blocks direct writes.

## Verification

On Linux, follow the [DYTEST setup](../reference/coverage-tools-running.md#dytest-profile).
Run the command's feature together with the help, graph and worker classification tests.
Replace `dydo.example` with the owner you chose. Keep the .NET static gate.

```bash
dotnet build DynaDocs.sln -c Debug
dydo test --feature dydo.example --feature dydo.cli --feature dydo.docs --feature dydo.guard.routes
```

For the .NET static verdict on Linux, use the [prepared interpreter](./testing-facade.md).
Replace `REF` with the base of your change. Measure the committed tree, then judge that report
at the same commit, even if the whole-tree check exits 1.

```bash
py=.static-gates/python/bin/python
"$py" DynaDocs.Tests/coverage/code_check.py gate static --stack dotnet
"$py" DynaDocs.Tests/coverage/release_static.py --since REF --stack dotnet
```

Findings in changed files, type errors anywhere and findings with no tracked file fail the change.
Exit 2 means the measurement is missing or incomplete.

Finish with `dydo check` and `git diff --check`.

## Related

- [Testing Strategy](./testing-strategy.md)
- [CLI Commands](../reference/dydo-commands.md)
- [Architecture](../understand/architecture.md)

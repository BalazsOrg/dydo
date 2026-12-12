# Sub-agent dydo commands

## Sub-features

`Commands/GuardCommand.WorkerLane.cs` classifies every dydo command: worker-allowed, or on the
top-level-only list. A hook call carrying `agent_id` is a sub-agent's, and `Commands/GuardCommand.cs`
refuses any dydo command word outside the allowed subcommands and options. A refusal prints both
lists. `WorkerLaneClassificationTests` compares its expectation table with the registered commands
and checks the guard's decision for each word. `GuardWorkerLaneTests` covers shell parsing cases.

## Which callers this is

The worker lane is for a native in-process sub-agent only (Claude's `Agent` tool, Codex's
`spawn_agent`), the caller whose hook payload carries `agent_id`. A T3 `delegate_task` child is not
one: its calls reach the guard as a top-level session's (DYD-1072: a delegated child ran
`dydo survey --help`, which is not worker-allowed in the base tree, and nothing refused it). So a
delegated thread's allowed or refused dydo command says nothing about this lane, and this journey
never uses one as proof, either way. It proves the lane only with a synthetic payload carrying
`agent_id`.

## How to get to it (user POV)

A native sub-agent runs a dydo command in its shell, and the host's PreToolUse hook, installed by
`dydo init claude`, sends the guard the call with the sub-agent's `agent_id`. The driver reads that
installed marker and sends synthetic hook events to the real guard.

## Driving it with control-dydo

`drive --run RUN --journey worker-lane` sends, as a sub-agent, `dydo init claude` and reads the
refusal's two lists. The driver expects the guard to allow every entry in the hand-written
`SKILL_COMMANDS` tuple in `scripts/control_dydo.py` and refuse each printed top-level-only word
by name. It repeats `dydo init claude` without `agent_id` and expects it to pass. The guard reads
the commands as text. Even `dydo merge` with both `--match-head-commit` and
`--match-base-commit` never runs.

## Manual checks

1. Compare the commands in engineering skills and officer instructions for sub-agents with the
   guard's allowed words. Skip these feature maps. Where "assume no officer role" appears in an
   officer file's intro, read the whole file. Where it appears in a section, read that section.
   Read continued shell lines as one command. Flag any instruction to run a refused command.
2. Check that `SKILL_COMMANDS` covers every allowed command word those instructions use. Add
   missing invocations as written in the skills. The journey does not read skill prose.
3. Check that the driver defines `SKILL_COMMANDS` once as a tuple of plain strings and that
   `worker_lane` loops over it directly, passing each entry to `guard`.
4. Compare `worker-lane-verdicts.json` and the `guard-*.json` receipts with the expected calls
   above. Check each `stdin` command and caller. Only the sub-agent events carry
   `agent_id` and `agent_type`. Exit 0 alone is inconclusive. The driver expects empty
   `stdout` for an allow and a JSON decision of `deny` for a refusal.

Follow the skill's Windows launch instructions. Synthetic events cannot prove that a live host
sends `agent_id` for every sub-agent.

# Sub-agent dydo commands

## Sub-features

`Commands/GuardCommand.WorkerLane.cs` classifies every dydo command: worker-allowed, or on the
top-level-only list. A hook call carrying `agent_id` is a sub-agent's, and `Commands/GuardCommand.cs`
refuses any dydo command word outside the allowed subcommands and options. A refusal prints both
lists. `GuardRoutesWorkerLaneTests` checks that every registered command is on exactly one list. It
checks allow and deny decisions across six shell lanes and includes Bash and PowerShell parsing
cases. No case sends Codex's `unified_exec`.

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
4. Use a fresh `RUN` for exactly one drive, `worker-lane`. Require a successful drive and use
   only its `RUN/evidence`. Other journeys share the `guard-*.json` prefix. A repeat drive can
   overwrite `worker-lane-verdicts.json` while keeping old receipts. The summary has no session ID.
5. Parse each `guard-<uuid>.json` receipt, then decode its `stdin` string as JSON. Require one
   shared `session_id`. Find exactly one receipt per call below by `tool_input.command` and
   caller. Each sub-agent event has a nonempty `agent_id` and sets `agent_type` to `code-writer`.
   The top-level event carries neither field.
   In every decoded event, including the opening denial and the top-level comparison, require
   `tool_name` to equal `Bash` and `hook_event_name` to equal `PreToolUse`. Report the drive
   as unverified if either value is missing or wrong.
   - Expect a denial naming `dydo init` for the sub-agent's `dydo init claude`. Compare the
     refusal's subcommand lists with `allowed` and `top_level_only` in the summary. This
     opening call has no `verdicts` entry.
   - Expect an allow for each sub-agent call in `SKILL_COMMANDS`.
   - For each top-level-only word, expect a sub-agent call to `dydo <word>` and a denial
     naming that command.
   - Expect an allow for top-level `dydo init claude`, recorded in `verdicts` as
     `dydo init claude (top-level session)`.
6. Require `exit` 0 on every guard receipt. For an allow, `stdout` must be blank. For a denial,
   decode `stdout` as JSON and check `hookSpecificOutput` for `permissionDecision` set to
   `deny` and the refusal text in `permissionDecisionReason`.
   Match all decisions after the opening refusal to the summary's `verdicts`. Report the drive
   as unverified if the summary or guard receipts are missing, incomplete or inconsistent,
   or if any guard receipt or verdict is unexpected.

Follow the skill's Windows launch instructions. Synthetic events cannot prove that a live host
sends `agent_id` for every sub-agent.

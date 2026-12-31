---
name: statechart
description: "A bounded TLA+ model of a stateful design or its code, checked by TLC and drawn as a statechart. Use to catch gaps in a substantial review or optimization of stateful work, or to show the user a checked model's states and shortest bug paths."
---

# Statechart

Draw how a TLA+ system moves between states, in the reader's words. The reader decides whether the behavior is right.

## Two uses

One checked model serves two readers:

- **Agent check**: you are the reader, catching gaps on your own in a substantial review or optimization. Write the rules as INVARIANTs, run, and read `report.md`. When the model describes code, replay each bug path against the real code. Return the findings with the `report.md` path and the inputs that **Hand off** names. The view is optional; show a chart only when asked.
- **Walkthrough**: the user is the reader. Put their words in a view module, and show the chart with the hand-off.

Both use the same spec, config, bounds and sync commit. A walkthrough changes only the view; a changed rule or bound is a new check, run again.

## Run

Work in a scratch folder outside the repo. For an existing formal check, use that exact checked model, config, bounds and sync commit; copy its dependent modules too. Otherwise write a bounded TLA+ spec and its config. Then run:

```sh
dydo statechart SPEC.tla --skill "<skill dir>" [--config FILE] [--view FILE] [--out DIR]
```

Use the installed dydo capability. It checks this skill's release, protocol and payload receipt before checking the model. `dydo statechart install-skill --root ABSOLUTE_PROJECT` installs this skill and its project projections. After a dydo update it also replaces a skill unchanged since its install: run it when a chart names it, then read this file again. It leaves local edits untouched and names the changed files. The command uses its embedded runtime, independent of the source checkout.

Ready dependencies run without installation or repeated consent, also after a dydo update that keeps the dependency lock. Missing dependencies, and managed ones that fail verification (listed under `repair`), return exit 3 and an `approval-required` JSON event containing the saved original request, locked download plan and `installAndContinue` argv. Submit those exact argv through the host's normal command/installation authorization, describing the plan. The resume operation verifies and installs missing prerequisites, then continues the captured chart. Do not reconstruct the request, install prerequisites manually, or treat a local flag or receipt as authorization. If the host denies or cannot authorize it, preserve the request and report that host result; no continuation CLI exit was observed.

`JAVA` and `TLA2TOOLS` can select existing compatible tools; paths resolve from the caller. The capability verifies their actual identities. For supported runtime versions and retained legacy adapters during platform validation, read [runtime](references/runtime.md).

## Write the spec

- Write each rule the reader agrees to as an `INVARIANT`. A rule can check a screen, a result, a stored value, or a message. Add any variable a rule needs, and never weaken a rule to make it hold.
- Write `Next` as a disjunction of actions, such as `YouPressPlay \/ YouPressStop`. Otherwise TLC names every step `Next`.
- A state with no step out breaks `NoDeadlock`, even when it is a valid end state. If an `INVARIANT` or `PROPERTY` already uses `NoDeadlock`, the rule name is `CHECK_DEADLOCK`. Add a no-op end-state action to `Next`, such as `Done == phase \in {"paid", "failed"} /\ UNCHANGED vars`, and label it in `step()`.

## Pick the chart

Put the reader's state labels, arrow labels, phases, colors, and title in a `--view FILE` module. Its `state(vars)` export picks the chart shape:

- A string draws a flat chart: `export const state = (v) => (v.paid ? "Paid" : "Paying");`
- An array draws parent states: `export const state = (v) => v.main.split(".");`
- An object draws one parallel region per key: `export const state = (v) => ({ Playback: v.playback, Volume: v.volume });`

Label states with what the reader sees or cares about, such as "Paying" or "Lease held, write pending", without variable names. In `vars`, a TLA+ sequence is an object keyed from 1, so `v.pc[1]` is `pc[1]`. A set is an array.

Export `step(action, from, to)` to label arrows from the TLC action name and the before and after `vars`. Write what the reader sees happen, such as "you press play" or "the connect fails", without code or TLA+ action names. Give two actions the same label when they produce the same chart transition so they share one arrow.

When a step requires a condition, append it in brackets in the reader's words, such as `you press play [while the file loads]`. In a regions chart, omit brackets for other regions. The command adds other-region conditions automatically, such as `[when Offline]`, and custom brackets overwrite them. When an unlabeled value decides the target state, name the outcome in the label, such as "the roster read fails".

The view can also export three optional properties:

- `group(vars)` returns a phase name. A chart state gets no color when its model states belong to different groups.
- `colors` maps each group name to `blue`, `orange`, `purple`, `yellow`, `teal`, `tan`, or `pink`.
- `title` sets the chart heading.

Make `state()`, `group()`, and `step()` depend only on their arguments. The command calls `state()` and `group()` at most once per model state, calls `step()` at most once per step, and reuses those answers for both the chart and `report.md`.

The chart omits steps that stay inside one state label. Split a label when the reader must see such a step.

Aim for 20 arrows or fewer. First coarsen `state()` labels. Merge values that behave alike, and drop details the reader does not need, such as an in-flight call whose return changes nothing. Keep every bug-path state and every mark. Never turn a `breaks` state into `mayBreak` or merge states that break different rules. If the chart is still too busy, return `null` from `step()` for unneeded steps, such as a universal reset or a duplicate arrow. When you hide steps, follow four rules:

- Keep every chart state reachable by arrows from a start state.
- Keep at least one outgoing arrow from every chart state that can step in the model.
- Hide all steps behind an arrow, or none of them, so you do not narrow its condition.
- List the hidden steps in the hand-off.

## Read the report

- When the config names no `INVARIANT` or `PROPERTY`, `report.md` and the last line of the command say "No rule was checked." or "Only the deadlock check ran." An operator written in the spec is no rule until the config names it.
- A state gets `breaks` when every model state behind it breaks a rule, and `mayBreak` when only some do. The Legend lists broken rules per mark and merges multiple rules onto one mark, so state in the hand-off which state breaks which rule. When the chart draws only bug paths, marks and step notes speak only of the states and steps on them. The Legend then says "in some cases" where TLC passed another state behind the mark, and "in at least one case" where it is not known whether one passes. The report says so when a state may break a rule that the chart does not mark there. In a regions chart, a state gets a mark when every combination of region states that includes it can break a rule. When a combination can break a rule and none of its states has a mark, every state in that combination gets a mark.
- TLC explores past broken states, so the chart includes post-bug states and an unbounded model can run forever. Keep constants small or add a `CONSTRAINT`.
- With `VIEW` or `SYMMETRY`, TLC collapses equivalent states into one representative. An arrow can point to that representative instead of the state the step reached, and `report.md` notes when it does.
- TLC checks rules on states past a `CONSTRAINT` or `ACTION_CONSTRAINT`, but does not explore them or check them for deadlock. The chart draws a past-bound state only when a shortest bug path ends there, and `report.md` gives that path. TLC also checks rules after steps excluded by `ACTION_CONSTRAINT`, even when another path reaches the next state. The chart draws an excluded step only when a shortest bug path ends with it.
- The command runs TLC with one worker on the config as written. When a rule breaks, it drops that rule and reruns TLC until no rule breaks. Reruns after the first break stop at 100,000 distinct states. If a rerun hits that cap or stops on an error, `report.md` lists skipped rules under "Rules not checked" and the chart leaves them unmarked. Those rules may hold or break. Remove broken rules from the config or shrink the model to check them. Because the cap module changes TLC's variable order, a `PROPERTY` rerun can return a different counterexample.
- `tlc.out` holds TLC's output on the config as written. When the chart omits a broken rule's bug path, `tlc-RULE.out` holds the output of the run that found it. When Java runs with `-XX:+UseParallelGC` and TLC repeats its first warning, `tlc.out` records that warning once because TLC omits the duplicate from `-tool` output.

## Show the chart

In a walkthrough, or when a chart is asked for, show `chart.mmd` to the user as a `mermaid` code block.

Above 500 states, the command draws only bug paths and writes no `chart.mmd` if it finds none. Shrink the model to draw the whole graph.

A rerun that hits the 100,000-state cap proves nothing about states it never reached. Check "Rules not checked" in `report.md`. The report may give only a lower bound on the state count.

When the user asks for an image or the chart is too large to read as text, use the `chart.svg` that `dydo statechart` writes beside `chart.mmd`. For the standalone launchers, see [Render a chart](references/render.md). Do not use another renderer unless the user asks for it.

## Hand off

For a model of code, identify the checked source commit and the verification sync commit with the model, config, view and raw TLC output. A chart is evidence for those inputs only.

When you show charts, give the person who must decide each chart, its Mermaid text, and the command to regenerate the files into a new `--out` folder. Add one line per bug with the rule, the reader's sentence for that rule, and the numbered path from `report.md`. State what the model leaves out and any steps hidden by `--view`.

When the model describes code, replay each bug path against the real code as a test or live repro, one step per action. If a bug does not occur, treat the model as wrong until you prove otherwise.

import type { CheckResult } from "../ir.ts";

const NONE = "No rule was checked.";
const DEADLOCK = "Only the deadlock check ran.";
const NAME_ONE = "Name a rule under INVARIANT or PROPERTY in the config to check it.";
// StatechartRunner.cs repeats the sentence by the same pattern on Windows.
const SAID = /^(?:No rule was checked|Only the deadlock check ran)\./m;

/** The report, saying below its counts when the config named no rule to check. */
export function withScope(report: string, { rules, properties }: Pick<CheckResult, "rules" | "properties">): string {
  if (properties.length || rules.some(({ rule }) => rule.kind !== "deadlock")) return report;
  const lines = report.split("\n");
  lines.splice(3, 0, rules.length
    ? `${DEADLOCK} The config names no INVARIANT or PROPERTY. ${NAME_ONE}`
    : `${NONE} The config names no INVARIANT or PROPERTY, and CHECK_DEADLOCK is FALSE. ${NAME_ONE}`);
  return lines.join("\n");
}

/** What the command prints after the report: where it is, and last what the run did not check. */
export function closing(report: string, out: string): string {
  const said = SAID.exec(report);
  return `\nWrote ${out}${said ? `\n${said[0]}` : ""}`;
}

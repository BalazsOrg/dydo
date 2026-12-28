import {
  type Bug,
  byText,
  type Chart,
  type ChartState,
  type CheckResult,
  hasRule,
  hasSection,
  RERUN_STATES,
  type Rule,
  ruleKey,
  seqOf,
  type Walk,
} from "../ir.ts";

type Passes = (state: number, rule: Rule) => boolean;

const UNSURE_NOTE =
  "These paths do not show whether each state on them keeps every rule, so a state may break a rule that the chart does not mark there.";

export function pathEvidence(result: CheckResult, walked: Walk, found: Bug[], chart: Chart) {
  const passes = passedStates(result, walked, found);
  const marked = chart.regions.flatMap(({ states }) => states).filter(({ works }) => !works);
  const notes = chart.notes.map((note) => note.replace(/^The step/, "On these paths, the step"));
  if (leavesDoubt(walked, found, marked, passes)) notes.push(UNSURE_NOTE);
  return { notes, legend: legendOf(marked, passes) };
}

function passedStates({ spec, states }: CheckResult, { index, from }: Walk, found: Bug[]): Passes {
  const soonest = new Map<number, number>();
  const before = new Map<string, Set<number>>();
  const end = new Map<string, number>();
  for (const bug of found) {
    const seq = seqOf(bug, index);
    for (const [at, i] of seq.entries()) soonest.set(i, Math.min(at, soonest.get(i) ?? at));
    before.set(ruleKey(bug.rule), new Set(seq.slice(0, -1)));
    end.set(ruleKey(bug.rule), bug.path.length);
  }
  const moves = new Set(from);
  const printsTheJudged = !hasSection(spec, "VIEW", "SYMMETRY");
  const searchedWhole = !hasSection(spec, "CONSTRAINT", "ACTION_CONSTRAINT") && states.distinct < RERUN_STATES;
  return (i, rule) => {
    if (rule.kind === "deadlock") return moves.has(i);
    const k = ruleKey(rule);
    const nearer = searchedWhole && (soonest.get(i) ?? Infinity) < (end.get(k) ?? 0);
    return printsTheJudged && (nearer || before.get(k)?.has(i) === true);
  };
}

function leavesDoubt({ states }: Walk, found: Bug[], marked: ChartState[], passes: Passes) {
  return found.some(({ rule }) => {
    if (rule.kind === "property") return false;
    const shown = new Set<number>();
    for (const { breaks, members } of marked)
      if (hasRule(breaks.map((each) => each.rule), rule)) for (const i of members) shown.add(i);
    return states.some((_, i) => !shown.has(i) && !passes(i, rule));
  });
}

function legendOf(marked: ChartState[], passes: Passes) {
  const names = new Set<string>();
  const unproven = new Set<string>();
  for (const { breaks, members } of marked) {
    if (breaks.some(({ always }) => always)) continue;
    for (const { rule } of breaks) {
      names.add(rule.name);
      if (!members.some((i) => passes(i, rule))) unproven.add(rule.name);
    }
  }
  const order = [...names].sort(byText);
  const reworded = (written: string) => {
    const each = written.split(" or ");
    const parts: string[] = [];
    for (const [least, cases] of [[false, "in some cases"], [true, "in at least one case"]] as const) {
      const own = each.filter((_, k) => unproven.has(order[k]) === least);
      if (own.length) parts.push(`${own.join(" or ")} ${cases}`);
    }
    return `Breaks ${parts.join(", or ")}`;
  };
  return (lines: string[]) => {
    const item = lines.map((line) => /^ {2}class (lg\d+) mayBreak$/.exec(line)?.[1]).find(Boolean);
    return lines.map((line) =>
      item && line.startsWith(`    ${item}: `)
        ? line.replace(/Breaks (.*) in some cases$/, (_, written: string) => reworded(written))
        : line,
    );
  };
}

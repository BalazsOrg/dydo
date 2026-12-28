import { type Bug, type Labels, list, type Walk } from "../ir.ts";

type Changes = { alone: Set<string>; together: Set<string> };

export function stepNotes(labels: Labels, walked: Walk) {
  const notes: string[] = [];
  for (const [step, changes] of changesByStep(labels, walked)) {
    const alone = labels.names.filter((name) => changes.alone.has(name));
    const note = changes.together.size
      ? togetherNote(step, [...changes.together], alone)
      : alone.length > 1 && `The step ${step} changes only one of ${list(alone)} at a time.`;
    if (note) notes.push(note);
  }
  return notes;
}

export const judgesOnlyTheEnds = (paths: Bug[] | undefined, found: Bug[]) =>
  paths !== undefined && found.length > 1 && found.some((bug) => bug.rule.kind !== "property");

export const UNMARKED_NOTE =
  "The chart marks only the states where a rule's path ends. The other states on these paths can break a rule too.";

export function atLeastOneCase(lines: string[]) {
  const item = lines.map((line) => /^ {2}class (lg\d+) mayBreak$/.exec(line)?.[1]).find(Boolean);
  return lines.map((line) =>
    item && line.startsWith(`    ${item}: `)
      ? line.replace(/ in some cases$/, " in at least one case")
      : line,
  );
}

function changesByStep({ names, kinds, sorted, drawnLabels }: Labels, { from, to }: Walk) {
  const byStep = new Map<string, Changes>();
  for (const j of sorted) {
    const changed = names.filter((_, r) => kinds[r][from[j]] !== kinds[r][to[j]]);
    const changes = byStep.get(drawnLabels[j]) ?? { alone: new Set(), together: new Set() };
    byStep.set(drawnLabels[j], changes);
    if (changed.length === 1) changes.alone.add(changed[0]);
    if (changed.length > 1) changes.together.add(list(changed));
  }
  return byStep;
}

function togetherNote(step: string, together: string[], alone: string[]) {
  const regions = together.length > 1 ? `${together.join(", or ")},` : together[0];
  if (!alone.length) return `The step ${step} changes ${regions} at the same time.`;
  const others = alone.map((name) => `just ${name}`);
  return `The step ${step} can change ${regions} at the same time. It can also change ${list(others, "or")}.`;
}

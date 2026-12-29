import { type Labels, list, type Walk } from "../ir.ts";

type Changes = { together: Set<string>; alone: Set<string>; none: boolean };

export function stepNotes(labels: Labels, walked: Walk) {
  const notes: string[] = [];
  for (const [step, { together, alone, none }] of changesByStep(labels, walked)) {
    const single = labels.names.filter((name) => alone.has(name));
    const said = together.size ? togetherSaid([...together], single, none) : aloneSaid(single, none);
    if (said) notes.push(`The step ${step} ${said}`);
  }
  return notes;
}

function changesByStep({ names, kinds, sorted, drawnLabels }: Labels, { from, to }: Walk) {
  const byStep = new Map<string, Changes>();
  for (const j of sorted) {
    const changed = names.filter((_, r) => kinds[r][from[j]] !== kinds[r][to[j]]);
    const changes = byStep.get(drawnLabels[j]) ?? { together: new Set(), alone: new Set(), none: false };
    byStep.set(drawnLabels[j], changes);
    if (changed.length > 1) changes.together.add(list(changed));
    if (changed.length === 1) changes.alone.add(changed[0]);
    changes.none ||= !changed.length;
  }
  return byStep;
}

function togetherSaid(together: string[], alone: string[], none: boolean) {
  const regions = together.length > 1 ? `${together.join(", or ")},` : together[0];
  const others = alone.map((name) => `just ${name}`);
  if (none) others.push("no region");
  return others.length
    ? `can change ${regions} at the same time. It can also change ${list(others, "or")}.`
    : `changes ${regions} at the same time.`;
}

function aloneSaid(alone: string[], none: boolean) {
  return alone.length > 1 && `changes ${none ? "at most" : "only"} one of ${list(alone)} at a time.`;
}

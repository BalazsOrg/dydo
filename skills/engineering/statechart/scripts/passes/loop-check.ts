import {
  append,
  type Bug,
  type Chart,
  type Labels,
  loopOf,
  tupleKey,
  unkey,
  type Walk,
} from "../ir.ts";

export function loopCheck(
  { regions, loops }: Chart,
  { names, keys, drawnLabels, sorted }: Labels,
  { index, from, to }: Walk,
  found: Bug[],
) {
  if (!loops.length) return;
  const combo = (i: number) => {
    const parts: string[] = [];
    for (const key of keys) parts.push(key[i]);
    return tupleKey(parts);
  };
  const stepsFrom = new Map<string, number[]>();
  for (const j of sorted) append(stepsFrom, combo(from[j]), j);
  const stuckAt = (shown: string, loop: Set<number>, inLoop: Set<string>) => {
    const move = (j: number) => tupleKey([drawnLabels[j], combo(to[j])]);
    const exits = (stepsFrom.get(shown) ?? []).filter((j) => !inLoop.has(combo(to[j])));
    const taken = new Set<string>();
    for (const j of exits) if (loop.has(from[j])) taken.add(move(j));
    return exits.filter((j) => !taken.has(move(j)));
  };
  const firstArrow = (stuck: number[]) => {
    for (const [r, { arrows }] of regions.entries())
      for (const a of arrows)
        for (const j of stuck)
          if (a.label === drawnLabels[j] && a.from === keys[r][from[j]] && a.to === keys[r][to[j]])
            return { name: names[r], a };
    return undefined;
  };
  for (const b of found) {
    const loop = loopOf(b, index);
    const inLoop = new Set<string>();
    for (const i of loop) inLoop.add(combo(i));
    for (const shown of inLoop) {
      const lost = firstArrow(stuckAt(shown, loop, inLoop));
      if (lost)
        throw new Error(
          `The chart draws the step ${lost.a.label} out of ${lost.name ? `${lost.name} ` : ""}${unkey(lost.a.from).join(" / ")}, but the ${b.rule.name} loop cannot take it there. Show in a label what stops it.`,
        );
    }
  }
}

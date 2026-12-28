import {
  append,
  type Arrow,
  holds,
  type Labels,
  type Region,
  tupleKey,
  unkey,
  type Walk,
} from "../ir.ts";

type Move = { from: string[]; text: string; to: string[] };
type Enabled = { i: number; a: Arrow };

function* product<T>(choices: T[][]) {
  if (choices.some((own) => !own.length)) return;
  const at = choices.map(() => 0);
  let r = 0;
  while (r >= 0) {
    yield choices.map((own, i) => own[at[i]]);
    r = choices.length - 1;
    while (r >= 0 && ++at[r] === choices[r].length) at[r--] = 0;
  }
}

function enabledAt(regions: Region[], c: string[]) {
  const enabled = new Map<string, Enabled[]>();
  for (const [i, r] of regions.entries()) {
    const rest: string[] = [];
    for (let k = 0; k < c.length; k++) if (k !== i) rest.push(c[k]);
    for (const a of r.arrows)
      if (a.from === c[i] && holds(a.condition, rest)) append(enabled, a.label, { i, a });
  }
  return enabled;
}

function* drawnMoves(
  regions: Region[],
  combos: Iterable<string[]>,
  together: Set<string>,
): Generator<Move> {
  for (const c of combos)
    for (const [text, list] of enabledAt(regions, c)) {
      const byRegion = new Map<number, Enabled[]>();
      for (const m of list) append(byRegion, m.i, m);
      for (const group of product(together.has(text) ? [...byRegion.values()] : [list])) {
        const to = [...c];
        for (const { i, a } of group) to[i] = a.to;
        yield { from: c, text, to };
      }
    }
}

const moveKey = (m: Move) => tupleKey([m.from, m.text, m.to]);

function startsOf(regions: Region[]) {
  const starts: string[][] = [];
  for (const r of regions) {
    const own: string[] = [];
    for (const s of r.states) if (s.start) own.push(tupleKey(s.path));
    starts.push(own);
  }
  return starts;
}

function unsayableCondition(regions: Region[], names: string[]) {
  for (const [i, r] of regions.entries())
    for (const a of r.arrows)
      if (a.condition.kind === "tuples")
        return `In ${names[i]}, ${a.label} from ${unkey(a.from).join(" / ")} depends on the other regions in a way that one "and" or "or" condition cannot say.`;
  return undefined;
}

export function regionsLie(
  regions: Region[],
  { names, keys, sorted, drawnLabels, together }: Labels,
  { from, to, starts }: Walk,
  order: Int32Array,
) {
  if (names.length < 2) return undefined;
  const combo = (i: number) => {
    const c: string[] = [];
    for (let r = 0; r < names.length; r++) c.push(keys[r][i]);
    return c;
  };
  const words = (c: string[]) => {
    const parts: string[] = [];
    for (let i = 0; i < names.length; i++) parts.push(`${names[i]} ${unkey(c[i]).join(" / ")}`);
    return parts.join(", ");
  };
  const realStarts = new Set<string>();
  for (const i of starts) realStarts.add(tupleKey(combo(i)));
  for (const c of product(startsOf(regions)))
    if (!realStarts.has(tupleKey(c)))
      return `The regions chart starts at ${words(c)}, where the model never starts.`;
  const unsayable = unsayableCondition(regions, names);
  if (unsayable) return unsayable;
  const real = new Map<string, Move>();
  for (const j of sorted) {
    const before = combo(from[j]);
    const after = combo(to[j]);
    const move = { from: before, text: drawnLabels[j], to: after };
    if (tupleKey(before) !== tupleKey(after)) real.set(moveKey(move), move);
  }
  const combos = new Map<string, string[]>();
  for (const i of order) {
    const c = combo(i);
    combos.set(tupleKey(c), c);
  }
  const drawn = new Set<string>();
  for (const extra of drawnMoves(regions, combos.values(), together)) {
    const k = moveKey(extra);
    if (!real.has(k))
      return `The regions chart lets ${words(extra.from)} go to ${words(extra.to)} by ${extra.text}, which the model never does.`;
    drawn.add(k);
  }
  for (const [k, missing] of real)
    if (!drawn.has(k))
      return `The model goes from ${words(missing.from)} to ${words(missing.to)} by ${missing.text}, which the regions chart cannot show.`;
  return undefined;
}

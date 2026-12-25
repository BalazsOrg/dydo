/**
 * A drawn link between two tickets of one level, as seen there: each end is the ticket itself or the card that holds it.
 * A related link has no direction of its own, so it is handed over from the older ticket to the newer.
 */
export interface SiblingLink {
  from: string;
  to: string;
  blocks: boolean;
}

type Pair = Pick<SiblingLink, 'from' | 'to'>;

/**
 * The column of each ticket of one group, counted from the left. A blocker stands left of what it blocks, and of two
 * related tickets the older one stands left. Where links contradict each other, blocking ones win over related ones, and
 * a blocking loop is cut at a link outside the chain.
 */
export function columnsOf(ids: string[], chain: string[], links: SiblingLink[]): Map<string, number> {
  const pairs = agreeing([
    ...chain.slice(1).map((to, place) => ({ from: chain[place] ?? to, to })),
    ...outwards(links.filter((link) => link.blocks)),
    ...links.filter((link) => !link.blocks),
  ]);
  const columns = new Map(ids.map((id) => [id, 0]));
  const columnOf = (id: string) => columns.get(id) ?? 0;
  for (let moved = true; moved; ) {
    const tight = pairs.filter(({ from, to }) => columnOf(to) <= columnOf(from));
    tight.forEach(({ from, to }) => columns.set(to, columnOf(from) + 1));
    moved = tight.length > 0;
  }
  // The longest chain keeps its place; the others move right as long as that makes the lines shorter.
  for (let moved = true; moved; ) {
    moved = ids.some((id) => moveRight(id, chain, pairs, columns));
  }
  return columns;
}

/** The links that can all go right at once: one that contradicts those before it is left out. */
function agreeing(links: Pair[]): Pair[] {
  const kept = new Map<string, Pair>();
  for (const { from, to } of links) {
    const behind = new Set([to]);
    for (const id of behind) [...kept.values()].filter((pair) => pair.from === id).forEach((pair) => behind.add(pair.to));
    if (!behind.has(from)) kept.set(`${from} ${to}`, { from, to });
  }
  return [...kept.values()];
}

/** Links from tickets that mostly block to tickets that are mostly blocked first, so that few are left out of a loop. */
function outwards(links: SiblingLink[]): SiblingLink[] {
  const lean = (id: string) => links.filter(({ from }) => from === id).length - links.filter(({ to }) => to === id).length;
  const leans = new Map(links.flatMap(({ from, to }) => [from, to]).map((id) => [id, lean(id)]));
  const fall = ({ from, to }: SiblingLink) => (leans.get(from) ?? 0) - (leans.get(to) ?? 0);
  return [...links].sort((a, b) => fall(b) - fall(a));
}

/** Moves a ticket, with those that stand right behind it, as far right as they can go, if their lines get shorter by it. */
function moveRight(first: string, chain: string[], pairs: Pair[], columns: Map<string, number>): boolean {
  const gap = ({ from, to }: Pair) => (columns.get(to) ?? 0) - (columns.get(from) ?? 0) - 1;
  const together = new Set([first]);
  for (const id of together) pairs.filter((pair) => pair.from === id && gap(pair) === 0).forEach(({ to }) => together.add(to));
  const out = pairs.filter(({ from, to }) => together.has(from) && !together.has(to));
  const into = pairs.filter(({ from, to }) => !together.has(from) && together.has(to));
  if (out.length <= into.length || chain.some((id) => together.has(id))) return false;
  const by = Math.min(...out.map(gap));
  together.forEach((id) => columns.set(id, (columns.get(id) ?? 0) + by));
  return true;
}

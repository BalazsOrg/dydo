import { columnsOf, type SiblingLink } from './columns';

/** Linked tickets of one level, or those opened on one day that are linked to nothing. */
export interface MapGroup {
  /** Its longest blocking chain first, then the others, oldest first. */
  ids: string[];
  /** The tickets are linked to nothing, and share only the day they were opened. */
  loose: boolean;
  chain: string[];
  /** Each ticket's column, from the left. */
  columns: ReadonlyMap<string, number>;
}

/** The groups of one level in map order: the mainline is the top row, the rest go below it, oldest left. */
export interface MapOrder {
  /** The group with the longest blocking chain, or null when nothing here blocks anything. */
  mainline: MapGroup | null;
  rest: MapGroup[];
}

/**
 * Orders the tickets of one level, the top one or an expanded card's (dydo 4.0.0 S20). `oldestFirst` ends with the
 * external ones, which have no say in their group's age.
 * @param looseDays The day each ticket that is linked to nothing was opened.
 */
export function mapOrder(oldestFirst: string[], links: SiblingLink[], looseDays: ReadonlyMap<string, string>): MapOrder {
  const age = new Map(oldestFirst.map((id, index) => [id, index]));
  const ageOf = (id: string) => age.get(id) ?? Infinity;
  // Of two chains as long, the one whose ticket is older where they part is the longest.
  const chainFrom = chains([...links].sort((a, b) => ageOf(a.to) - ageOf(b.to)));
  // Each group is found at its oldest ticket, so the groups come out oldest first.
  const groups = byDay(connectedGroups(oldestFirst, links), looseDays).map((group): MapGroup => {
    if (looseDays.has(group[0] ?? '')) return { ids: group, loose: true, chain: [], columns: new Map() };
    const members = new Set(group);
    const chain = longest(group.map(chainFrom));
    const ids = [...chain, ...group.filter((id) => !chain.includes(id))];
    return { ids, loose: false, chain, columns: columnsOf(ids, chain, links.filter((link) => members.has(link.from))) };
  });
  const top = longest(groups.map((group) => group.chain));
  const mainline = top.length > 1 ? (groups.find((group) => group.chain === top) ?? null) : null;
  return { mainline, rest: groups.filter((group) => group !== mainline) };
}

/** The longest blocking chain from a ticket on. A loop, which cards that block each other both ways can make, ends where it closes. */
function chains(links: SiblingLink[]): (id: string) => string[] {
  const known = new Map<string, string[]>();
  const from = (id: string): string[] => {
    const found = known.get(id);
    if (found !== undefined) return found;
    known.set(id, []);
    const chain = [id, ...longest(links.filter((link) => link.blocks && link.from === id).map((link) => from(link.to)))];
    known.set(id, chain);
    return chain;
  };
  return from;
}

/** The first of the longest. */
function longest(all: string[][]): string[] {
  return all.reduce((best, chain) => (chain.length > best.length ? chain : best), []);
}

/** Joins the loose tickets of one day into one group, placed at its first. */
function byDay(groups: string[][], looseDays: ReadonlyMap<string, string>): string[][] {
  const joined = new Map<string, string[]>();
  for (const group of groups) {
    const key = looseDays.get(group[0] ?? '') ?? group[0] ?? '';
    joined.set(key, [...(joined.get(key) ?? []), ...group]);
  }
  return [...joined.values()];
}

/** Groups of ids joined by links, each in the order of `ids` and placed at its first. */
function connectedGroups(ids: string[], links: SiblingLink[]): string[][] {
  const neighbours = new Map<string, string[]>(ids.map((id) => [id, []]));
  links.forEach(({ from, to }) => {
    neighbours.get(from)?.push(to);
    neighbours.get(to)?.push(from);
  });
  const groupOf = new Map<string, string>();
  for (const id of ids) {
    const pending = [id];
    for (let next = pending.pop(); next !== undefined; next = pending.pop()) {
      if (groupOf.has(next)) continue;
      groupOf.set(next, id);
      pending.push(...(neighbours.get(next) ?? []));
    }
  }
  return [...new Set(groupOf.values())].map((first) => ids.filter((id) => groupOf.get(id) === first));
}

import { columnsOf, type SiblingLink } from './columns';

export interface MapGroup {
  ids: string[];
  loose: boolean;
  chain: string[];
  columns: ReadonlyMap<string, number>;
}

export interface MapOrder {
  mainline: MapGroup | null;
  rest: MapGroup[];
}

export function mapOrder(oldestFirst: string[], links: SiblingLink[], looseDays: ReadonlyMap<string, string>): MapOrder {
  const age = new Map(oldestFirst.map((id, index) => [id, index]));
  const ageOf = (id: string) => age.get(id) ?? Infinity;
  const chainFrom = chains([...links].sort((a, b) => ageOf(a.to) - ageOf(b.to)));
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

function longest(all: string[][]): string[] {
  return all.reduce((best, chain) => (chain.length > best.length ? chain : best), []);
}

function byDay(groups: string[][], looseDays: ReadonlyMap<string, string>): string[][] {
  const joined = new Map<string, string[]>();
  for (const group of groups) {
    const key = looseDays.get(group[0] ?? '') ?? group[0] ?? '';
    joined.set(key, [...(joined.get(key) ?? []), ...group]);
  }
  return [...joined.values()];
}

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

export interface SiblingLink {
  from: string;
  to: string;
  blocks: boolean;
}

type Pair = Pick<SiblingLink, 'from' | 'to'>;

export function columnsOf(ids: string[], chain: string[], links: SiblingLink[]): Map<string, number> {
  const agreed = new AgreedLinks(ids);
  chain.slice(1).forEach((to, place) => agreed.add({ from: chain[place] ?? to, to }));
  outwards(links.filter((link) => link.blocks)).forEach((link) => agreed.add(link));
  links.filter((link) => !link.blocks).forEach((link) => agreed.add(link));

  const columns = new Map<string, number>();
  for (const id of agreed.leftToRight()) columns.set(id, Math.max(0, ...agreed.before(id).map((from) => (columns.get(from) ?? 0) + 1)));
  shorten(new Set(chain), agreed, columns);
  return columns;
}

function outwards(links: SiblingLink[]): SiblingLink[] {
  const leans = new Map<string, number>();
  const lean = (id: string, by: number) => leans.set(id, (leans.get(id) ?? 0) + by);
  links.forEach(({ from, to }) => {
    lean(from, 1);
    lean(to, -1);
  });
  const fall = ({ from, to }: SiblingLink) => (leans.get(from) ?? 0) - (leans.get(to) ?? 0);
  return [...links].sort((a, b) => fall(b) - fall(a));
}

function shorten(chain: ReadonlySet<string>, links: AgreedLinks, columns: Map<string, number>): void {
  const columnOf = (id: string) => columns.get(id) ?? 0;
  const sizeOf = (id: string) => 1 + links.after(id).length + links.before(id).length;
  const rightBehind = (id: string) => links.after(id).filter((to) => columnOf(to) === columnOf(id) + 1);
  const rightBeside = (id: string) => [...rightBehind(id), ...links.before(id).filter((from) => !chain.has(from) && columnOf(from) === columnOf(id) - 1)];
  const rightToLeft = links.leftToRight().reverse().filter((id) => !chain.has(id));
  let allowance = ALLOWANCE * rightToLeft.reduce((sum, id) => sum + sizeOf(id), 0);

  const slide = (first: string, joined: (id: string) => string[]): string[] => {
    for (;;) {
      const limit = sizeOf(first) + Math.max(REACH, allowance);
      const together = new Set([first]);
      let seen = 0;
      for (const id of together) {
        seen += sizeOf(id);
        if (seen > limit) break;
        if (!chain.has(id)) joined(id).forEach((next) => together.add(next));
      }
      allowance -= seen;
      const ids = [...together];
      const gain = ids.reduce((sum, id) => sum + links.after(id).length - links.before(id).length, 0);
      if (seen > limit || gain <= 0 || ids.some((id) => chain.has(id))) return ids;
      const onwards = ids.flatMap((id) => links.after(id).filter((to) => !together.has(to)).map((to) => columnOf(to) - columnOf(id) - 1));
      const by = Math.min(...onwards);
      ids.forEach((id) => columns.set(id, columnOf(id) + by));
      if (allowance <= 0) return ids;
    }
  };

  const tried = new Set<string>();
  for (const first of rightToLeft) if (!tried.has(first)) slide(first, rightBeside).forEach((id) => tried.add(id));
  for (const first of [...rightToLeft, ...rightToLeft]) {
    if (links.after(first).length > links.before(first).length) slide(first, rightBehind);
  }
}

const ALLOWANCE = 32;
const REACH = 64;

class AgreedLinks {
  private readonly next: Map<string, string[]>;
  private readonly previous: Map<string, string[]>;
  private readonly places: Map<string, number>;

  constructor(ids: string[]) {
    this.next = new Map(ids.map((id) => [id, []]));
    this.previous = new Map(ids.map((id) => [id, []]));
    this.places = new Map(ids.map((id, place) => [id, place]));
  }

  after(id: string): string[] {
    return this.next.get(id) ?? [];
  }

  before(id: string): string[] {
    return this.previous.get(id) ?? [];
  }

  leftToRight(): string[] {
    return this.inOrder(this.places.keys());
  }

  add({ from, to }: Pair): void {
    if (this.after(from).includes(to)) return;
    const [start, end] = [this.placeOf(to), this.placeOf(from)];
    if (start <= end) {
      const behind = reached([to], (id) => this.after(id).filter((next) => this.placeOf(next) <= end));
      if (behind.has(from)) return;
      const ahead = reached([from], (id) => this.before(id).filter((previous) => this.placeOf(previous) >= start));
      const moved = [...this.inOrder(ahead), ...this.inOrder(behind)];
      const places = moved.map((id) => this.placeOf(id)).sort((a, b) => a - b);
      moved.forEach((id, index) => this.places.set(id, places[index] ?? 0));
    }
    this.next.get(from)?.push(to);
    this.previous.get(to)?.push(from);
  }

  private inOrder(ids: Iterable<string>): string[] {
    return [...ids].sort((a, b) => this.placeOf(a) - this.placeOf(b));
  }

  private placeOf(id: string): number {
    return this.places.get(id) ?? 0;
  }
}

function reached(from: Iterable<string>, step: (id: string) => string[]): Set<string> {
  const found = new Set(from);
  for (const id of found) step(id).forEach((next) => found.add(next));
  return found;
}

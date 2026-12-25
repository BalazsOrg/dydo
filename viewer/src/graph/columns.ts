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
  const agreed = new AgreedLinks(ids);
  chain.slice(1).forEach((to, place) => agreed.add({ from: chain[place] ?? to, to }));
  outwards(links.filter((link) => link.blocks)).forEach((link) => agreed.add(link));
  links.filter((link) => !link.blocks).forEach((link) => agreed.add(link));

  const columns = new Map<string, number>();
  for (const id of agreed.leftToRight()) columns.set(id, Math.max(0, ...agreed.before(id).map((from) => (columns.get(from) ?? 0) + 1)));
  shorten(new Set(chain), agreed, columns);
  return columns;
}

/** Links from tickets that mostly block to tickets that are mostly blocked first, so that few are left out of a loop. */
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

/**
 * Moves tickets right where that makes the lines shorter; the chain keeps its place. It goes over the tickets a fixed
 * number of times and looks only so far behind each, so the work stays in line with tickets and links: a line it could
 * still shorten stays long rather than stop the page.
 */
function shorten(chain: ReadonlySet<string>, links: AgreedLinks, columns: Map<string, number>): void {
  const columnOf = (id: string) => columns.get(id) ?? 0;
  const rightToLeft = links.leftToRight().reverse();
  for (const first of Array.from({ length: SWEEPS }, () => rightToLeft).flat()) {
    const together = movingWith(first, chain, links, columnOf);
    // The links among them cancel out, so what is left is how many more go on to the right than come from the left.
    const gain = together.reduce((sum, id) => sum + links.after(id).length - links.before(id).length, 0);
    if (gain <= 0) continue;
    const moving = new Set(together);
    const onwards = together.flatMap((id) => links.after(id).filter((to) => !moving.has(to)).map((to) => columnOf(to) - columnOf(id) - 1));
    const by = Math.min(...onwards);
    together.forEach((id) => columns.set(id, columnOf(id) + by));
  }
}

const SWEEPS = 2;
/** The most links on to the right that the tickets behind the first may have. */
const REACH = 64;

/** A ticket and those that stand right behind it, one after another, so have to move with it; none where they cannot move or are too many. */
function movingWith(first: string, chain: ReadonlySet<string>, links: AgreedLinks, columnOf: (id: string) => number): string[] {
  const together = new Set([first]);
  let seen = 0;
  for (const id of together) {
    if (id !== first) seen += links.after(id).length;
    if (chain.has(id) || seen > REACH) return [];
    links.after(id).filter((to) => columnOf(to) === columnOf(id) + 1).forEach((to) => together.add(to));
  }
  return [...together];
}

/** Links that can all go right at once, and an order of the tickets in which they do. */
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

  /** Takes a link in, unless it contradicts those before it. Only the tickets that stand between its ends can be in its way. */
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

/** The tickets one can get to from these, themselves included. */
function reached(from: Iterable<string>, step: (id: string) => string[]): Set<string> {
  const found = new Set(from);
  for (const id of found) step(id).forEach((next) => found.add(next));
  return found;
}

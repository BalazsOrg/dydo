import { describe, expect, it } from 'vitest';
import { loadGraph } from '../../fixtures/loadGraph';
import type { Graph, Relation } from '../api/types';
import { blocks, makeGraph, related } from '../graph/testIssues';
import { cardSize } from './cardSize';
import { drawn, opened, type Corner, type Point } from './testMap';

type Drawn = Awaited<ReturnType<typeof drawn>>;

const large = loadGraph('graph-large.json');

/** These tickets, oldest first, this many cards down. */
const nested = (depth: number, ids: string, relations: string): Graph => {
  const above = Array.from({ length: depth }, (_, level) => opened(`card${String(level)}`, 1, level === 0 ? null : `card${String(level - 1)}`));
  return makeGraph([...above, ...ids.split(' ').map((id, index) => opened(id, index + 1, above.at(-1)?.id ?? null))], links(relations));
};

/** `a>b` says that a blocks b, `a~b` that they are related. */
const links = (text: string): Relation[] =>
  text.split(' ').map((link) => {
    const [from = '', to = ''] = link.split(/[>~]/);
    return link.includes('~') ? related(from, to) : blocks(from, to);
  });

/** The drawn blocking links whose blocker is not left of what it blocks, though no blocking path leads back to it. */
function wrongWayRound({ flow, at }: Drawn): string[] {
  const pathOf = (id: string): string[] => {
    const parent = flow.nodes.find((node) => node.id === id)?.parentId;
    return [...(parent === undefined ? [] : pathOf(parent)), id];
  };
  // Two cards of one level: the ends themselves, or what holds them there.
  const pairs = flow.edges.flatMap(({ data, source, target }) => {
    const [from, to] = [pathOf(source), pathOf(target)];
    const [a, b] = [from.find((id) => !to.includes(id)), to.find((id) => !from.includes(id))];
    return data?.edge.type !== 'blocks' || a === undefined || b === undefined ? [] : [{ a, b }];
  });
  const leadsBack = (from: string, to: string) => {
    const seen = new Set([from]);
    for (const id of seen) pairs.filter(({ a }) => a === id).forEach(({ b }) => seen.add(b));
    return seen.has(to);
  };
  return pairs.filter(({ a, b }) => at(a).right > at(b).x && !leadsBack(b, a)).map(({ a, b }) => `${a}>${b}`);
}

const routeOf = ({ flow }: Drawn, id: string): Point[] => flow.edges.find((edge) => edge.id === id)?.data?.points ?? [];

/** The links drawn through the pill of an expanded card, which the stylesheet puts 8 below its header and 14 in, 21 tall. */
function throughPills({ flow, at }: Drawn): string[] {
  const pills = flow.nodes.filter(({ type, data }) => type === 'plate' && !data.node.collapsed).map(({ id, data }) => {
    const [x, y] = [at(id).x + 14, at(id).y + cardSize(data.node).height + 8];
    return { x, right: x + 100, y, bottom: y + 21 };
  });
  return flow.edges
    .filter(({ data }) => runsOf(data?.points ?? []).some((run) => pills.some((pill) => run.x < pill.right && run.right > pill.x && run.y < pill.bottom && run.bottom > pill.y)))
    .map(({ id }) => id);
}

/** The straight runs of a route, each as the box it covers. */
const runsOf = (points: Point[]): Corner[] =>
  points.slice(1).map((to, index) => {
    const from = points[index] ?? to;
    return { x: Math.min(from.x, to.x), right: Math.max(from.x, to.x), y: Math.min(from.y, to.y), bottom: Math.max(from.y, to.y) };
  });

describe('left to right (dydo 4.0.0 S20)', () => {
  // Job: trap: DYD-3959, ELK turned a link around that is in no loop, beside two blocking loops
  // Job: trap: DYD-3864, with "Show related" on, a related link turned blocking ones around
  it.each([
    ['beside two blocking loops', 'I0 I1/I0 I2 I3 I4/I3 I5/I3 I7 I9/I7', 'I1>I2 I2>I0 I4>I7 I9>I3 I4>I9 I2>I5 I5>I7'],
    ['where a related link leads back', 'I0 I1/I0 I2/I1 I3 I4 I5/I3 I8/I4', 'I5>I2 I8>I5 I3>I2 I1~I8'],
  ])('keeps a blocker left of what it blocks %s', async (_, cards, relations) => {
    const issues = cards.split(' ').map((card, index) => opened(card.split('/')[0] ?? '', index + 1, card.split('/')[1] ?? null));
    expect(wrongWayRound(await drawn(makeGraph(issues, links(relations)), true))).toEqual([]);
  });

  // Job: trap: DYD-4679, a blocking loop turned the longest chain around instead of the link that closes the loop
  it.each([
    ['at its end', 'a b c', 'a>c b>c c>b', ['a', 'c', 'b']],
    ['at its start', 'c a b', 'b>a a>b b>c', ['a', 'b', 'c']],
  ])('draws the longest chain left to right through a blocking loop %s', async (_, ids, relations, chain) => {
    for (const depth of [0, 1]) {
      const { at } = await drawn(nested(depth, ids, relations));
      expect([...chain].sort((a, b) => at(a).x - at(b).x)).toEqual(chain);
    }
  });

  // Job: trap: DYD-4685, a card wider than the room its column had stood right of what it blocks
  it('keeps a card wider than 20,000 px left of what it blocks', async () => {
    const inside = Array.from({ length: 65 }, (_, index) => `s${String(index)}`);
    const steps = inside.slice(1).map((id, index) => blocks(inside[index] ?? '', id));
    const { at } = await drawn(makeGraph([opened('P', 1), opened('Q', 2), opened('R', 3), ...inside.map((id) => opened(id, 4, 'P'))], [...steps, ...links('P>Q Q>R')]));
    expect(at('P').right - at('P').x).toBeGreaterThan(20_000);
    expect([at('P').right < at('Q').x, at('Q').right < at('R').x]).toEqual([true, true]);
  });

  // Job: contract: dydo 4.0.0 S20 (the order comes from blocking links and createdAt; a related link has no direction)
  it('puts the older of two related tickets left, unless a blocking link says otherwise', async () => {
    const [alone, blocked] = [await drawn(nested(0, 'A B', 'B~A'), true), await drawn(nested(0, 'A B', 'A~B B>A'), true)];
    expect([alone.at('A').right < alone.at('B').x, blocked.at('B').right < blocked.at('A').x]).toEqual([true, true]);
  });
});

describe('the longest chain is the top row (dydo 4.0.0 S20)', () => {
  // Job: trap: DYD-3958 and DYD-4006, a card in a column without a card of the chain rose above it
  describe.each([0, 1, 2, 3])('%i cards down', (depth) => {
    it.each([
      ['in a dense group', 'n0 n1 n2 n5 n8 n9 n10 n11', 'n10>n5 n9>n8 n8>n11 n10>n1 n0>n11 n0>n2 n1>n9 n2>n5', 'n10 n1 n9 n8 n11'],
      ['with a second way into its last card', 'n0 n1 n2 n5 n8 n10 n11', 'n10>n5 n1>n8 n8>n11 n10>n1 n0>n11 n0>n2 n2>n5', 'n10 n1 n8 n11'],
      ['with a related ticket between its cards', 'A B C', 'A>B C>B C~A', 'A B'],
    ])('%s', async (_, ids, relations, chain) => {
      const { at } = await drawn(nested(depth, ids, relations), true);
      const row = chain.split(' ');
      const top = at(row[0] ?? '').y;
      expect(row.map((id) => at(id).y)).toEqual(row.map(() => top));
      expect(ids.split(' ').filter((id) => !row.includes(id) && at(id).y <= top)).toEqual([]);
    });
  });

  // Job: trap: DYD-3952, links met cards of different heights at different heights, so the row was uneven
  it('gives its cards one top edge, whatever rows they show, however deep their links come from', async () => {
    const work = { now: [{ identifier: 'T-1', title: 'Build it' }], verdict: 'PASS T-2', quiet: false };
    const issues = [opened('A', 1), { ...opened('B', 2), work }, opened('C', 3), opened('c1', 4, 'C'), opened('D', 5)];
    const { at } = await drawn(makeGraph(issues, links('A>B B>C c1>D')));
    expect(['A', 'B', 'C', 'D'].map((id) => at(id).y)).toEqual(Array(4).fill(at('A').y));
  });
});

describe('lines', () => {
  // Job: trap: DYD-3932, the lane above the first row in a card ran through its pill
  it('run through no sub-tickets pill', async () => {
    const pairs = makeGraph([opened('P', 1), opened('a', 2, 'P'), opened('b', 3, 'P'), opened('Q', 4), opened('c', 5, 'Q'), opened('d', 6, 'Q')], links('a>c b>d'));
    expect([throughPills(await drawn(pairs)), throughPills(await drawn(large))]).toEqual([[], []]);
  });

  // Job: trap: DYD-4007, the blocker on the lowest row had the topmost place at the card, so every two lines crossed
  it('from six blockers below into one card of the chain do not cross each other', async () => {
    const blockers = ['c', 'd', 'e', 'f', 'g', 'h'];
    const map = await drawn(nested(1, `a b ${blockers.join(' ')}`, ['a', ...blockers].map((id) => `${id}>b`).join(' ')));
    const routes = blockers.map((id) => ({ id, runs: runsOf(routeOf(map, `blocks:${id}->b`)) }));
    const crossing = routes.flatMap((one, index) =>
      routes.slice(index + 1).filter((two) => one.runs.some((a) => two.runs.some((b) => crosses(a, b) || crosses(b, a)))).map((two) => `${one.id} x ${two.id}`),
    );
    expect(crossing).toEqual([]);
  });
});

/** Whether a level run goes through an upright one. */
function crosses(level: Corner, upright: Corner): boolean {
  return level.y === level.bottom && upright.x === upright.right && level.x < upright.x && level.right > upright.x && upright.y < level.y && upright.bottom > level.y;
}

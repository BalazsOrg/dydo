import ELK from 'elkjs/lib/elk.bundled.js';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { Graph } from '../api/types';
import { buildMapModel } from '../graph/mapModel';
import { blocks, makeGraph, makeIssue, related } from '../graph/testIssues';
import { createElk, layoutMap } from './layout';

type Point = { x: number; y: number };
type Corner = { x: number; y: number; right: number; bottom: number };

/** Lays the graph out with every card expanded and answers where each card ends up on the map. */
async function drawn(graph: Graph, showRelated = false) {
  const flow = await layoutMap(new ELK(), buildMapModel(graph, { collapsed: new Set(), showRelated }));
  const corners = new Map<string, Corner>();
  // Parents precede their children in a flow.
  for (const { id, parentId, position, width = 0, height = 0 } of flow.nodes) {
    const plate = corners.get(parentId ?? '') ?? { x: 0, y: 0 };
    const [x, y] = [plate.x + position.x, plate.y + position.y];
    corners.set(id, { x, y, right: x + width, bottom: y + height });
  }
  const at = (id: string): Corner => {
    const corner = corners.get(id);
    if (corner === undefined) throw new Error(`${id} is not on the map`);
    return corner;
  };
  return { flow, at };
}

/** An issue opened on this day of December. */
const opened = (id: string, day: number, parentId: string | null = null) =>
  makeIssue(id, { parentId, createdAt: `2026-12-${String(day).padStart(2, '0')}T09:00:00.000Z` });

/** The same tickets on the top level, and as the children of a card two levels down. */
const levels = [
  { level: 'on the top level', parent: null, above: [] },
  { level: 'inside an expanded card two levels down', parent: 'inner', above: [opened('outer', 1), opened('inner', 1, 'outer')] },
] as const;

describe.each(levels)('the map order $level (dydo 4.0.0 S20)', ({ parent, above }) => {
  it('puts a blocker left of what it blocks, and unconnected groups oldest left', async () => {
    // Opened on days 2 to 6, handed over newest first: C blocks B, though B is the older one.
    const { at } = await drawn(makeGraph([...above, opened('E', 6, parent), opened('D', 5, parent), opened('A', 4, parent)]));
    expect([at('A').right < at('D').x, at('D').right < at('E').x]).toEqual([true, true]);
    expect([at('A').y, at('D').y, at('E').y]).toEqual([at('A').y, at('A').y, at('A').y]);

    const linked = await drawn(makeGraph([...above, opened('B', 2, parent), opened('C', 3, parent)], [blocks('C', 'B')]));
    expect(linked.at('C').right).toBeLessThan(linked.at('B').x);
  });

  it('ages a group by its first ticket, not by its blocker', async () => {
    // The mainline is M1-M2-M3. Below it, X-Y starts with Y on day 2, so it stands left of Z from day 3, though X is from day 9.
    const graph = makeGraph(
      [...above, ...['M1', 'M2', 'M3'].map((id) => opened(id, 10, parent)), opened('X', 9, parent), opened('Z', 3, parent), opened('Y', 2, parent)],
      [blocks('M1', 'M2'), blocks('M2', 'M3'), blocks('X', 'Y')],
    );
    const { at } = await drawn(graph);
    expect(at('X').right).toBeLessThan(at('Y').x);
    expect(at('Y').right).toBeLessThan(at('Z').x);
  });

  it('gives the longest chain the top row, in its group and over the older and bigger groups', async () => {
    // A-B-C-D is the longest chain. S blocks C beside it and twelve more block D, which must not pull D down among them.
    // The older star of H1 is bigger but only two long.
    const beside = ['S', ...Array.from({ length: 12 }, (_, index) => `T${String(index)}`)];
    const star = Array.from({ length: 20 }, (_, index) => `H${String(index + 1)}`);
    const graph = makeGraph(
      [...above, ...beside.map((id) => opened(id, 5, parent)), ...['D', 'C', 'B', 'A'].map((id) => opened(id, 8, parent)), ...star.map((id) => opened(id, 2, parent))],
      [blocks('S', 'C'), ...beside.slice(1).map((id) => blocks(id, 'D')), blocks('A', 'B'), blocks('B', 'C'), blocks('C', 'D'), ...star.slice(1).map((id) => blocks('H1', id))],
    );
    const { at } = await drawn(graph);
    expect(['A', 'B', 'C', 'D'].map((id) => at(id).y)).toEqual(Array(4).fill(at('A').y));
    expect(['A', 'B', 'C'].map((id, index) => at(id).right < at(['B', 'C', 'D'][index] ?? '').x)).toEqual([true, true, true]);
    expect(Math.min(...beside.map((id) => at(id).y))).toBeGreaterThanOrEqual(at('A').bottom);
    expect(Math.min(...star.map((id) => at(id).y))).toBeGreaterThan(Math.max(...beside.map((id) => at(id).bottom)));
  });

  it('never puts an older ticket right of a newer one, however many there are', async () => {
    const days = Array.from({ length: 28 }, (_, index) => index + 1);
    const { at } = await drawn(makeGraph([...above, ...days.map((day) => opened(`d${String(day)}`, day, parent))]));
    const xs = days.map((day) => at(`d${String(day)}`).x);
    expect(xs).toEqual([...xs].sort((a, b) => a - b));
    // Rows and columns, not one column or one endless row.
    expect(new Set(xs).size).toBeGreaterThan(3);
    expect(new Set(xs).size).toBeLessThan(28);
  });
});

// P holds A, B and the plate Q, which holds C. X blocks C from outside, C blocks Y, and A blocks B beside them.
// P blocks its own child A, and C its own grandparent P.
const nested = makeGraph(
  [opened('X', 1), opened('P', 2), opened('A', 3, 'P'), opened('B', 4, 'P'), opened('Q', 5, 'P'), opened('C', 6, 'Q'), opened('Y', 7)],
  [blocks('X', 'C'), blocks('C', 'Y'), blocks('A', 'B'), blocks('P', 'A'), blocks('C', 'P')],
);

// In P, A blocks B and N, and B blocks C, so N sits below B in one column, though ELK does not line their sides up. N
// blocks Y and is blocked by X, both outside P. In the second graph an expanded card stands in B's place.
const besideTheChain = [opened('X', 1), opened('P', 2), opened('A', 3, 'P'), opened('B', 4, 'P'), opened('C', 5, 'P'), opened('N', 6, 'P'), opened('Y', 7)];
const past = [blocks('A', 'B'), blocks('B', 'C'), blocks('A', 'N'), blocks('N', 'Y'), blocks('X', 'N')];
const wide = [opened('W1', 8, 'B'), opened('W2', 9, 'B'), opened('W3', 10, 'B')];

// A blocks C and B blocks D, each pair across two cards. A blocks E too, so A's own lines may run together.
const sideBySide = [opened('P', 1), opened('A', 2, 'P'), opened('B', 3, 'P'), opened('S', 4), opened('C', 5, 'S'), opened('D', 6, 'S'), opened('E', 7)];
// P blocks its own child A, while its child B blocks X outside.
const own = [opened('P', 1), opened('A', 2, 'P'), opened('B', 3, 'P'), opened('X', 4)];

// P holds A, B, C and D. A and B both block D, and A blocks C too; X and Y are outside P.
const trunk = [opened('X', 1), opened('P', 2), opened('A', 3, 'P'), opened('B', 4, 'P'), opened('C', 5, 'P'), opened('D', 6, 'P'), opened('Y', 7)];
const shared = [blocks('A', 'D'), blocks('B', 'D'), blocks('A', 'C')];

// In P, A blocks B and six others, and seven more block B: many lines on facing sides of two cards of the chain.
const [blocked, blockers] = [6, 7].map((count, side) => Array.from({ length: count }, (_, index) => `${side === 0 ? 'X' : 'Y'}${String(index)}`));
const fan = makeGraph(
  [opened('P', 1), opened('A', 2, 'P'), opened('B', 3, 'P'), ...[...(blocked ?? []), ...(blockers ?? [])].map((id) => opened(id, 4, 'P'))],
  [blocks('A', 'B'), ...(blocked ?? []).map((id) => blocks('A', id)), ...(blockers ?? []).map((id) => blocks(id, 'B'))],
);

const running = { now: [{ identifier: 'T-1', title: 'Build it' }], verdict: 'PASS T-2', quiet: false };

/** Whether two routes turn at one point, where a reader cannot tell which way each goes on. */
function meet(one: Point[], two: Point[]): boolean {
  const turns = (points: Point[]) => points.slice(1, -1).map(({ x, y }) => `${String(Math.round(x))},${String(Math.round(y))}`);
  return turns(one).some((turn) => turns(two).includes(turn));
}

/** Whether two routes run so close that their strokes touch, for more than a rounded corner. */
function shareAStretch(one: Point[], two: Point[]): boolean {
  const runs = (points: Point[]) => points.slice(1).map((to, index) => ({ from: points[index] ?? to, to }));
  return runs(one).some((a) => runs(two).some((b) => (['x', 'y'] as const).some((along) => {
    const across = along === 'x' ? 'y' : 'x';
    if (a.from[across] !== a.to[across] || b.from[across] !== b.to[across] || Math.abs(a.from[across] - b.from[across]) >= 2) return false;
    const end = Math.min(Math.max(a.from[along], a.to[along]), Math.max(b.from[along], b.to[along]));
    return end - Math.max(Math.min(a.from[along], a.to[along]), Math.min(b.from[along], b.to[along])) > 8;
  })));
}

describe('layoutMap', () => {
  it('stores nothing: the same graph is drawn the same way twice', async () => {
    const [first, second] = [await drawn(nested), await drawn(nested)];
    expect(second.flow).toEqual(first.flow);
  });

  // Job: contract: dydo 4.0.0 C11 (the order comes from relations and createdAt only, never from the order Linear answers in)
  it('draws the same graph alike in whatever order its tickets and relations come, ties included', async () => {
    // All opened at one moment. R starts two chains of the same length, on the top level and inside P, and X1 and X2 block across.
    const chains = (at: string, parentId: string | null) => ({
      issues: ['R', 'a1', 'a2', 'b1', 'b2', 'lone'].map((id) => makeIssue(at + id, { parentId })),
      links: [['R', 'a1'], ['a1', 'a2'], ['R', 'b1'], ['b1', 'b2']].map(([from, to]) => blocks(`${at}${String(from)}`, `${at}${String(to)}`)),
    });
    const [top, inner] = [chains('', null), chains('P-', 'P')];
    const links = [...top.links, ...inner.links, blocks('X1', 'P-a1'), blocks('X2', 'P-b1'), blocks('P-lone', 'a1')];
    const graph = makeGraph([makeIssue('P'), ...top.issues, ...inner.issues], links, [makeIssue('X1'), makeIssue('X2')]);
    const one = await drawn(graph);
    const other = await drawn(makeGraph(graph.issues.toReversed(), graph.relations.toReversed(), graph.external.toReversed()));
    expect(other.flow).toEqual(one.flow);
    expect(one.at('a1').y).toBeLessThan(one.at('b1').y);
  });

  // Job: edge: a createdAt that is no time, which Linear never sends
  it('puts a ticket with an unreadable time last, and leaves the others in order', async () => {
    const { at } = await drawn(makeGraph([opened('D3', 3), makeIssue('odd', { createdAt: 'not a date' }), opened('D1', 1), opened('D2', 2)]));
    expect(['odd', 'D3', 'D2', 'D1'].sort((a, b) => at(a).x - at(b).x || at(a).y - at(b).y)).toEqual(['D1', 'D2', 'D3', 'odd']);
  });

  it('holds sub-issues inside their plate, below its header, and no two cards overlap', async () => {
    const { flow, at } = await drawn(nested);
    for (const node of flow.nodes) {
      if (node.parentId !== undefined) {
        const [plate, child] = [at(node.parentId), at(node.id)];
        expect([child.x > plate.x, child.y > plate.y + 96, child.right < plate.right, child.bottom < plate.bottom]).toEqual([true, true, true, true]);
      }
      for (const other of flow.nodes.filter((sibling) => sibling.parentId === node.parentId && sibling.id !== node.id)) {
        const [a, b] = [at(node.id), at(other.id)];
        expect(a.right <= b.x || b.right <= a.x || a.bottom <= b.y || b.bottom <= a.y).toBe(true);
      }
    }
  });

  it.each([
    ['nested cards', nested],
    ['a card below another in one column', makeGraph(besideTheChain, past)],
    ['a card below a wide one in one column', makeGraph([...besideTheChain, ...wide], past)],
    ['two pairs across two cards', makeGraph(sideBySide, [blocks('A', 'C'), blocks('B', 'D'), blocks('A', 'E')])],
    ['a card that blocks its own child', makeGraph(own, [blocks('P', 'A'), blocks('B', 'X')])],
    ['cards of different heights', makeGraph(sideBySide.map((issue) => (['A', 'S', 'D'].includes(issue.id) ? { ...issue, work: running } : issue)), [blocks('A', 'C'), blocks('B', 'D'), blocks('A', 'S')])],
    ['two cards that block one, across two cards', makeGraph(sideBySide, [blocks('B', 'D'), blocks('A', 'C'), blocks('B', 'C')])],
    ['two cards that block one, inside a card', makeGraph(trunk, shared)],
    ['many lines between two cards of the chain', fan],
    ['the same, with links that leave and enter', makeGraph(trunk, [...shared, blocks('A', 'Y'), blocks('X', 'D')])],
  ])('routes an edge at right angles from its blocker to what it blocks, clear of every other card and of links it has no ticket in common with: %s', async (_, graph) => {
    const { flow, at } = await drawn(graph);
    expect(flow.edges).toHaveLength(graph.relations.length);
    for (const edge of flow.edges) {
      const points = edge.data?.points ?? [];
      const strangers = flow.edges.filter((other) => ![other.source, other.target].some((id) => id === edge.source || id === edge.target));
      expect(strangers.filter(({ data }) => shareAStretch(points, data?.points ?? []) || meet(points, data?.points ?? [])).map((other) => other.id)).toEqual([]);
      const [source, target] = [at(edge.source), at(edge.target)];
      expect(points[0]).toEqual({ x: source.right, y: expect.any(Number) as number });
      expect(points.at(-1)).toEqual({ x: target.x, y: expect.any(Number) as number });
      const end = points.at(-1)?.y ?? NaN;
      expect(end > target.y && end < target.bottom).toBe(true);
      points.slice(1).forEach((point, index) => {
        const from = points[index] ?? point;
        expect(point.x === from.x || point.y === from.y).toBe(true);
        // An edge runs through the cards that hold its ends, and no other.
        const holds = (id: string, end: string): boolean => {
          const plate = flow.nodes.find((node) => node.id === end)?.parentId;
          return plate !== undefined && (plate === id || holds(id, plate));
        };
        for (const card of flow.nodes.filter(({ id }) => !holds(id, edge.source) && !holds(id, edge.target)).map((node) => at(node.id))) {
          const through = Math.max(from.x, point.x) > card.x && Math.min(from.x, point.x) < card.right && Math.max(from.y, point.y) > card.y && Math.min(from.y, point.y) < card.bottom;
          expect(through).toBe(false);
        }
      });
    }
  });

  it('keeps the chain level whichever of its links comes first, one from inside a card of it included', async () => {
    const issues = [opened('P', 1), opened('Q', 2, 'P'), opened('B', 3, 'P'), opened('D', 4, 'P'), opened('q', 5, 'Q')];
    const links = [blocks('q', 'B'), blocks('Q', 'D'), blocks('Q', 'B')];
    for (const order of [links, links.toReversed()]) {
      const { at } = await drawn(makeGraph(issues, order));
      expect(at('B').y).toBe(at('Q').y);
    }
  });

  it('gives a card and a plate header room for the rows they show', async () => {
    const work = { now: [{ identifier: 'T-1', title: 'Build it' }], verdict: 'PASS T-2', quiet: false };
    const { at } = await drawn(makeGraph([{ ...opened('P', 1), work }, opened('A', 2, 'P'), { ...opened('X', 3), work }]));
    expect([at('A').bottom - at('A').y, at('X').bottom - at('X').y, at('A').y - at('P').y]).toEqual([96, 140, 140 + 34]);
  });

  it('keeps a blocker left when a related link points the other way', async () => {
    const { at } = await drawn(makeGraph([opened('A', 1), opened('B', 2)], [related('B', 'A'), blocks('A', 'B')]), true);
    expect(at('A').right).toBeLessThan(at('B').x);
  });
});

describe('createElk', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('starts ELK in a Web Worker', () => {
    const started: unknown[] = [];
    vi.stubGlobal(
      'Worker',
      class {
        constructor(url: unknown) {
          started.push(url);
        }
        postMessage(): void {}
        terminate(): void {}
      },
    );
    createElk();
    expect(started).toHaveLength(1);
    expect(String(started[0])).toContain('elk-worker');
  });
});

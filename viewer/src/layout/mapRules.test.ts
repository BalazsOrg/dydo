import { describe, expect, it } from 'vitest';
import type { Graph, Relation } from '../api/types';
import { blocks, makeGraph, related } from '../graph/testIssues';
import { drawn, opened, type Corner, type Point } from './testMap';

type Drawn = Awaited<ReturnType<typeof drawn>>;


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

const routeOf = ({ flow }: Drawn, id: string): Point[] => flow.edges.find((edge) => edge.id === id)?.data?.points ?? [];

/** The straight runs of a route, each as the box it covers. */
const runsOf = (points: Point[]): Corner[] =>
  points.slice(1).map((to, index) => {
    const from = points[index] ?? to;
    return { x: Math.min(from.x, to.x), right: Math.max(from.x, to.x), y: Math.min(from.y, to.y), bottom: Math.max(from.y, to.y) };
  });

describe('lines', () => {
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

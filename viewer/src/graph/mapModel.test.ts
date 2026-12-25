import { describe, expect, it } from 'vitest';
import type { Graph } from '../api/types';
import { buildMapModel, NO_SIGNALS, type MapModel } from './mapModel';
import { blocks, makeGraph, makeIssue, related } from './testIssues';

const expanded = { collapsed: new Set<string>(), showRelated: false };

// parent P holds A and B; B holds C (a plate inside a plate); X stands alone.
const tree = [
  makeIssue('P', { type: 'started' }),
  makeIssue('A', { parentId: 'P', type: 'completed' }),
  makeIssue('B', { parentId: 'P' }),
  makeIssue('C', { parentId: 'B' }),
  makeIssue('X'),
];

function kinds(model: MapModel): Record<string, string> {
  return Object.fromEntries(model.nodes.map((node) => [node.id, `${node.kind}${node.parentId === null ? '' : `<${node.parentId}`}`]));
}

describe('buildMapModel plates', () => {
  it('makes a parent with sub-issues a plate holding them, nested plates included', () => {
    expect(kinds(buildMapModel(makeGraph(tree), expanded))).toEqual({ P: 'plate', A: 'issue<P', B: 'plate<P', C: 'issue<B', X: 'issue' });
  });

  it('lists every parent before its children', () => {
    const order = buildMapModel(makeGraph([...tree].reverse()), expanded).nodes.map((node) => node.id);
    expect(order.indexOf('P')).toBeLessThan(order.indexOf('B'));
    expect(order.indexOf('B')).toBeLessThan(order.indexOf('C'));
  });

  it('draws an issue whose parent is outside the Project at top level', () => {
    const model = buildMapModel(makeGraph([makeIssue('A', { parentId: 'elsewhere' })]), expanded);
    expect(kinds(model)).toEqual({ A: 'issue' });
  });

  it('counts sub-issues at any depth', () => {
    const model = buildMapModel(makeGraph(tree), expanded);
    expect(model.nodes.find((node) => node.id === 'P')?.descendants).toBe(3);
  });

  it('hides the sub-issues of a collapsed plate and keeps its header', () => {
    const model = buildMapModel(makeGraph(tree), { collapsed: new Set(['P']), showRelated: false });
    expect(kinds(model)).toEqual({ P: 'plate', X: 'issue' });
    expect(model.nodes[0]?.collapsed).toBe(true);
  });

  it('ignores a collapse request for an issue without sub-issues', () => {
    const model = buildMapModel(makeGraph(tree), { collapsed: new Set(['X']), showRelated: false });
    expect(model.nodes.find((node) => node.id === 'X')?.collapsed).toBe(false);
  });

  it('carries the pickable and closed flags', () => {
    const model = buildMapModel(makeGraph(tree), expanded);
    const flags = Object.fromEntries(model.nodes.map((node) => [node.id, [node.pickable, node.closed]]));
    expect(flags).toEqual({ P: [false, false], A: [false, true], B: [true, false], C: [true, false], X: [true, false] });
  });
});

describe('buildMapModel signals (dydo 4.0.0 S19)', () => {
  const should = [{ name: 'should', color: '#F5A623' }];
  const quiet = { now: [], verdict: null, quiet: true };
  const signals = (graph: Graph, collapsed: string[] = []) =>
    Object.fromEntries(
      buildMapModel(graph, { collapsed: new Set(collapsed), showRelated: false }).nodes.map(({ id, signals: { shoulds, blockers, quiet: silent } }) => [
        id,
        [shoulds, blockers.map((issue) => issue.id).join(), silent.map((issue) => issue.id).join()],
      ]),
    );

  it('counts the open shoulds under a card at any depth, not itself or a closed one', () => {
    const graph = makeGraph([
      makeIssue('P', { labels: should }),
      makeIssue('A', { parentId: 'P', labels: should }),
      makeIssue('B', { parentId: 'P', labels: should, type: 'completed' }),
      makeIssue('C', { parentId: 'A', labels: should, type: 'backlog' }),
    ]);
    expect(signals(graph)).toEqual({ P: [2, '', ''], A: [1, '', ''], B: [0, '', ''], C: [0, '', ''] });
  });

  it('names the open blockers of a card that sit outside the card holding it', () => {
    // In P, A blocks B. From outside, X and the external E block B, D is a closed blocker, and P blocks its own C. S blocks P itself.
    const graph = makeGraph(
      [makeIssue('P'), ...['A', 'B', 'C'].map((id) => makeIssue(id, { parentId: 'P' })), makeIssue('X'), makeIssue('D', { type: 'completed' }), makeIssue('S')],
      [blocks('A', 'B'), blocks('X', 'B'), blocks('E', 'B'), blocks('D', 'B'), blocks('P', 'C'), blocks('S', 'P'), related('X', 'A')],
      [makeIssue('E', { project: null })],
    );
    const none = [0, '', ''];
    expect(signals(graph)).toEqual({ P: none, A: none, B: [0, 'X,E', ''], C: none, X: none, D: none, S: none, E: none });
    // Collapsed into P, that same block joins P with X on the top level: one group.
    expect(signals(graph, ['P'])).toMatchObject({ P: none });
  });

  it('names an outside blocker once on the collapsed card that holds two tickets it blocks', () => {
    const graph = makeGraph(
      [makeIssue('Q'), makeIssue('P', { parentId: 'Q' }), makeIssue('A', { parentId: 'P' }), makeIssue('B', { parentId: 'P' }), makeIssue('Y')],
      [blocks('Y', 'A'), blocks('Y', 'B')],
    );
    expect(signals(graph, ['P'])['P']).toEqual([0, 'Y', '']);
  });

  it('marks a card whose own work or a sub-ticket\'s has gone quiet', () => {
    const graph = makeGraph([makeIssue('P'), makeIssue('A', { parentId: 'P' }), makeIssue('C', { parentId: 'A', type: 'started', work: quiet }), makeIssue('X', { work: quiet })]);
    expect(signals(graph)).toEqual({ P: [0, '', 'C'], A: [0, '', 'C'], C: [0, '', 'C'], X: [0, '', 'X'] });
  });
});

describe('buildMapModel edges', () => {
  it('draws blocks from blocker to blocked, muted when the blocker is closed', () => {
    const graph = makeGraph(tree, [blocks('X', 'C'), blocks('A', 'X')]);
    expect(buildMapModel(graph, expanded).edges).toEqual([
      { id: 'blocks:A->X', type: 'blocks', source: 'A', target: 'X', muted: true },
      { id: 'blocks:X->C', type: 'blocks', source: 'X', target: 'C', muted: false },
    ]);
  });

  it('hides related links until they are asked for', () => {
    const graph = makeGraph(tree, [related('X', 'A')]);
    expect(buildMapModel(graph, expanded).edges).toEqual([]);
    expect(buildMapModel(graph, { ...expanded, showRelated: true }).edges).toEqual([
      { id: 'related:X->A', type: 'related', source: 'X', target: 'A', muted: false },
    ]);
  });

  it('never mutes a related link, even from a closed issue', () => {
    const graph = makeGraph(tree, [related('A', 'X')]);
    expect(buildMapModel(graph, { ...expanded, showRelated: true }).edges).toEqual([
      { id: 'related:A->X', type: 'related', source: 'A', target: 'X', muted: false },
    ]);
  });

  it('re-anchors edges of hidden sub-issues to the outermost collapsed plate and merges duplicates', () => {
    const graph = makeGraph(tree, [blocks('X', 'C'), blocks('X', 'A'), blocks('C', 'A')]);
    const model = buildMapModel(graph, { collapsed: new Set(['P', 'B']), showRelated: false });
    expect(model.edges).toEqual([{ id: 'blocks:X->P', type: 'blocks', source: 'X', target: 'P', muted: false }]);
  });

  it.each([
    ['closed first', [blocks('A', 'X'), blocks('C', 'X')]],
    ['open first', [blocks('C', 'X'), blocks('A', 'X')]],
  ])('keeps a merged edge strong when any of its blockers is open (%s)', (_order, relations) => {
    const model = buildMapModel(makeGraph(tree, relations), { collapsed: new Set(['P']), showRelated: false });
    expect(model.edges).toEqual([{ id: 'blocks:P->X', type: 'blocks', source: 'P', target: 'X', muted: false }]);
  });

  it('mutes the edge from a closed external blocker and draws the blocker as a closed external node', () => {
    const outside = makeIssue('E', { type: 'completed', project: null });
    const model = buildMapModel(makeGraph(tree, [blocks('E', 'X')], [outside]), expanded);
    expect(model.edges).toEqual([{ id: 'blocks:E->X', type: 'blocks', source: 'E', target: 'X', muted: true }]);
    expect(model.nodes.find((node) => node.id === 'E')).toEqual({
      id: 'E',
      kind: 'external',
      issue: outside,
      parentId: null,
      pickable: false,
      closed: true,
      collapsed: false,
      descendants: 0,
      signals: NO_SIGNALS,
    });
  });

  it('shows an external issue only while one of its edges is visible', () => {
    const outside = makeIssue('E', { project: null, team: { id: 'team-2', key: 'U' } });
    const graph = makeGraph(tree, [related('E', 'X')], [outside]);
    expect(buildMapModel(graph, expanded).nodes.some((node) => node.id === 'E')).toBe(false);
    const shown = buildMapModel(graph, { ...expanded, showRelated: true }).nodes.find((node) => node.id === 'E');
    expect(shown).toMatchObject({ kind: 'external', parentId: null, pickable: false });
  });
});

describe('the columns of a level', () => {
  // Job: trap: DYD-4685 and DYD-4696, two forms of this step stopped the page on this shape for 26 seconds and longer. It
  // takes about a tenth of a second, against the runner's limit of 5 seconds.
  it('stand every late blocker of a long chain right before the first ticket it blocks, also behind a long side chain', () => {
    // Named so that the late blockers come last, as the newest: only then did the step go over the side chain again for each.
    const named = (letter: string, length: number) => Array.from({ length }, (_, index) => `${letter}${String(index).padStart(4, '0')}`);
    const [chain, side, late] = [named('a', 1200), named('b', 600), named('c', 600)];
    const inARow = (ids: string[]) => ids.slice(1).map((id, index) => blocks(ids[index] ?? '', id));
    const firstBlocked = (index: number) => 1198 - (index % 300);
    const intoTheChain = late.flatMap((id, index) => [blocks(side.at(-1) ?? '', id), blocks(id, chain[firstBlocked(index)] ?? ''), blocks(id, chain.at(-1) ?? '')]);
    const issues = [...chain, ...side, ...late].map((id) => makeIssue(id));
    const { levels } = buildMapModel(makeGraph(issues, [...inARow(chain), ...inARow(side), ...intoTheChain]), expanded);
    const columns = levels[0]?.order.mainline?.columns;
    expect(chain.map((id) => columns?.get(id))).toEqual(chain.map((_, index) => index));
    expect(late.map((id) => columns?.get(id))).toEqual(late.map((_, index) => firstBlocked(index) - 1));
  });

  // Job: trap: DYD-4726, a ticket gave up on more than 64 others behind it, and a piece that gains only as a whole stayed at
  // the start. Their lines then crossed the whole chain, and the map took up to minutes to draw or was not drawn at all.
  it.each([
    ['behind one ticket', [['hub', 27], ['row0-', 28]], 0],
    ['in rows of three behind one', [['hub', 25], ['row0-', 26], ['row1-', 27], ['row2-', 28]], 0],
    ['behind another such row', [['hub', 25], ['row0-', 26], ['second', 27], ['row1-', 28]], 0],
    ['all blocking the one before the end', [['row0-', 27], ['join', 28]], 0],
    ['which first come up to a row of ten that blocks the same ticket', [['hub', 26], ['row0-', 27], ['join', 28]], 10],
  ] as [string, [string, number][], number][])('stand 80 tickets off a chain of 30 right before its end, %s', (_, due, slow) => {
    const row = (name: string, length: number) => Array.from({ length }, (_id, index) => `${name}${String(index)}`);
    const inARow = (ids: string[]) => ids.slice(1).map((id, index) => blocks(ids[index] ?? '', id));
    const [chain, beside] = [row('chain', 30), row('slow', slow)];
    // A name that ends in a dash stands for 80 tickets.
    const steps = due.map(([name]) => (name.endsWith('-') ? row(name, 80) : [name]));
    const between = [...steps, ['chain29']].slice(1).flatMap((to, step) => {
      const from = steps[step] ?? [];
      return from.length === to.length ? to.map((id, index) => blocks(from[index] ?? '', id)) : from.flatMap((a) => to.map((b) => blocks(a, b)));
    });
    const links = [...inARow(chain), ...inARow(beside), ...beside.slice(-1).map((id) => blocks(id, 'join')), ...between];
    const { levels } = buildMapModel(makeGraph([...chain, ...beside, ...steps.flat()].map((id) => makeIssue(id)), links), expanded);
    const columns = levels[0]?.order.mainline?.columns;
    expect(steps.map((ids) => [...new Set(ids.map((id) => columns?.get(id)))])).toEqual(due.map(([, column]) => [column]));
  });
});

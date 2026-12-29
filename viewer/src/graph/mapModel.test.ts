import { describe, expect, it } from 'vitest';
import type { Graph } from '../api/types';
import { buildMapModel, waitsFor, type MapModel, type ViewOptions } from './mapModel';
import { blocks, makeGraph, makeIssue, related } from './testIssues';

const topOnly: ViewOptions = { at: null, expanded: new Set(), showRelated: false };
const expanded: ViewOptions = { ...topOnly, expanded: new Set(['P']) };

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
const nodeOf = (model: MapModel, id: string) => model.nodes.find((node) => node.id === id);

describe('buildMapModel levels (DYD-5204, points 3 and 4)', () => {
  it('opens on the tickets without a parent, each that holds others a plate', () => {
    const model = buildMapModel(makeGraph(tree), topOnly);
    expect(kinds(model)).toEqual({ P: 'plate', X: 'issue' });
    expect([nodeOf(model, 'P')?.expanded, nodeOf(model, 'X')?.expanded]).toEqual([false, null]);
  });

  it('expands a plate in place by one level only: a plate inside it stays closed, whatever is asked', () => {
    const model = buildMapModel(makeGraph([...tree].reverse()), { ...topOnly, expanded: new Set(['P', 'B', 'X']) });
    expect(kinds(model)).toEqual({ P: 'plate', A: 'issue<P', B: 'plate<P', X: 'issue' });
    expect([nodeOf(model, 'P')?.expanded, nodeOf(model, 'B')?.expanded]).toEqual([true, null]);
    expect(model.nodes.map((node) => node.id).indexOf('P')).toBeLessThan(model.nodes.map((node) => node.id).indexOf('B'));
  });

  it('gives a ticket a map of its own, at any depth, with what it is linked to elsewhere outside it', () => {
    const graph = makeGraph(tree, [blocks('X', 'C'), blocks('A', 'B'), blocks('C', 'P')]);
    const onP = buildMapModel(graph, { ...topOnly, at: 'P' });
    expect(kinds(onP)).toEqual({ A: 'issue', B: 'plate', X: 'external' });
    expect(onP.edges.map(({ id }) => id)).toEqual(['blocks:A->B', 'blocks:X->B']);
    const onB = buildMapModel(graph, { ...topOnly, at: 'B' });
    expect(kinds(onB)).toEqual({ C: 'issue', X: 'external' });
  });

  it('says where an outside ticket stands: the ticket that holds it, or its Project', () => {
    const graph = makeGraph([...tree, makeIssue('O', { parentId: 'P' })], [blocks('O', 'X'), blocks('C', 'X'), blocks('E', 'X'), blocks('N', 'X')], [makeIssue('E', { project: { id: 'p2', name: 'Two' } }), makeIssue('N', { project: null })]);
    const inX = { ...graph, issues: [...graph.issues, makeIssue('x', { parentId: 'X' })], relations: graph.relations.map((relation) => ({ ...relation, to: 'x' })) };
    const model = buildMapModel(inX, { ...topOnly, at: 'X' });
    expect(['O', 'C', 'E', 'N'].map((id) => nodeOf(model, id)?.place)).toEqual(['T-P Issue P', 'T-B Issue B', 'Two', 'No project']);
  });

  it('draws an issue whose parent is outside the Project at top level', () => {
    expect(kinds(buildMapModel(makeGraph([makeIssue('A', { parentId: 'elsewhere' })]), topOnly))).toEqual({ A: 'issue' });
  });

  // Job: trap: DYD-5262, a blocking link between a ticket and one inside it was on no map at all
  it('draws no arrow between a ticket and one inside it, but names each blocking link where either stands', () => {
    // C, in B in P, and B itself block P; P blocks A2, which blocks it back. X is linked to nothing.
    const open = [...tree, makeIssue('A2', { parentId: 'P' })];
    const graph = makeGraph(open, [blocks('C', 'P'), blocks('B', 'P'), blocks('P', 'A2'), blocks('A2', 'P'), blocks('P', 'A')]);
    const signs = (view: ViewOptions) =>
      Object.fromEntries(buildMapModel(graph, view).nodes.map(({ id, signals }) => [id, [signals.blockers, signals.blocks].map((named) => named.map((issue) => issue.id).sort().join())]));
    const inP = { A: ['', ''], A2: ['P', 'P'], B: ['', 'P'] };
    expect(signs(topOnly)).toEqual({ P: ['A2,B,C', ''], X: ['', ''] });
    expect(signs(expanded)).toEqual({ P: ['A2,B,C', ''], ...inP, X: ['', ''] });
    expect(signs({ ...topOnly, at: 'P' })).toEqual(inP);
    expect(signs({ ...topOnly, at: 'B' })).toEqual({ C: ['', 'P'] });
    expect([topOnly, expanded, { ...topOnly, at: 'P' }].flatMap((view) => buildMapModel(graph, view).edges)).toEqual([]);
  });

  it('carries the pickable and closed flags', () => {
    const model = buildMapModel(makeGraph(tree), expanded);
    const flags = Object.fromEntries(model.nodes.map((node) => [node.id, [node.pickable, node.closed]]));
    expect(flags).toEqual({ P: [false, false], A: [false, true], B: [true, false], X: [true, false] });
  });
});

describe('the order within a day (DYD-5204, point 2)', () => {
  it('has what moves first, then what waits, then what is closed, each oldest first', () => {
    const at = (hour: number) => ({ createdAt: `2026-12-01T1${String(hour)}:00:00` });
    const issues = [makeIssue('done', { type: 'completed', ...at(1) }), makeIssue('todo', at(2)), makeIssue('later', { type: 'backlog', ...at(3) }), makeIssue('runs', { type: 'started', ...at(4) })];
    const [level] = buildMapModel(makeGraph(issues), topOnly).levels;
    expect(level?.order.rest.map(({ ids, loose }) => [ids, loose])).toEqual([[['runs', 'todo', 'later', 'done'], true]]);
  });
});

describe('waitsFor', () => {
  it('names the open tickets a map waits for: those that block its ticket, and those outside that block one above it', () => {
    const graph = makeGraph([...tree, makeIssue('D', { type: 'completed' })], [blocks('X', 'P'), blocks('E', 'B'), blocks('D', 'B'), blocks('C', 'B'), blocks('A', 'C')], [makeIssue('E', { project: null })]);
    expect(waitsFor(graph, 'B').map(({ id }) => id)).toEqual(['C', 'E', 'X']);
    // What blocks P from inside holds up P alone, and a ticket can wait for the one around it.
    const inside = makeGraph(tree, [blocks('C', 'P'), blocks('P', 'B')]);
    expect([waitsFor(inside, 'P'), waitsFor(inside, 'B')].map((named) => named.map(({ id }) => id))).toEqual([['C'], ['P']]);
  });
});

describe('buildMapModel signals (dydo 4.0.0 S19)', () => {
  const should = [{ name: 'should', color: '#F5A623' }];
  const quiet = { now: [], verdict: null, quiet: true };
  const signals = (graph: Graph, view: ViewOptions = expanded) =>
    Object.fromEntries(
      buildMapModel(graph, view).nodes.map(({ id, signals: { shoulds, blockers, quiet: silent } }) => [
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
    expect(signals(graph)).toEqual({ P: [2, '', ''], A: [1, '', ''], B: [0, '', ''] });
  });

  it('names the open blockers of a card that sit outside the card holding it', () => {
    // In P, A blocks B. From outside, X and the external E block B, D is a closed blocker, and P blocks its own C. S blocks P itself.
    const graph = makeGraph(
      [makeIssue('P'), ...['A', 'B', 'C'].map((id) => makeIssue(id, { parentId: 'P' })), makeIssue('X'), makeIssue('D', { type: 'completed' }), makeIssue('S')],
      [blocks('A', 'B'), blocks('X', 'B'), blocks('E', 'B'), blocks('D', 'B'), blocks('P', 'C'), blocks('S', 'P'), related('X', 'A')],
      [makeIssue('E', { project: null })],
    );
    const none = [0, '', ''];
    expect(signals(graph)).toEqual({ P: none, A: none, B: [0, 'X,E', ''], C: [0, 'P', ''], X: none, D: none, S: none, E: none });
    // Collapsed into P, that same block joins P with X on the top level: one group.
    expect(signals(graph, topOnly)).toMatchObject({ P: none });
  });

  it('marks a card whose own work or a sub-ticket\'s has gone quiet', () => {
    const graph = makeGraph([makeIssue('P'), makeIssue('A', { parentId: 'P' }), makeIssue('C', { parentId: 'A', type: 'started', work: quiet }), makeIssue('X', { work: quiet })]);
    expect(signals(graph)).toEqual({ P: [0, '', 'C'], A: [0, '', 'C'], X: [0, '', 'X'] });
  });
});

describe('buildMapModel edges', () => {
  it('draws blocks from blocker to blocked, muted when the blocker is closed', () => {
    const graph = makeGraph(tree, [blocks('X', 'C'), blocks('A', 'X')]);
    expect(buildMapModel(graph, expanded).edges).toEqual([
      { id: 'blocks:A->X', type: 'blocks', source: 'A', target: 'X', muted: true },
      { id: 'blocks:X->B', type: 'blocks', source: 'X', target: 'B', muted: false },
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

  it('re-anchors edges of hidden sub-issues to the card that holds them and merges duplicates', () => {
    const graph = makeGraph(tree, [blocks('X', 'C'), blocks('X', 'A'), blocks('C', 'A')]);
    const model = buildMapModel(graph, topOnly);
    expect(model.edges).toEqual([{ id: 'blocks:X->P', type: 'blocks', source: 'X', target: 'P', muted: false }]);
  });

  it.each([
    ['closed first', [blocks('A', 'X'), blocks('C', 'X')]],
    ['open first', [blocks('C', 'X'), blocks('A', 'X')]],
  ])('keeps a merged edge strong when any of its blockers is open (%s)', (_order, relations) => {
    const model = buildMapModel(makeGraph(tree, relations), topOnly);
    expect(model.edges).toEqual([{ id: 'blocks:P->X', type: 'blocks', source: 'P', target: 'X', muted: false }]);
  });

  // Job: contract: DYD-5204, point 7 (old closed tickets stay out of the way, and a blocker out of view leaves a small sign)
  it('names a closed blocker from outside on the card it blocked, and does not draw it', () => {
    const outside = makeIssue('E', { type: 'completed', project: null });
    const old = { identifier: 'T-9', title: 'Closed long ago' };
    const issues = tree.map((issue) => (issue.id === 'B' ? { ...issue, closedBlockers: [old] } : issue));
    const graph = makeGraph(issues, [blocks('E', 'X'), blocks('E', 'B'), blocks('X', 'E')], [outside]);
    const signs = (view: ViewOptions) => Object.fromEntries(buildMapModel(graph, view).nodes.map(({ id, signals }) => [id, signals.passed.map(({ identifier }) => identifier).join()]));
    // A folded card keeps what its sub-tickets waited for to itself.
    expect(signs(topOnly)).toEqual({ P: '', X: 'T-E' });
    expect(signs(expanded)).toEqual({ P: '', A: '', B: 'T-9,T-E', X: 'T-E' });
    expect(buildMapModel(graph, topOnly).edges).toEqual([]);
    // On a ticket's own map a closed ticket of the same Project is as much outside.
    const within = buildMapModel(makeGraph(tree, [blocks('A', 'C')]), { ...topOnly, at: 'B' });
    expect(within.nodes.map(({ id, signals }) => [id, signals.passed.map((part) => part.identifier)])).toEqual([['C', ['T-A']]]);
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

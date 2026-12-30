import { describe, expect, it } from 'vitest';
import type { StateType } from '../api/types';
import { insideOf, projectTotals } from './inside';
import { makeGraph, makeIssue } from './testIssues';

const review = { name: 'In Review', type: 'started', color: '#0f783c' } as const;

/** P, in this state of Linear's, holds one ticket for each word; the last holds nothing. */
const holding = (own: StateType, ...inside: (StateType | 'review')[]) =>
  makeGraph([
    makeIssue('P', { type: own }),
    ...inside.map((type, index) => makeIssue(`c${String(index)}`, type === 'review' ? { parentId: 'P', state: review } : { parentId: 'P', type })),
  ]);
const stateOf = (graph: ReturnType<typeof makeGraph>) => insideOf(graph).get('P')?.state.name;

describe('insideOf (DYD-5204, points 5 and 6)', () => {
  it('counts what is inside at any depth, with the closed ones the map leaves out', () => {
    const graph = makeGraph([
      makeIssue('P', { closedInside: 4 }),
      makeIssue('A', { parentId: 'P', type: 'completed', closedInside: 2 }),
      makeIssue('B', { parentId: 'A', type: 'canceled' }),
      makeIssue('C', { parentId: 'P', state: review }),
      makeIssue('D', { parentId: 'P', type: 'backlog' }),
      makeIssue('X', { type: 'started' }),
    ]);
    expect(insideOf(graph).get('P')).toMatchObject({ closed: 8, review: 1, running: 0, waiting: 1, total: 10 });
    expect([...insideOf(graph).keys()].sort()).toEqual(['A', 'P']);
  });

  // SurveyBoardTests.AClosedTicket_CountsAsMoving_WhileWorkInsideItMoves has the same tickets, by the same numbers.
  it('counts a closed ticket as moving while work inside it moves, as the board does', () => {
    const under = (parentId: string, id: string, type: StateType | 'review') => makeIssue(id, type === 'review' ? { parentId, state: review } : { parentId, type });
    const graph = makeGraph([
      makeIssue('1'), ...['2', '3', '4', '5', '6', '7'].map((id) => under('1', id, 'unstarted')), under('1', '8', 'canceled'), under('1', '9', 'completed'), under('9', '10', 'started'),
      { ...makeIssue('11'), closedInside: 2 }, under('11', '12', 'canceled'), under('12', '13', 'review'),
    ]);
    expect(insideOf(graph).get('1')).toMatchObject({ closed: 1, review: 0, running: 2, waiting: 6, total: 9 });
    expect(insideOf(graph).get('11')).toMatchObject({ closed: 2, review: 2, running: 0, waiting: 0, total: 4 });
  });

  it.each([
    ['backlog', ['started', 'completed'], 'In Progress'],
    ['completed', ['started'], 'In Progress'],
    ['backlog', ['review', 'started'], 'In Progress'],
    ['unstarted', ['review', 'backlog'], 'In Review'],
    ['started', ['review'], 'In Progress'],
    ['started', ['completed'], 'In Progress'],
    ['backlog', ['completed'], 'Backlog'],
    ['completed', ['backlog'], 'Done'],
  ] as [StateType, (StateType | 'review')[], string][])('shows a ticket that Linear has as %s over %j as %s', (own, inside, shown) => {
    expect(stateOf(holding(own, ...inside))).toBe(shown);
  });

  it('passes what moves up through every ticket above it, and counts each as its card shows it', () => {
    const graph = makeGraph([makeIssue('P'), makeIssue('A', { parentId: 'P', type: 'backlog' }), makeIssue('B', { parentId: 'A', type: 'started' })]);
    expect(insideOf(graph).get('P')).toMatchObject({ running: 2, waiting: 0, state: { name: 'In Progress' } });
    expect(projectTotals(graph)).toEqual({ closed: 0, review: 0, running: 3, waiting: 0 });
  });
});

import { act, fireEvent, screen, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, expect, it } from 'vitest';
import { blocks, makeGraph, makeIssue } from '../../graph/testIssues';
import { card, json, mapShown, open, restoreAppApi, served, stubAppApi } from '../appTestKit';

beforeEach(stubAppApi);
afterEach(restoreAppApi);

const project = '?team=team-1&project=project-1';
const elsewhere = { id: 'project-2', name: 'Two' };
const refresh = () => fireEvent.click(screen.getByRole('button', { name: 'Refresh' }));

it('trap: DYD-5448 | the bar counts a started Review as review without changing the displayed Linear state', async () => {
  const labels = [{ name: 'Review', color: '#808080' }];
  served.graph = () => json(makeGraph([
    makeIssue('X'), makeIssue('P'), makeIssue('R', { type: 'started', parentId: 'P', labels }),
    makeIssue('W', { parentId: 'P', labels }), makeIssue('C', { type: 'completed', parentId: 'P', labels }),
  ]));
  open(project);
  await mapShown();

  expect(screen.getByRole('img', { name: '3 inside: 1 closed, 1 in review, 1 not started' })).toBeTruthy();
  expect(screen.getByText('2 in review, 2 not started')).toBeTruthy();
  expect(card('T-P')?.textContent).toContain('In Progress');
});

it('trap: DYD-4462 | a child in another Project moves its parent and appears on the parent’s map', async () => {
  const child = makeIssue('E', { type: 'started', parentId: 'P', project: elsewhere });
  served.graph = () => json(makeGraph([makeIssue('P'), makeIssue('X')], [], [child]));
  open(project);
  await mapShown();

  expect(card('T-P')?.className).toContain('started');
  expect(screen.getByRole('img', { name: '1 inside: 1 in progress' })).toBeTruthy();
  expect(screen.getByText('1 in progress, 1 not started')).toBeTruthy();
  expect(card('T-E')).toBeNull();
  fireEvent.click(card('T-P')!);
  await waitFor(() => expect(card('T-E')?.textContent).toContain('Two'));
});

it('trap: DYD-5291 | Back drops departed tickets from a fresh Project’s address and keeps surviving ones', async () => {
  const kept = [makeIssue('X'), makeIssue('Y', { parentId: 'X' })];
  served.graph = () => json(makeGraph([...kept, makeIssue('P'), makeIssue('A', { parentId: 'P' }), makeIssue('B', { parentId: 'A' })]));
  open(`${project}&at=P&focus=A&expanded=P&expanded=X`);
  await waitFor(() => expect(card('T-A')).not.toBeNull());
  fireEvent.click(card('T-A')!);
  await waitFor(() => expect(card('T-B')).not.toBeNull());
  served.graph = () => json(makeGraph(kept));
  refresh();
  await mapShown();

  const popped = new Promise((resolve) => window.addEventListener('popstate', resolve, { once: true }));
  await act(async () => { window.history.back(); await popped; });
  expect(window.location.search).toBe(`${project}&expanded=X`);
  expect(card('T-Y')).not.toBeNull();
});

it('trap: DYD-5047 | refresh counts a renamed outside Project, a move or a changed identifier once each', async () => {
  const target = makeIssue('X');
  const blocker = makeIssue('E', { assignee: 'Ada' });
  const links = [blocks('E', 'X')];
  const outside = (name: string) => makeGraph([target], links, [{ ...blocker, project: { ...elsewhere, name } }]);
  served.graph = () => json(outside('Two'));
  open(project);
  await mapShown();
  expect(card('T-E')?.textContent).toContain('Two');

  for (const [graph, key, text] of [
    [outside('Other'), 'T-E', 'Other'],
    [makeGraph([target, blocker], links), 'T-E', 'Ada'],
    [makeGraph([target], links, [{ ...blocker, project: null }]), 'T-E', 'No project'],
    [makeGraph([target], links, [{ ...blocker, project: null, identifier: 'U-9' }]), 'U-9', 'No project'],
  ] as const) {
    served.graph = () => json(graph);
    await waitFor(() => expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Refresh' }).disabled).toBe(false));
    refresh();
    await waitFor(() => expect(card(key)?.textContent).toContain(text));
    expect(screen.getByRole('status').textContent).toBe('1 changed');
  }
});

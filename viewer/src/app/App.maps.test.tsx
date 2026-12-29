import { act, fireEvent, screen, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { blocks, makeGraph, makeIssue } from '../graph/testIssues';
import { card, json, mapShown, open, restoreAppApi, served, stubAppApi } from './appTestKit';

vi.mock('@xyflow/react', async (original) => (await import('./recordingFlow')).recordingReactFlow(original));

beforeEach(stubAppApi);
afterEach(restoreAppApi);

describe('App maps inside maps (DYD-5204, point 3)', () => {
  // P holds A, which holds D, which holds the leaf L; X blocks L.
  const deep = makeGraph([makeIssue('P'), makeIssue('A', { parentId: 'P' }), makeIssue('D', { parentId: 'A' }), makeIssue('L', { parentId: 'D' }), makeIssue('X')], [blocks('X', 'L')]);
  const at = () => new URLSearchParams(window.location.search).get('at');
  const path = () => [...screen.getByRole('navigation', { name: 'Path' }).querySelectorAll('li')].map((step) => step.textContent);

  beforeEach(() => {
    served.graph = () => json(deep);
  });

  it('opens a ticket\'s own map from its card, at any depth, and comes back by Back or by the path', async () => {
    open('?team=team-1&project=project-1');
    await mapShown();
    fireEvent.click(card('T-P')!);
    await waitFor(() => expect(card('T-A')).not.toBeNull());
    expect([at(), card('T-P'), card('T-X')?.className]).toEqual(['P', null, 'external-card']);
    fireEvent.click(screen.getByRole('button', { name: 'Issue A' }));
    await waitFor(() => expect(card('T-D')).not.toBeNull());
    expect(path()).toEqual(['Project One', 'Issue P', 'Issue A']);

    act(() => window.history.back());
    await waitFor(() => expect(card('T-A')).not.toBeNull());
    expect(at()).toBe('P');
    fireEvent.click(screen.getByRole('button', { name: 'Project One' }));
    await waitFor(() => expect(card('T-P')?.className).toContain('selected'));
    expect(at()).toBeNull();
  });

  it('restores the map a link names, and opens the Project\'s for a ticket it does not have', async () => {
    const { unmount } = open('?team=team-1&project=project-1&at=D');
    await waitFor(() => expect(card('T-L')).not.toBeNull());
    expect(path()).toEqual(['Project One', 'Issue P', 'Issue A', 'Issue D']);
    unmount();
    open('?team=team-1&project=project-1&at=gone');
    await waitFor(() => expect(card('T-P')).not.toBeNull());
    expect([path(), at()]).toEqual([['Project One'], null]);
  });

  // Job: trap: DYD-5280, an address copied after a refresh still named tickets that had left the Project
  it('drops from the address what a fresh read no longer has, and nothing else', async () => {
    const wide = makeGraph([...deep.issues, makeIssue('Q'), makeIssue('q', { parentId: 'Q' }), makeIssue('A2', { parentId: 'P' })], [...deep.relations, blocks('E', 'D')], [makeIssue('E', { project: null })]);
    served.graph = () => json(wide);
    open('?team=team-1&project=project-1&at=P&focus=A2&expanded=A&expanded=Q');
    await waitFor(() => expect(card('T-A2')).not.toBeNull());
    expect(window.location.search).toBe('?team=team-1&project=project-1&at=P&focus=A2&expanded=A&expanded=Q');

    served.graph = () => json({ ...wide, issues: wide.issues.filter(({ id }) => !['A2', 'Q', 'q'].includes(id)) });
    fireEvent.click(screen.getByRole('button', { name: 'Refresh' }));
    await waitFor(() => expect(window.location.search).toBe('?team=team-1&project=project-1&at=P&expanded=A'));
  });

  it('keeps the focus on a ticket outside the Project through a fresh read', async () => {
    served.graph = () => json(makeGraph([makeIssue('X')], [blocks('E', 'X')], [makeIssue('E', { project: null })]));
    open('?team=team-1&project=project-1&focus=E');
    await waitFor(() => expect(card('T-E')?.className).toContain('selected'));
    expect(window.location.search).toBe('?team=team-1&project=project-1&focus=E');
  });

  it('goes to an outside ticket where its card stands in the Project', async () => {
    open('?team=team-1&project=project-1&at=D');
    await waitFor(() => expect(card('T-L')).not.toBeNull());
    fireEvent.click(card('T-X')!);
    await waitFor(() => expect(card('T-P')).not.toBeNull());
    expect(window.location.search).toBe('?team=team-1&project=project-1&focus=X');
  });

  // Job: trap: DYD-5262, the head of a ticket's own map kept quiet about what blocks the ticket from inside
  it('names in the head what the ticket waits for, inside it too, three by name and the rest as a number', async () => {
    const inside = ['A', 'B', 'C', 'D'].map((id) => makeIssue(id, { parentId: 'P' }));
    served.graph = () => json(makeGraph([makeIssue('P'), ...inside.toReversed(), makeIssue('X')], inside.map(({ id }) => blocks(id, 'P'))));
    open('?team=team-1&project=project-1&at=P');
    await waitFor(() => expect(card('T-A')).not.toBeNull());
    expect(screen.getByText('waits for T-A, T-B, T-C +1').getAttribute('title')).toContain('T-D Issue D');
    expect(card('T-A')?.textContent).toContain('blocks T-P');
  });

  it('says why a map is empty when all of its work closed long ago', async () => {
    served.graph = () => json(makeGraph([makeIssue('P', { closedInside: 2 }), makeIssue('X')]));
    open('?team=team-1&project=project-1');
    await mapShown();
    fireEvent.click(card('T-P')!);
    expect(await screen.findByText(/Everything inside this ticket is closed/)).toBeTruthy();
    expect(screen.getByRole('img', { name: '2 inside: 2 closed' })).toBeTruthy();
  });
});

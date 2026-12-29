import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import type { ELK as ElkApi } from 'elkjs/lib/elk-api';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { blocks, makeGraph, makeIssue } from '../graph/testIssues';
import { App } from './App';
import { card, chooseProject, fitBy, graphOne, graphTwoNested, holdFrames, json, listed, mapShown, open, restoreAppApi, runFrames, served, stubAppApi } from './appTestKit';
import { flow } from './recordingFlow';

vi.mock('@xyflow/react', async (original) => (await import('./recordingFlow')).recordingReactFlow(original));

beforeEach(stubAppApi);
afterEach(restoreAppApi);

describe('App selectors and URL state', () => {
  it('asks for a team first, then lists its Projects and writes both into the URL', async () => {
    open('');
    expect(await screen.findByText('Choose a team to list its Projects.')).toBeTruthy();
    const teamSelect = screen.getByRole('combobox');
    await screen.findByRole('option', { name: 'Team One (T)' });
    fireEvent.change(teamSelect, { target: { value: 'team-1' } });
    expect(window.location.search).toBe('?team=team-1');
    await listed('Project One');
    chooseProject('Project One');
    expect(window.location.search).toBe('?team=team-1&project=project-1');
    await mapShown();
    expect(screen.getByText('1 in progress, 2 not started')).toBeTruthy();
  });

  it('prompts for a Project once a team is chosen', async () => {
    open('?team=team-2');
    expect(await screen.findByText('Choose a Project to draw its map.')).toBeTruthy();
  });

  it('follows the browser history', async () => {
    open('?team=team-1&project=project-1');
    await mapShown();
    act(() => {
      window.history.pushState(null, '', '/?team=team-1');
      window.dispatchEvent(new PopStateEvent('popstate'));
    });
    expect(await screen.findByText('Choose a Project to draw its map.')).toBeTruthy();
  });
});

describe('App map', () => {
  it('draws plates, cards, externals and the status of each issue', async () => {
    open('?team=team-1&project=project-1&expanded=P');
    await mapShown();
    expect(document.querySelectorAll('.react-flow__node-plate')).toHaveLength(1);
    expect(card('T-X')?.textContent).toContain('Ada');
    expect(card('T-A')?.textContent).toContain('Pickable');
    expect(card('T-B')?.className).toContain('closed');
    expect(card('T-E')?.className).toContain('external-card');
    expect([card('T-N'), card('T-P')?.querySelector('.work-chip')]).toEqual([null, null]);
    expect(card('T-A')?.textContent).toContain('✓ T-N');
  });

  it('marks only the pickable issue', async () => {
    open('?team=team-1&project=project-1&expanded=P');
    await mapShown();
    expect([...document.querySelectorAll('.pickable-badge')].map((badge) => badge.closest('[data-identifier]')?.getAttribute('data-identifier'))).toEqual(['T-A']);
  });

  it('selects a clicked card and records it as the focus without leaving the page', async () => {
    open('?team=team-1&project=project-1');
    await mapShown();
    fireEvent.click(card('T-X')!);
    expect(window.location.search).toBe('?team=team-1&project=project-1&focus=X');
    await waitFor(() => expect(card('T-X')?.className).toContain('selected'));
  });

  it('ignores a click on the Linear link, which opens a new tab', async () => {
    open('?team=team-1&project=project-1');
    await mapShown();
    const link = within(card('T-X') as HTMLElement).getByRole('link', { name: 'Open T-X in Linear' });
    expect(link.getAttribute('href')).toBe('https://linear.app/t/issue/T-X');
    expect(link.getAttribute('target')).toBe('_blank');
    fireEvent.click(link);
    expect(window.location.search).toBe('?team=team-1&project=project-1');
  });

  it('opens an external issue with a Project in its own team and Project, focused', async () => {
    open('?team=team-1&project=project-1');
    await mapShown();
    fireEvent.click(card('T-E')!);
    expect(window.location.search).toBe('?team=team-2&project=project-2&focus=E');
    await waitFor(() => expect(screen.getByText('1 not started')).toBeTruthy());
  });

  it('only focuses an external issue without a Project', async () => {
    served.graph = () => json({ ...graphOne, external: graphOne.external.map((issue) => (issue.id === 'N' ? makeIssue('N', { project: null }) : issue)) });
    open('?team=team-1&project=project-1');
    await mapShown();
    fireEvent.click(card('T-N')!);
    expect(window.location.search).toBe('?team=team-1&project=project-1&focus=N');
  });

  it('collapses and expands one plate, and all of them', async () => {
    open('?team=team-1&project=project-1&expanded=P');
    await mapShown();
    fireEvent.click(screen.getByRole('button', { name: 'Collapse T-P' }));
    await waitFor(() => expect(card('T-A')).toBeNull());
    expect(window.location.search).toContain('focus=P');
    fireEvent.click(screen.getByRole('button', { name: 'Expand T-P' }));
    await waitFor(() => expect(card('T-A')).not.toBeNull());
    fireEvent.click(screen.getByRole('button', { name: 'Collapse all' }));
    await waitFor(() => expect(card('T-A')).toBeNull());
    fireEvent.click(screen.getByRole('button', { name: 'Expand all' }));
    await waitFor(() => expect(card('T-A')).not.toBeNull());
  });

  it('lays related links out only when asked', async () => {
    open('?team=team-1&project=project-1');
    await mapShown();
    expect(card('T-R')).toBeNull();
    fireEvent.click(screen.getByRole('checkbox', { name: 'Show related' }));
    await waitFor(() => expect(card('T-R')).not.toBeNull());
  });
});

describe('App opens on the top-level tickets and keeps the expanded plates in the URL', () => {
  it('opens a Project with every plate collapsed', async () => {
    open('?team=team-1&project=project-1');
    await mapShown();
    expect(card('T-P')).not.toBeNull();
    expect(card('T-A')).toBeNull();
    expect(screen.getByRole('button', { name: 'Expand T-P' })).toBeTruthy();
  });

  it('writes an expanded plate into the URL, and drops it again on collapse', async () => {
    open('?team=team-1&project=project-1');
    await mapShown();
    fireEvent.click(screen.getByRole('button', { name: 'Expand T-P' }));
    await waitFor(() => expect(card('T-A')).not.toBeNull());
    expect(window.location.search).toBe('?team=team-1&project=project-1&focus=P&expanded=P');
    fireEvent.click(screen.getByRole('button', { name: 'Collapse T-P' }));
    await waitFor(() => expect(card('T-A')).toBeNull());
    expect(window.location.search).toBe('?team=team-1&project=project-1&focus=P');
  });

  it('restores the expanded plates from the URL, ignoring ids the map lacks', async () => {
    served.graph = () => json(makeGraph([...graphOne.issues, makeIssue('Q'), makeIssue('C', { parentId: 'Q' })], graphOne.relations, graphOne.external));
    open('?team=team-1&project=project-1&expanded=P&expanded=ghost');
    await mapShown();
    await waitFor(() => expect(card('T-A')).not.toBeNull());
    expect(screen.getByRole('button', { name: 'Collapse T-P' })).toBeTruthy();
    expect(card('T-C')).toBeNull();
    expect(screen.getByRole('button', { name: 'Expand T-Q' })).toBeTruthy();
  });

  it('starts collapsed again when another Project is chosen', async () => {
    open('?team=team-1&project=project-2&expanded=P');
    await listed('Project One');
    chooseProject('Project One');
    expect(window.location.search).toBe('?team=team-1&project=project-1');
    await mapShown();
    expect(card('T-A')).toBeNull();
  });

  it('writes Expand all and Collapse all into the URL', async () => {
    open('?team=team-1&project=project-1');
    await mapShown();
    fireEvent.click(screen.getByRole('button', { name: 'Expand all' }));
    await waitFor(() => expect(card('T-A')).not.toBeNull());
    expect(window.location.search).toBe('?team=team-1&project=project-1&expanded=P');
    fireEvent.click(screen.getByRole('button', { name: 'Collapse all' }));
    await waitFor(() => expect(card('T-A')).toBeNull());
    expect(window.location.search).toBe('?team=team-1&project=project-1');
  });
});

describe('App theme', () => {
  it('themes the page, and the cards on the map, from the toolbar', async () => {
    localStorage.clear();
    open('?team=team-1&project=project-1');
    await mapShown();
    const background = () => (card('T-X') as HTMLElement).style.background;
    const light = background();
    fireEvent.click(screen.getByRole('button', { name: 'Dark theme' }));
    expect(document.documentElement.dataset['theme']).toBe('dark');
    expect(background()).not.toBe(light);
    fireEvent.click(screen.getByRole('button', { name: 'System theme' }));
    expect(document.documentElement.dataset['theme']).toBe('light');
    expect(background()).toBe(light);
  });
});

describe('App errors', () => {
  it('shows the error envelope to the user', async () => {
    served.graph = () => json({ error: { code: 'linear_rate_limited', message: 'Linear is rate limiting this key.' } }, 503);
    open('?team=team-1&project=project-1');
    const alert = await screen.findByRole('alert');
    expect(alert.textContent).toBe('linear_rate_limited Linear is rate limiting this key.');
    expect(screen.getByText('The map could not be drawn.')).toBeTruthy();
  });

  it('shows a failed team list, and the failed Project list beside it', async () => {
    vi.stubGlobal('fetch', vi.fn(() => Promise.resolve(json({ error: { code: 'linear_auth', message: 'Key rejected.' } }, 502))));
    open('?team=team-1');
    await waitFor(() => expect(screen.getAllByRole('alert').map((alert) => alert.textContent)).toEqual(['linear_auth Key rejected.', 'linear_auth Key rejected.']));
  });

  it('shows a layout failure', async () => {
    const broken = { layout: () => Promise.reject(new Error('ELK exploded')) } as unknown as ElkApi;
    window.history.replaceState(null, '', '/?team=team-1&project=project-1');
    render(<App elk={broken} />);
    expect((await screen.findByRole('alert')).textContent).toBe('viewer_error ELK exploded');
  });
});

describe('App navigation and fitting', () => {
  const scale = () => Number(/scale\(([\d.]+)\)/.exec(document.querySelector<HTMLElement>('.react-flow__viewport')?.style.transform ?? '')?.[1]);

  beforeEach(holdFrames);

  it('asks for no Projects before a team is chosen', async () => {
    open('');
    await screen.findByRole('option', { name: 'Team One (T)' });
    expect(vi.mocked(fetch).mock.calls.map(([input]) => input as string)).toEqual(['/api/teams']);
  });

  it('adds a history entry per selector change, external jump and nothing for a focus', async () => {
    open('?team=team-1');
    await listed('Project One');
    const start = window.history.length;
    chooseProject('Project One');
    await mapShown();
    fireEvent.click(card('T-X')!);
    expect(window.history.length).toBe(start + 1);
    fireEvent.click(card('T-E')!);
    expect(window.history.length).toBe(start + 2);
    await screen.findByRole('option', { name: 'Team One (T)' });
    fireEvent.change(screen.getAllByRole('combobox')[0]!, { target: { value: 'team-1' } });
    expect(window.history.length).toBe(start + 3);
  });

  it('drops the focus when another Project is chosen', async () => {
    open('?team=team-1&project=project-2&focus=E');
    await listed('Project One');
    chooseProject('Project One');
    expect(window.location.search).toBe('?team=team-1&project=project-1');
  });

  it('opens a Project with every plate collapsed, whatever was expanded before', async () => {
    open('?team=team-1&project=project-1');
    await mapShown();
    fireEvent.click(screen.getByRole('button', { name: 'Expand all' }));
    await waitFor(() => expect(card('T-A')).not.toBeNull());
    act(() => {
      window.history.pushState(null, '', '/?team=team-1&project=project-2');
      window.dispatchEvent(new PopStateEvent('popstate'));
    });
    await waitFor(() => expect(card('T-E')).not.toBeNull());
    act(() => {
      window.history.pushState(null, '', '/?team=team-1&project=project-1');
      window.dispatchEvent(new PopStateEvent('popstate'));
    });
    await mapShown();
    expect(card('T-A')).toBeNull();
  });

  it('offers Collapse all only for a map with plates', async () => {
    open('?team=team-2&project=project-2');
    await waitFor(() => expect(card('T-E')).not.toBeNull());
    expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Collapse all' }).disabled).toBe(true);
  });

  it('fits each newly opened Project into view', async () => {
    await fitBy(() => open('?team=team-1&project=project-1'));
    await mapShown();
    expect(scale()).toBeLessThan(1);
    await fitBy(() =>
      act(() => {
        window.history.pushState(null, '', '/?team=team-1&project=project-2');
        window.dispatchEvent(new PopStateEvent('popstate'));
      }),
    );
    await waitFor(() => expect(card('T-E')).not.toBeNull());
    expect(card('T-X')).toBeNull();
    expect(scale()).toBe(1);
  });

  /** Where a card's centre sits on screen, from the map's transform and the card's place on it. */
  function onScreen(identifier: string) {
    const [x, y, zoom] = (/translate\((.+)px, ?(.+)px\) scale\((.+)\)/.exec(document.querySelector<HTMLElement>('.react-flow__viewport')?.style.transform ?? '') ?? []).slice(1).map(Number);
    const shown = card(identifier)?.closest<HTMLElement>('.react-flow__node');
    const [left, top] = (/translate\((.+)px, ?(.+)px\)/.exec(shown?.style.transform ?? '') ?? []).slice(1).map(Number);
    const half = (size: string | undefined) => Number.parseFloat(size ?? '') / 2;
    return { x: x! + (left! + half(shown?.style.width)) * zoom!, y: y! + (top! + half(shown?.style.height)) * zoom! };
  }

  it('centres a toggled plate where its new layout puts it', async () => {
    await fitBy(() => open('?team=team-1&project=project-1&focus=P&expanded=P'));
    await mapShown();
    fireEvent.click(screen.getByRole('button', { name: 'Collapse T-P' }));
    await waitFor(() => expect(card('T-A')).toBeNull());
    await waitFor(() => {
      runFrames();
      const plate = onScreen('T-P');
      const { width, height } = flow.store!.getState();
      expect(plate.x).toBeCloseTo(width / 2);
      expect(plate.y).toBeCloseTo(height / 2);
    });
  });

  it('opens the map that holds the ticket an external jump lands on, in the URL too', async () => {
    served.graphTwo = () => json(graphTwoNested);
    open('?team=team-1&project=project-1');
    await mapShown();
    fireEvent.click(card('T-E')!);
    await waitFor(() => expect(card('T-E')?.className).toContain('selected'));
    expect(window.location.search).toBe('?team=team-2&project=project-2&at=Q&focus=E');
    fireEvent.click(within(screen.getByRole('navigation', { name: 'Path' })).getByRole('button', { name: 'Project Two' }));
    await waitFor(() => expect(card('T-Q')?.className).toContain('selected'));
    expect(card('T-E')).toBeNull();
    expect(window.location.search).toBe('?team=team-2&project=project-2&focus=Q');
  });

  it('fits the map again after Collapse all', async () => {
    await fitBy(() => open('?team=team-1&project=project-1&expanded=P'));
    await mapShown();
    const expanded = scale();
    await fitBy(() => fireEvent.click(screen.getByRole('button', { name: 'Collapse all' })));
    await waitFor(() => expect(card('T-A')).toBeNull());
    expect(card('T-X')).not.toBeNull();
    expect(scale()).toBeGreaterThan(expanded);
  });

  it('drops a focus Collapse all hides, so its link reopens collapsed', async () => {
    served.graphTwo = () => json(graphTwoNested);
    const { unmount } = open('?team=team-2&project=project-2&focus=E&expanded=Q');
    await waitFor(() => expect(card('T-E')).not.toBeNull());
    fireEvent.click(screen.getByRole('button', { name: 'Collapse all' }));
    await waitFor(() => expect(card('T-E')).toBeNull());
    expect(window.location.search).toBe('?team=team-2&project=project-2');
    unmount();
    open(window.location.search);
    await waitFor(() => expect(card('T-Q')).not.toBeNull());
    expect(card('T-E')).toBeNull();
    expect(window.location.search).toBe('?team=team-2&project=project-2');
  });

  it('keeps the focus on a top-level card through Collapse all', async () => {
    open('?team=team-1&project=project-1&focus=X&expanded=P');
    await waitFor(() => expect(card('T-A')).not.toBeNull());
    fireEvent.click(screen.getByRole('button', { name: 'Collapse all' }));
    await waitFor(() => expect(card('T-A')).toBeNull());
    expect(window.location.search).toBe('?team=team-1&project=project-1&focus=X');
  });

  it('opens the map that holds the card a focus-only link names', async () => {
    served.graphTwo = () => json(graphTwoNested);
    open('?team=team-2&project=project-2&focus=E');
    await waitFor(() => expect(card('T-E')?.className).toContain('selected'));
    expect(window.location.search).toBe('?team=team-2&project=project-2&at=Q&focus=E');
  });
});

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

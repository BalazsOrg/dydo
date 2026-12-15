import { act, fireEvent, screen, waitFor, within } from '@testing-library/react';
import { beforeEach, expect, it, vi } from 'vitest';
import { card, chooseProject, listed, mapShown, open } from './appFixtures';

export function selectorsAndUrlState() {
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
    expect(screen.getByText('Project One: 4 tickets, 1 plates')).toBeTruthy();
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
}

export function mapCases() {
  it('draws plates, cards, externals and the status of each issue', async () => {
    open('?team=team-1&project=project-1');
    await mapShown();
    expect(document.querySelectorAll('.react-flow__node-plate')).toHaveLength(1);
    expect(card('T-X')?.textContent).toContain('Ada');
    expect(card('T-A')?.textContent).toContain('Pickable');
    expect(card('T-B')?.textContent).toContain('unassigned');
    expect(card('T-B')?.className).toContain('closed');
    expect(card('T-E')?.className).toContain('external-card');
    expect(card('T-N')?.textContent).toContain('No project');
  });

  it('marks only the pickable issue', async () => {
    open('?team=team-1&project=project-1');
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
    await waitFor(() => expect(screen.getByText('Project Two: 1 tickets, 0 plates')).toBeTruthy());
  });

  it('only focuses an external issue without a Project', async () => {
    open('?team=team-1&project=project-1');
    await mapShown();
    fireEvent.click(card('T-N')!);
    expect(window.location.search).toBe('?team=team-1&project=project-1&focus=N');
  });

  it('collapses and expands one plate, and all of them', async () => {
    open('?team=team-1&project=project-1');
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
}

export function themeCases() {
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
}

export function navigationAndFitting(holdFrames: () => void, fitBy: (operation: () => unknown) => Promise<void>, runFrames: () => void) {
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

  it('opens a Project with every plate expanded, whatever was collapsed before', async () => {
    open('?team=team-1&project=project-1');
    await mapShown();
    fireEvent.click(screen.getByRole('button', { name: 'Collapse all' }));
    await waitFor(() => expect(card('T-A')).toBeNull());
    act(() => {
      window.history.pushState(null, '', '/?team=team-1&project=project-2');
      window.dispatchEvent(new PopStateEvent('popstate'));
    });
    await waitFor(() => expect(card('T-E')).not.toBeNull());
    act(() => {
      window.history.pushState(null, '', '/?team=team-1&project=project-1');
      window.dispatchEvent(new PopStateEvent('popstate'));
    });
    await waitFor(() => expect(card('T-A')).not.toBeNull());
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
    expect(scale()).toBeGreaterThan(1);
  });

  /** Where a card's centre sits on screen, from the map's transform and the card's place on it. */
  function onScreen(identifier: string) {
    const [x, y, zoom] = (/translate\((.+)px, ?(.+)px\) scale\((.+)\)/.exec(document.querySelector<HTMLElement>('.react-flow__viewport')?.style.transform ?? '') ?? []).slice(1).map(Number);
    const shown = card(identifier)?.closest<HTMLElement>('.react-flow__node');
    const [left, top] = (/translate\((.+)px, ?(.+)px\)/.exec(shown?.style.transform ?? '') ?? []).slice(1).map(Number);
    const half = (size: string | undefined) => Number.parseFloat(size ?? '') / 2;
    return { x: x! + (left! + half(shown?.style.width)) * zoom!, y: y! + (top! + half(shown?.style.height)) * zoom! };
  }

  it('keeps a toggled plate centred where its new layout puts it', async () => {
    await fitBy(() => open('?team=team-1&project=project-1&focus=P'));
    await mapShown();
    const centre = onScreen('T-P');
    fireEvent.click(screen.getByRole('button', { name: 'Collapse T-P' }));
    await waitFor(() => expect(card('T-A')).toBeNull());
    await waitFor(() => {
      runFrames();
      const plate = onScreen('T-P');
      expect(plate.x).toBeCloseTo(centre.x);
      expect(plate.y).toBeCloseTo(centre.y);
    });
  });

  it('fits the map again after Collapse all', async () => {
    await fitBy(() => open('?team=team-1&project=project-1'));
    await mapShown();
    const expanded = scale();
    await fitBy(() => fireEvent.click(screen.getByRole('button', { name: 'Collapse all' })));
    await waitFor(() => expect(card('T-A')).toBeNull());
    expect(card('T-X')).not.toBeNull();
    expect(scale()).toBeGreaterThan(expanded);
  });
}

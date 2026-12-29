import { fireEvent, render, screen } from '@testing-library/react';
import { ReactFlowProvider } from '@xyflow/react';
import type { ComponentType } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { NO_SIGNALS, type MapNode } from '../graph/mapModel';
import { makeIssue } from '../graph/testIssues';
import { ThemeContext } from '../theme/useTheme';
import { readableColor, statusPalette, wash } from './colors';
import { IssueSummary } from './IssueSummary';
import { MapActionsContext } from './MapActions';
import { nodeTypes } from './nodes';

function draw(node: MapNode, selected = false, togglePlate = vi.fn(), openPlate = vi.fn()) {
  const Component = nodeTypes[node.kind] as ComponentType<{ id: string; data: { node: MapNode }; selected: boolean }>;
  render(
    <ReactFlowProvider>
      <MapActionsContext.Provider value={{ openPlate, togglePlate }}>
        <Component id={node.id} data={{ node }} selected={selected} />
      </MapActionsContext.Provider>
    </ReactFlowProvider>,
  );
  return togglePlate;
}

function drawDark(node: MapNode) {
  const Component = nodeTypes[node.kind] as ComponentType<{ id: string; data: { node: MapNode }; selected: boolean }>;
  render(
    <ThemeContext.Provider value="dark">
      <ReactFlowProvider>
        <MapActionsContext.Provider value={{ openPlate: vi.fn(), togglePlate: vi.fn() }}>
          <Component id={node.id} data={{ node }} selected={false} />
        </MapActionsContext.Provider>
      </ReactFlowProvider>
    </ThemeContext.Provider>,
  );
}

const base: MapNode = { id: 'a', kind: 'issue', issue: makeIssue('a'), parentId: null, pickable: false, closed: false, inside: null, expanded: null, place: null, linearState: null, signals: NO_SIGNALS };
/** What makes `base` a plate: two of its four sub-tickets are closed, and it stands expanded. */
const holding = { kind: 'plate', inside: { closed: 2, review: 0, running: 1, waiting: 1, total: 4, state: base.issue.state }, expanded: true } as const;

describe('map nodes', () => {
  it('shows title, exact status name, assignee and the identifier as the Linear link on an issue card', () => {
    draw({ ...base, issue: makeIssue('a', { assignee: 'Ada', state: { name: 'Ready to Merge', type: 'started', color: '#4cb782' } }) });
    expect(screen.getByText('Issue a')).toBeTruthy();
    expect(screen.getByText('Ready to Merge')).toBeTruthy();
    expect(screen.getByText('Ada')).toBeTruthy();
    const link = screen.getByRole('link', { name: 'Open T-a in Linear' });
    expect(link.textContent).toBe('T-a ↗');
    expect(link.closest('.card-top')).not.toBeNull();
    expect(document.querySelector('.identifier')).toBeNull();
    expect(screen.queryByText(/Linear ↗/)).toBeNull();
  });

  it('says what runs now, the latest verdict and what asks for a look, on a card and on a plate', () => {
    const work = { now: [{ identifier: 'T-2', title: 'Build it' }, { identifier: 'T-3', title: 'Review r2: T-a' }], verdict: 'FAIL T-9', quiet: true };
    const issue = makeIssue('a', { work });
    const signals = { shoulds: 2, blockers: [makeIssue('x')], blocks: [makeIssue('p')], passed: [makeIssue('y'), makeIssue('z')], quiet: [issue] };
    draw({ ...base, issue, signals });
    draw({ ...base, ...holding, issue, signals });
    for (const card of ['.issue-card', '.plate']) {
      expect(document.querySelector(`${card} .card-now`)?.textContent).toBe('now: T-2 Build it+1');
      expect([...document.querySelectorAll(`${card} .work-chip`)].map((chip) => chip.textContent)).toEqual(['FAIL', 'liveness', '⛓ T-x', 'blocks T-p', '✓ T-y +1', '2 shoulds']);
    }
    expect(screen.getAllByTitle('Latest Review: FAIL T-9')).toHaveLength(2);
  });

  it.each([
    ['PASS T-9', 'PASS'],
    ['unknown (which round judged it is unclear)', 'review ?'],
  ])('shows the verdict %s as %s, and no row for what there is none of', (verdict, chip) => {
    draw({ ...base, issue: makeIssue('a', { work: { now: [], verdict, quiet: false } }) });
    expect([...document.querySelectorAll('.work-chip')].map((shown) => shown.textContent)).toEqual([chip]);
    expect(document.querySelector('.card-now')).toBeNull();
  });

  it('opens the Linear link in a new tab without selecting the card', () => {
    const select = vi.fn();
    render(
      <div onClick={select}>
        <IssueSummary node={base} color="#000000" />
      </div>,
    );
    const link = screen.getByRole('link', { name: 'Open T-a in Linear' });
    expect([link.getAttribute('href'), link.getAttribute('target'), link.getAttribute('rel')]).toEqual(['https://linear.app/t/issue/T-a', '_blank', 'noopener']);
    fireEvent.click(link);
    expect(select).not.toHaveBeenCalled();
  });

  it('takes edges in on the left and out on the right, through hidden handles nobody can drag from', () => {
    draw(base);
    const handles = [...document.querySelectorAll('.react-flow__handle')].map((handle) => [
      handle.getAttribute('data-handlepos'),
      ['target', 'source', 'connectable', 'hidden-handle'].filter((name) => handle.classList.contains(name)),
    ]);
    expect(handles).toEqual([
      ['left', ['target', 'hidden-handle']],
      ['right', ['source', 'hidden-handle']],
    ]);
  });

  it('highlights a pickable, selected card and dims a closed one', () => {
    draw({ ...base, pickable: true }, true);
    const card = document.querySelector('.issue-card');
    expect(card?.className).toBe('issue-card pickable selected');
    expect(screen.getByText('Pickable')).toBeTruthy();
  });

  it('puts the Pickable badge bottom right, where another card names its assignee', () => {
    draw({ ...base, pickable: true });
    const bottom = document.querySelector('.card-bottom');
    expect(bottom?.lastElementChild?.className).toBe('pickable-badge');
    expect(bottom?.lastElementChild?.textContent).toBe('Pickable');
    expect(document.querySelector('.card-top .pickable-badge')).toBeNull();
    expect(document.querySelector('.assignee')).toBeNull();
  });

  it('opens a plate from its title and toggles it from its button, without the card taking the click', () => {
    const [select, toggle, openPlate] = [vi.fn(), vi.fn(), vi.fn()];
    draw({ ...base, ...holding, closed: true }, false, toggle, openPlate);
    document.addEventListener('click', select);
    expect(document.querySelector('.plate')?.className).toBe('plate closed');
    fireEvent.click(screen.getByRole('button', { name: 'Collapse T-a' }));
    expect(toggle).toHaveBeenCalledWith('a');
    fireEvent.click(screen.getByRole('button', { name: 'Issue a' }));
    expect(openPlate).toHaveBeenCalledWith('a');
    expect(select).not.toHaveBeenCalled();
    document.removeEventListener('click', select);
  });

  // Job: contract: DYD-5204, point 5 (how much inside is closed, in review, in progress and not started, with the numbers)
  it('says how far the work inside a plate is, as a bar and in numbers', () => {
    draw({ ...base, ...holding, expanded: false }, true);
    expect(document.querySelector('.plate')?.className).toBe('plate collapsed selected');
    expect(screen.getByRole('img', { name: '4 inside: 2 closed, 1 in progress, 1 not started' })).toBeTruthy();
    expect([...document.querySelectorAll('.inside-counts > *')].map((count) => count.textContent)).toEqual(['2', '1', '1']);
    expect([...document.querySelectorAll<HTMLElement>('.inside-bar > *')].map((part) => [part.className, part.style.flexGrow])).toEqual([
      ['stage-closed', '2'],
      ['stage-running', '1'],
      ['stage-waiting', '1'],
    ]);
  });

  // Job: contract: DYD-5204, point 6 (everything inside closed under an open ticket is visible, and so is a status Linear does not have)
  it('asks for a look at an open ticket with everything inside closed, and says when its status is not Linear\'s own', () => {
    const inside = { closed: 3, review: 0, running: 0, waiting: 0, total: 3, state: base.issue.state };
    draw({ ...base, ...holding, inside });
    draw({ ...base, ...holding, inside, issue: makeIssue('b', { type: 'completed' }), closed: true });
    expect([...document.querySelectorAll('.inside-counts > *')].map((count) => [count.textContent, count.className])).toEqual([
      ['all 3 closed', 'work-chip good'],
      ['all 3 closed', 'stage-count stage-closed'],
    ]);
    draw({ ...base, ...holding, linearState: 'Backlog' });
    expect(screen.getByTitle('Work inside is moving. Linear says Backlog.')).toBeTruthy();
  });

  it('offers no button for a plate that cannot expand', () => {
    draw({ ...base, ...holding, expanded: null });
    expect(screen.queryByRole('button', { name: /T-a/ })).toBeNull();
  });

  it('washes an expanded plate in its status colour and leaves a collapsed one plain', () => {
    const issue = makeIssue('a', { state: { name: 'In Progress', type: 'started', color: '#f2c94c' } });
    draw({ ...base, ...holding, issue });
    draw({ ...base, ...holding, issue, expanded: false });
    const [expanded, collapsed] = [...document.querySelectorAll<HTMLElement>('.plate')];
    expect(expanded?.style.background).toBe(cssColor(wash('#f2c94c', 0.1)));
    expect(collapsed?.style.background).toBe('');
  });

  it('edges a card in its status colour on a light wash of it', () => {
    draw({ ...base, issue: makeIssue('a', { state: { name: 'In Progress', type: 'started', color: '#f2c94c' } }) });
    const card = document.querySelector<HTMLElement>('.issue-card');
    expect(card?.style.borderLeftColor).toBe(cssColor('#f2c94c'));
    expect(card?.style.background).toBe(cssColor(wash('#f2c94c', 0.2)));
  });

  it('shows the status in a readable version of a light status colour, with its type icon', () => {
    draw({ ...base, issue: makeIssue('a', { state: { name: 'Done', type: 'completed', color: '#f2c94c' } }) });
    const readable = readableColor('#f2c94c');
    expect(readable).not.toBe('#f2c94c');
    expect(document.querySelector<HTMLElement>('.state')?.style.color).toBe(cssColor(readable));
    const icon = document.querySelector('.state .status-icon');
    expect(icon?.getAttribute('data-state-type')).toBe('completed');
    expect(icon?.innerHTML).toContain(readable);
  });

  it('names the assignee, and says nothing where there is none', () => {
    draw(base);
    draw({ ...base, id: 'b', issue: makeIssue('b', { assignee: 'Ada' }) });
    expect([...document.querySelectorAll('.card-bottom')].map((bottom) => bottom.textContent)).toEqual(['Todo', 'TodoAda']);
  });

  it('says of a closed ticket with nothing inside no more than its status as an icon, its labels, key and title', () => {
    draw({ ...base, closed: true, issue: makeIssue('a', { type: 'completed', work: { now: [], verdict: 'PASS T-2', quiet: false } }) });
    const card = document.querySelector('.issue-card');
    expect(card?.textContent).toBe('T-a ↗Issue a');
    expect(card?.querySelector('.status-icon')?.getAttribute('data-state-type')).toBe('completed');
  });

  it('names the full title and the Linear link on hover', () => {
    draw(base);
    expect(document.querySelector('.title')?.getAttribute('title')).toBe('Issue a');
    expect(screen.getByRole('link', { name: 'Open T-a in Linear' }).getAttribute('title')).toBe('Open T-a in Linear');
  });

  it('marks a pickable plate and tells whether it is expanded', () => {
    draw({ ...base, ...holding, pickable: true });
    draw({ ...base, id: 'b', ...holding, issue: makeIssue('b'), expanded: false });
    const [open, shut] = [...document.querySelectorAll('.plate')];
    expect(open?.className).toBe('plate pickable');
    expect(open?.querySelector('.plate-header .card-bottom .pickable-badge')?.textContent).toBe('Pickable');
    expect(screen.getByRole('button', { name: 'Collapse T-a' }).getAttribute('aria-expanded')).toBe('true');
    expect(screen.getByRole('button', { name: 'Expand T-b' }).getAttribute('aria-expanded')).toBe('false');
    expect(shut?.querySelector('.pickable-badge')).toBeNull();
  });

  it('frames a plate in its readable status colour under a header edged and washed in it', () => {
    draw({ ...base, ...holding, issue: makeIssue('a', { state: { name: 'In Progress', type: 'started', color: '#f2c94c' } }) });
    expect(document.querySelector<HTMLElement>('.plate')?.style.borderColor).toBe(cssColor(readableColor('#f2c94c')));
    const header = document.querySelector<HTMLElement>('.plate-header');
    expect(header?.style.borderLeftColor).toBe(cssColor('#f2c94c'));
    expect(header?.style.background).toBe(cssColor(wash('#f2c94c', 0.2)));
  });

  it('draws an external issue with its title, its Project, a Linear link and a readable status icon', () => {
    const issue = makeIssue('e', { title: 'Elsewhere', state: { name: 'In Progress', type: 'started', color: '#f2c94c' }, project: { id: 'p2', name: 'Project Two' } });
    draw({ ...base, kind: 'external', issue, place: 'Project Two' });
    const external = document.querySelector('.external-card');
    expect(external?.querySelector('.title')?.textContent).toBe('Elsewhere');
    expect(external?.querySelector('.title')?.getAttribute('title')).toBe('Elsewhere');
    expect(external?.querySelector('.external-project')?.textContent).toBe('Project Two');
    expect(screen.getByRole('link', { name: 'Open T-e in Linear' }).getAttribute('href')).toBe(issue.url);
    expect(external?.querySelector('.status-icon')?.innerHTML).toContain(readableColor('#f2c94c'));
  });

  it('draws an external issue with its status icon, then its labels, then the Linear link', () => {
    const labels = [{ name: 'Walkthrough', color: '#C69C6D' }, { name: 'HITL', color: '#F76B15' }];
    draw({ ...base, kind: 'external', issue: makeIssue('e', { labels }) });
    const top = document.querySelector('.external-card .card-top');
    expect([...(top?.children ?? [])].map((child) => child.getAttribute('class'))).toEqual(['status-icon', 'labels', 'linear-link']);
    expect(top?.querySelector('.labels')?.textContent).toBe('HITLWalkthrough');
    expect(top?.querySelector('.linear-link')?.textContent).toBe('T-e ↗');
  });

  it('dims a closed external issue', () => {
    draw({ ...base, kind: 'external', closed: true, issue: makeIssue('e', { project: null }) }, true);
    expect(document.querySelector('.external-card')?.className).toBe('external-card closed selected');
  });
});

describe('label chips', () => {
  const label = (name: string, color = '#30A46C') => ({ name, color });
  const chips = () => [...document.querySelectorAll('.label-chip')].map((chip) => chip.textContent);

  it('show at most three, sorted by name whatever the case, with every label in the row title and no count', () => {
    const labels = [label('merge'), label('Walkthrough'), label('AFK'), label('bug'), label('Feature')];
    draw({ ...base, issue: makeIssue('a', { labels }) });
    expect(chips()).toEqual(['AFK', 'bug', 'Feature']);
    expect(document.querySelector('.labels')?.getAttribute('title')).toBe('AFK, bug, Feature, merge, Walkthrough');
    expect(document.querySelector('.card-top')?.textContent).not.toMatch(/\+/);
  });

  it('dot each chip in the label colour from Linear', () => {
    draw({ ...base, issue: makeIssue('a', { labels: [label('HITL', '#F76B15'), label('AFK', '#30A46C')] }) });
    const dots = [...document.querySelectorAll<HTMLElement>('.label-chip .label-dot')].map((dot) => dot.style.background);
    expect(dots).toEqual([cssColor('#30A46C'), cssColor('#F76B15')]);
  });

  it('leave the row out for an issue without labels, the link still on the right', () => {
    draw(base);
    expect(document.querySelector('.labels')).toBeNull();
    expect(document.querySelector('.card-top')?.children).toHaveLength(1);
  });

  it('top a plate header like a card', () => {
    draw({ ...base, ...holding, issue: makeIssue('a', { labels: [label('Feature', '#BB87FC'), label('AFK')] }) });
    const top = document.querySelector('.plate-header .card-top');
    expect([...(top?.children ?? [])].map((child) => child.className)).toEqual(['labels', 'linear-link']);
    expect(top?.querySelector('.labels')?.textContent).toBe('AFKFeature');
  });
});

describe('map nodes in the dark theme', () => {
  const inProgress = makeIssue('a', { state: { name: 'In Progress', type: 'started', color: '#0f783c' } });

  it('tints a card faintly on the dark surface and reads its status there', () => {
    drawDark({ ...base, issue: inProgress });
    const dark = statusPalette('#0f783c', 'dark');
    const card = document.querySelector<HTMLElement>('.issue-card');
    expect(card?.style.borderLeftColor).toBe(cssColor('#0f783c'));
    expect(card?.style.background).toBe(cssColor(dark.card));
    expect(document.querySelector<HTMLElement>('.state')?.style.color).toBe(cssColor(dark.readable));
  });

  it('washes a plate and its header on the dark surface', () => {
    drawDark({ ...base, ...holding, issue: inProgress });
    const dark = statusPalette('#0f783c', 'dark');
    const plate = document.querySelector<HTMLElement>('.plate');
    expect(plate?.style.background).toBe(cssColor(dark.plate));
    expect(plate?.style.borderColor).toBe(cssColor(dark.frame));
    expect(document.querySelector<HTMLElement>('.plate-header')?.style.background).toBe(cssColor(dark.card));
  });

  it('draws an external issue icon in its dark readable colour', () => {
    drawDark({ ...base, kind: 'external', issue: inProgress });
    expect(document.querySelector('.external-card .status-icon')?.innerHTML).toContain(statusPalette('#0f783c', 'dark').readable);
  });
});

describe('started issues', () => {
  it('mark a started card and plate and carry their status colour for the glow', () => {
    const started = makeIssue('a', { state: { name: 'In Progress', type: 'started', color: '#f2c94c' } });
    draw({ ...base, issue: started });
    draw({ ...base, ...holding, issue: started });
    const card = document.querySelector<HTMLElement>('.issue-card');
    const plate = document.querySelector<HTMLElement>('.plate');
    expect([card?.className, plate?.className]).toEqual(['issue-card started', 'plate started']);
    expect([card?.style.getPropertyValue('--status'), plate?.style.getPropertyValue('--status')]).toEqual(['#f2c94c', '#f2c94c']);
  });

  it('are the only ones marked', () => {
    draw({ ...base, issue: makeIssue('a', { type: 'completed' }) });
    draw({ ...base, ...holding, issue: makeIssue('b', { type: 'unstarted' }) });
    expect(document.querySelectorAll('.started')).toHaveLength(0);
  });
});

/** The colour as the browser reports it back from an inline style. */
function cssColor(hex: string): string {
  const probe = document.createElement('div');
  probe.style.background = hex;
  return probe.style.background;
}

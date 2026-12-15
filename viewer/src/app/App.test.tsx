import { act, fireEvent, render, screen, waitFor } from '@testing-library/react';
import type { useStoreApi, Viewport } from '@xyflow/react';
import type { ELK as ElkApi } from 'elkjs/lib/elk-api';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { makeGraph, makeIssue } from '../graph/testIssues';
import { TIMING } from '../map/cascade';
import { App } from './App';
import { card, deferred, graphOne, graphTwo, json, listed, mapShown, open, projects, teams } from './__tests__/appFixtures';
import { mapCases, navigationAndFitting, selectorsAndUrlState, themeCases } from './__tests__/appMapCases';
import { lateAnswers, staleLayouts, viewErrors } from './__tests__/appVisitCases';

/** Every viewport React Flow reported through its public onMoveEnd, oldest first, and the store of the canvas on screen. */
const flow = vi.hoisted(() => ({ moveEnds: [] as Viewport[], store: null as ReturnType<typeof useStoreApi> | null }));

// The real ReactFlow, called through, with each move end it reports while mounted recorded as well:
// React Flow reports a move end a task after the move, so an unmounted map's late report is dropped.
vi.mock('@xyflow/react', async (original) => {
  const actual = await original<typeof import('@xyflow/react')>();
  const { useEffect, useRef } = await import('react');
  const ReactFlow = (props: React.ComponentProps<typeof actual.ReactFlow>) => {
    const mounted = useRef(false);
    const store = actual.useStoreApi();
    useEffect(() => {
      mounted.current = true;
      flow.store = store;
      return () => { mounted.current = false; };
    }, [store]);
    return (
      <actual.ReactFlow
        {...props}
        onMoveEnd={(event, viewport) => {
          if (mounted.current) flow.moveEnds.push(viewport);
          props.onMoveEnd?.(event, viewport);
        }}
      />
    );
  };
  return { ...actual, ReactFlow };
});

let graphAnswer: () => Response;

beforeEach(() => {
  graphAnswer = () => json(graphOne);
  vi.stubGlobal(
    'fetch',
    vi.fn((input: string) => {
      const url = new URL(input, 'http://localhost');
      if (url.pathname === '/api/saved') return Promise.resolve(json({ snapshot: null }));
      if (url.pathname === '/api/teams') return Promise.resolve(json({ teams }));
      if (url.pathname === '/api/projects') return Promise.resolve(json({ projects: url.searchParams.get('team') === 'team-1' ? projects : [] }));
      return Promise.resolve(url.searchParams.get('project') === 'project-2' ? json(graphTwo) : graphAnswer());
    }),
  );
});

afterEach(() => {
  vi.unstubAllGlobals();
  window.history.replaceState(null, '', '/');
});

/** Animation frames held for the test to run, so React Flow fits a map only when the test lets it. */
let frames = new Map<number, FrameRequestCallback>();

/** Holds every animation frame until `runFrames` runs it; `vi.unstubAllGlobals` gives the real ones back. */
function holdFrames() {
  frames = new Map();
  let last = 0;
  vi.stubGlobal('requestAnimationFrame', (run: FrameRequestCallback) => {
    frames.set(++last, run);
    return last;
  });
  vi.stubGlobal('cancelAnimationFrame', (handle: number) => frames.delete(handle));
}

/** Runs held frames until React has rendered what they changed and asks for no further frame, so any fit due has landed. */
function framesSettled() {
  for (let round = 0; round < 20; round++) {
    act(() => runFrames());
    if (frames.size === 0) return;
  }
  throw new Error('Animation frames keep asking for more frames.');
}

/** Runs `operation`, then waits for the first move end React Flow reports after it, running held frames while the map lands. */
async function fitBy(operation: () => unknown) {
  const before = flow.moveEnds.length;
  await operation();
  await waitFor(() => {
    runFrames();
    expect(flow.moveEnds.length).toBeGreaterThan(before);
  });
}

/** Runs the held frames, and the frames they ask for, until none is left. */
function runFrames() {
  for (let round = 0; frames.size > 0; round++) {
    if (round === 20) throw new Error('Animation frames keep asking for more frames.');
    const due = [...frames.values()];
    frames.clear();
    for (const run of due) run(performance.now());
  }
}

describe('App selectors and URL state', selectorsAndUrlState);

describe('App map', mapCases);

describe('App theme', themeCases);

describe('App errors', () => {
  it('shows the error envelope to the user', async () => {
    graphAnswer = () => json({ error: { code: 'linear_rate_limited', message: 'Linear is rate limiting this key.' } }, 503);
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

describe('App errors belong to the view that failed', viewErrors);

describe('App ignores answers for a view it has left', lateAnswers);

describe('App ignores layouts it no longer needs', staleLayouts);

describe('App navigation and fitting', () => navigationAndFitting(holdFrames, fitBy, runFrames));

describe('App refresh in place', () => {
  const transform = () => document.querySelector<HTMLElement>('.react-flow__viewport')?.style.transform;
  const refreshButton = () => screen.getByRole<HTMLButtonElement>('button', { name: 'Refresh' });
  const wrapper = (identifier: string) => card(identifier)?.closest('.react-flow__node');
  const notice = () => screen.findByRole('status');
  const withoutX = makeGraph(
    graphOne.issues.filter((issue) => issue.id !== 'X'),
    graphOne.relations.filter((relation) => relation.to !== 'X' && relation.from !== 'X'),
    graphOne.external,
  );

  beforeEach(holdFrames);

  // A failed test must not leave its spies, with their calls, to the next one.
  afterEach(() => {
    vi.restoreAllMocks();
  });

  /** Holds the old map's exit fade open until `release`, so a slow test run cannot outlast it. */
  function holdExits() {
    const realTimeout = window.setTimeout.bind(window);
    const held: (() => void)[] = [];
    const timers = vi.spyOn(window, 'setTimeout').mockImplementation(((run: () => void, ms?: number) => {
      if (ms !== TIMING.exit) return realTimeout(run, ms);
      held.push(run);
      return 0;
    }) as typeof setTimeout);
    const release = () => act(() => { for (const run of held.splice(0)) run(); });
    return { timers, release };
  }

  /**
   * Holds the nodes and links React Flow takes into its store, as its StoreUpdater does an effect after App hands
   * them down, so the canvas keeps drawing the old map until `release`. Returns the ids of the latest nodes held.
   */
  function holdDrawing() {
    const store = flow.store!;
    const { setNodes, setEdges } = store.getState();
    const held: { nodes?: Parameters<typeof setNodes>[0]; edges?: Parameters<typeof setEdges>[0] } = {};
    store.setState({ setNodes: (nodes) => { held.nodes = nodes; }, setEdges: (edges) => { held.edges = edges; } });
    const heldIds = () => held.nodes?.map((node) => node.id);
    const release = () => act(() => {
      store.setState({ setNodes, setEdges });
      if (held.edges) setEdges(held.edges);
      if (held.nodes) setNodes(held.nodes);
    });
    return { heldIds, release };
  }

  async function openMap(focus = '') {
    await fitBy(() => open(`?team=team-1&project=project-1${focus}`));
    await mapShown();
  }

  it('re-fetches the Project and keeps the viewport, plates, focus and Show related, marking what changed', async () => {
    // A focus opened from the URL is centred at once, where a clicked one glides there.
    await openMap('&focus=X');
    await fitBy(() => {
      fireEvent.click(screen.getByRole('button', { name: 'Collapse all' }));
      fireEvent.click(screen.getByRole('checkbox', { name: 'Show related' }));
    });
    await waitFor(() => expect(card('T-A')).toBeNull());
    await waitFor(() => expect(card('T-R')).not.toBeNull());
    framesSettled();
    const viewport = transform();
    const search = window.location.search;
    graphAnswer = () => json(makeGraph([...graphOne.issues.map((issue) => (issue.id === 'X' ? { ...issue, assignee: 'Bo' } : issue)), makeIssue('Y')], graphOne.relations, graphOne.external));

    fireEvent.click(refreshButton());
    expect(refreshButton().disabled).toBe(true);
    expect((await notice()).textContent).toBe('1 changed · 1 new');
    await waitFor(() => expect(card('T-Y')).not.toBeNull());
    expect(wrapper('T-Y')?.classList.contains('refresh-added')).toBe(true);
    expect(wrapper('T-X')?.classList.contains('refresh-changed')).toBe(true);
    expect(card('T-X')?.textContent).toContain('Bo');
    expect(card('T-X')?.className).toContain('selected');
    expect(card('T-A')).toBeNull();
    expect(card('T-R')).not.toBeNull();
    // The refreshed map is on screen; a refit it asked for would land with these frames.
    framesSettled();
    expect(transform()).toBe(viewport);
    expect(window.location.search).toBe(search);
    await waitFor(() => expect(refreshButton().disabled).toBe(false));
    expect(screen.getByText('Project One: 5 tickets, 1 plates')).toBeTruthy();
  });

  it('fades a removed ticket out on the old map before the new one replaces it', async () => {
    await openMap();
    const exits = holdExits();
    graphAnswer = () => json(withoutX);
    fireEvent.click(refreshButton());
    expect((await notice()).textContent).toBe('1 removed · 1 link removed');
    await waitFor(() => expect(wrapper('T-X')?.classList.contains('refresh-removed')).toBe(true));
    expect(exits.timers).toHaveBeenCalledWith(expect.any(Function), 300);
    exits.release();
    await waitFor(() => expect(card('T-X')).toBeNull());
  });

  it('reads No changes and marks nothing when a second refresh finds nothing new', async () => {
    await openMap();
    graphAnswer = () => json(withoutX);
    fireEvent.click(refreshButton());
    await waitFor(() => expect(card('T-X')).toBeNull());
    await waitFor(() => expect(refreshButton().disabled).toBe(false));
    fireEvent.keyDown(document.body, { key: 'r' });
    await waitFor(() => expect(screen.getByRole('status').textContent).toBe('No changes'));
    await waitFor(() => expect(document.querySelector('.react-flow__node[class*="refresh-"]')).toBeNull());
  });

  it('keeps the map and shows the error when a refresh fails, until one succeeds', async () => {
    await openMap();
    graphAnswer = () => json({ error: { code: 'linear_rate_limited', message: 'Linear is rate limiting this key.' } }, 503);
    fireEvent.click(refreshButton());
    expect((await screen.findByRole('alert')).textContent).toBe('linear_rate_limited Linear is rate limiting this key.');
    expect(card('T-X')).not.toBeNull();
    expect(screen.queryByRole('status')).toBeNull();
    expect(refreshButton().disabled).toBe(false);
    graphAnswer = () => json(graphOne);
    fireEvent.click(refreshButton());
    expect((await notice()).textContent).toBe('No changes');
    expect(screen.queryByRole('alert')).toBeNull();
  });

  it('draws a map a refresh fetched after the first fetch failed, with nothing to compare', async () => {
    graphAnswer = () => json({ error: { code: 'linear_error', message: 'Linear failed.' } }, 502);
    open('?team=team-1&project=project-1');
    await screen.findByRole('alert');
    graphAnswer = () => json(graphOne);
    fireEvent.click(refreshButton());
    await mapShown();
    expect(screen.queryByRole('alert')).toBeNull();
    expect(screen.queryByRole('status')).toBeNull();
  });

  it('stays busy until the refreshed map has landed, so a second Refresh cannot drop the first one\'s marks', async () => {
    await openMap();
    const viewport = transform();
    const placeholders: string[] = [];
    const watch = new MutationObserver(() => {
      const shown = document.querySelector('.placeholder');
      if (shown !== null) placeholders.push(shown.textContent);
    });
    watch.observe(document.body, { childList: true, subtree: true });
    const exits = holdExits();
    graphAnswer = () => json(makeGraph(withoutX.issues.map((issue) => (issue.id === 'A' ? { ...issue, title: 'Renamed' } : issue)), withoutX.relations, withoutX.external));

    fireEvent.click(refreshButton());
    expect((await notice()).textContent).toBe('1 changed · 1 removed · 1 link removed');
    // The answer is in, but the old map still shows its removal fading while the new one lays out.
    await waitFor(() => expect(wrapper('T-X')?.classList.contains('refresh-removed')).toBe(true));
    expect(refreshButton().disabled).toBe(true);
    const fetches = vi.mocked(fetch).mock.calls.length;
    fireEvent.keyDown(document.body, { key: 'r' });
    fireEvent.click(refreshButton());
    expect(vi.mocked(fetch).mock.calls.length).toBe(fetches);

    // The new map is laid out and handed to the canvas, which has not drawn it yet: Refresh still waits.
    const drawing = holdDrawing();
    exits.release();
    await waitFor(() => expect(drawing.heldIds()).not.toContain('X'));
    expect(card('T-X')).not.toBeNull();
    expect(refreshButton().disabled).toBe(true);
    fireEvent.keyDown(document.body, { key: 'r' });
    fireEvent.click(refreshButton());
    expect(vi.mocked(fetch).mock.calls.length).toBe(fetches);

    drawing.release();
    await waitFor(() => expect(card('T-X')).toBeNull());
    expect(wrapper('T-A')?.classList.contains('refresh-changed')).toBe(true);
    expect(screen.getByRole('status').textContent).toBe('1 changed · 1 removed · 1 link removed');
    // The refreshed map is on screen; a refit it asked for would land with these frames.
    framesSettled();
    expect(transform()).toBe(viewport);
    await waitFor(() => expect(refreshButton().disabled).toBe(false));
    watch.disconnect();
    expect(placeholders).toEqual([]);
  });

  it('cannot refresh while the Project\'s map is first loading', async () => {
    open('?team=team-1&project=project-1');
    expect(refreshButton().disabled).toBe(true);
    await mapShown();
    await waitFor(() => expect(refreshButton().disabled).toBe(false));
  });

  it('frees Refresh on leaving a Project mid-refresh, and drops that answer on coming back', async () => {
    await openMap();
    const answer = deferred<Response>();
    vi.mocked(fetch).mockImplementationOnce(() => answer.promise);
    fireEvent.click(refreshButton());
    const go = (search: string) =>
      act(() => {
        window.history.pushState(null, '', `/${search}`);
        window.dispatchEvent(new PopStateEvent('popstate'));
      });
    go('?team=team-1&project=project-2');
    await waitFor(() => expect(card('T-E')).not.toBeNull());
    await waitFor(() => expect(refreshButton().disabled).toBe(false));
    go('?team=team-1&project=project-1');
    await mapShown();
    await act(async () => {
      answer.resolve(json(withoutX));
      await new Promise((settle) => setTimeout(settle, 20));
    });
    expect(card('T-X')).not.toBeNull();
    expect(screen.queryByRole('status')).toBeNull();
  });

  it('cannot refresh before a Project is chosen', async () => {
    open('?team=team-1');
    await listed('Project One');
    expect(refreshButton().disabled).toBe(true);
  });

  it('drops a refresh answer for a Project it has left', async () => {
    await openMap();
    const answer = deferred<Response>();
    graphAnswer = () => json(withoutX);
    vi.mocked(fetch).mockImplementationOnce(() => answer.promise);
    fireEvent.click(refreshButton());
    act(() => {
      window.history.pushState(null, '', '/?team=team-1&project=project-2');
      window.dispatchEvent(new PopStateEvent('popstate'));
    });
    await waitFor(() => expect(card('T-E')).not.toBeNull());
    await act(async () => {
      answer.resolve(json(withoutX));
      await new Promise((settle) => setTimeout(settle, 20));
    });
    expect(screen.getByText('Project Two: 1 tickets, 0 plates')).toBeTruthy();
    expect(screen.queryByRole('status')).toBeNull();
  });

  it('with reduced motion swaps the map at once and rings what changed without old looks', async () => {
    vi.stubGlobal('matchMedia', (query: string) => ({ matches: query === '(prefers-reduced-motion: reduce)', addEventListener: () => undefined, removeEventListener: () => undefined }));
    await openMap();
    const timers = vi.spyOn(window, 'setTimeout');
    graphAnswer = () => json(makeGraph(withoutX.issues.map((issue) => (issue.id === 'A' ? { ...issue, title: 'Renamed' } : issue)), withoutX.relations, withoutX.external));
    fireEvent.click(refreshButton());
    await waitFor(() => expect(card('T-X')).toBeNull());
    expect(wrapper('T-A')?.querySelector('.refresh-ring')).not.toBeNull();
    expect(document.querySelector('.refresh-ghost')).toBeNull();
    expect(document.querySelector('.refresh-glide')).toBeNull();
    expect(timers).not.toHaveBeenCalledWith(expect.any(Function), 300);
  });
});

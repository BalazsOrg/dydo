import { act, fireEvent, render, screen, waitFor } from '@testing-library/react';
import ELK from 'elkjs/lib/elk.bundled.js';
import { expect, vi } from 'vitest';
import type { Graph, Project, Team } from '../api/types';
import { blocks, makeGraph, makeIssue, related } from '../graph/testIssues';
import { App } from './App';
import { flow } from './recordingFlow';

export const teams: Team[] = [
  { id: 'team-1', key: 'T', name: 'Team One' },
  { id: 'team-2', key: 'U', name: 'Team Two' },
];
export const projects: Project[] = [{ id: 'project-1', name: 'Project One', url: 'https://linear.app/p1', status: { name: 'In Progress', type: 'started' }, targetDate: null, completedAt: null, canceledAt: null }];
const otherProject = { id: 'project-2', name: 'Project Two' };

export const graphOne: Graph = makeGraph(
  [
    makeIssue('P', { type: 'started' }),
    makeIssue('A', { parentId: 'P' }),
    makeIssue('B', { parentId: 'P', type: 'completed' }),
    makeIssue('X', { assignee: 'Ada' }),
  ],
  [blocks('E', 'X'), blocks('N', 'A'), related('X', 'B'), related('R', 'X')],
  [
    makeIssue('E', { type: 'started', team: { id: 'team-2', key: 'U' }, project: otherProject }),
    makeIssue('N', { type: 'completed', project: null }),
    makeIssue('R', { project: otherProject }),
  ],
);
export const graphTwo: Graph = { ...makeGraph([makeIssue('E', { team: { id: 'team-2', key: 'U' }, project: otherProject })]), project: { ...otherProject, url: 'u' } };
export const graphTwoNested: Graph = {
  ...graphTwo,
  issues: [makeIssue('Q', { team: { id: 'team-2', key: 'U' }, project: otherProject }), makeIssue('E', { parentId: 'Q', team: { id: 'team-2', key: 'U' }, project: otherProject })],
};

export const served = { graph: () => json(graphOne), graphTwo: () => json(graphTwo) };

export function stubAppApi() {
  served.graph = () => json(graphOne);
  served.graphTwo = () => json(graphTwo);
  vi.stubGlobal(
    'fetch',
    vi.fn((input: string) => {
      const url = new URL(input, 'http://localhost');
      if (url.pathname === '/api/saved') return Promise.resolve(json({ snapshot: null }));
      if (url.pathname === '/api/teams') return Promise.resolve(json({ teams }));
      if (url.pathname === '/api/projects') return Promise.resolve(json({ projects: url.searchParams.get('team') === 'team-1' ? projects : [] }));
      return Promise.resolve(url.searchParams.get('project') === 'project-2' ? served.graphTwo() : served.graph());
    }),
  );
}

export function json(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), { status });
}

export function restoreAppApi() {
  vi.unstubAllGlobals();
  window.history.replaceState(null, '', '/');
}

export function open(search: string) {
  window.history.replaceState(null, '', `/${search}`);
  return render(<App elk={new ELK()} />);
}

export async function listed(name: string) {
  fireEvent.click(projectPicker());
  await screen.findByRole('option', { name });
  fireEvent.keyDown(screen.getByRole('combobox', { name: 'Search Projects' }), { key: 'Escape' });
}

export function chooseProject(name: string) {
  fireEvent.click(projectPicker());
  fireEvent.click(screen.getByRole('option', { name }));
}

export const projectPicker = () => screen.getByRole('button', { name: /^Project / });

export async function mapShown() {
  await waitFor(() => expect(card('T-X')).not.toBeNull());
}

export const card = (identifier: string) => document.querySelector(`[data-identifier="${identifier}"]`);

export function deferred<T>() {
  let resolve: (value: T) => void = () => undefined;
  let reject: (reason: Error) => void = () => undefined;
  const promise = new Promise<T>((settle, fail) => {
    resolve = settle;
    reject = fail;
  });
  return { promise, resolve, reject };
}

let frames = new Map<number, FrameRequestCallback>();

export function holdFrames() {
  frames = new Map();
  let last = 0;
  vi.stubGlobal('requestAnimationFrame', (run: FrameRequestCallback) => {
    frames.set(++last, run);
    return last;
  });
  vi.stubGlobal('cancelAnimationFrame', (handle: number) => frames.delete(handle));
}

export function framesSettled() {
  for (let round = 0; round < 20; round++) {
    act(() => runFrames());
    if (frames.size === 0) return;
  }
  throw new Error('Animation frames keep asking for more frames.');
}

export async function fitBy(operation: () => unknown) {
  const before = flow.moveEnds.length;
  await operation();
  await waitFor(() => {
    runFrames();
    expect(flow.moveEnds.length).toBeGreaterThan(before);
  });
}

export function runFrames() {
  for (let round = 0; frames.size > 0; round++) {
    if (round === 20) throw new Error('Animation frames keep asking for more frames.');
    const due = [...frames.values()];
    frames.clear();
    for (const run of due) run(performance.now());
  }
}

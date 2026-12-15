import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import ELK from 'elkjs/lib/elk.bundled.js';
import { expect } from 'vitest';
import type { Graph, Project, Team } from '../../api/types';
import { blocks, makeGraph, makeIssue, related } from '../../graph/testIssues';
import { App } from '../App';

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

export function json(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), { status });
}

export function open(search: string) {
  window.history.replaceState(null, '', `/${search}`);
  return render(<App elk={new ELK()} />);
}

/** Opens the Project picker, waits until it lists `name`, and closes it again. */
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

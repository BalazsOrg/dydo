import { readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { describe, expect, it } from 'vitest';
import type { Graph, Issue, Project } from '../src/api/types';
import { describeDiff, diffGraphs } from '../src/graph/graphDiff';
import { pickableIds } from '../src/graph/rules';
import { loadGraph } from './loadGraph';

const load = <T>(name: string): T => JSON.parse(readFileSync(join(import.meta.dirname, name), 'utf-8')) as T;
const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/;
const STATE_TYPES = ['triage', 'backlog', 'unstarted', 'started', 'completed', 'canceled', 'duplicate'];
const graphs = readdirSync(import.meta.dirname).filter((name) => name.startsWith('graph-'));

/** An issue as its file holds it: the contract's fields but the three that `loadGraph` derives. */
function expectCapturedIssue(issue: Issue): void {
  expect(Object.keys(issue).sort()).toEqual(['assignee', 'id', 'identifier', 'labels', 'parentId', 'project', 'state', 'team', 'title', 'url']);
  expect(issue.id).toMatch(UUID);
  expect(STATE_TYPES).toContain(issue.state.type);
  expect(issue.state.color).toMatch(/^#[0-9a-f]{6}$/);
  expect(issue.url).toMatch(/^https:\/\/linear\.app\//);
  issue.labels.forEach((label) => {
    expect(Object.keys(label).sort()).toEqual(['color', 'name']);
    expect(label.color).toMatch(/^#[0-9A-F]{6}$/);
  });
}

describe.each(graphs)('%s', (name) => {
  const graph = load<Graph>(name);
  const ids = new Set([...graph.issues, ...graph.external].map((issue) => issue.id));

  it('holds contract-shaped issues only', () => {
    expect(Object.keys(graph).sort()).toEqual(['external', 'issues', 'project', 'relations']);
    [...graph.issues, ...graph.external].forEach(expectCapturedIssue);
    graph.issues.forEach((issue) => expect(issue.project?.id).toBe(graph.project.id));
    graph.external.forEach((issue) => expect(issue.project?.id).not.toBe(graph.project.id));
  });

  it('keeps unique relations whose ends are all present', () => {
    expect(new Set(graph.relations.map((relation) => relation.id)).size).toBe(graph.relations.length);
    graph.relations.forEach((relation) => {
      expect(['blocks', 'related']).toContain(relation.type);
      expect(ids.has(relation.from) && ids.has(relation.to)).toBe(true);
    });
  });
});

describe('large fixture', () => {
  it('has the 150+ issues, plates and blockers acceptance criterion 1 needs', () => {
    const graph = loadGraph('graph-large.json');
    expect(graph.issues.length).toBeGreaterThanOrEqual(150);
    expect(graph.issues.some((issue) => issue.parentId !== null)).toBe(true);
    expect(graph.relations.some((relation) => relation.type === 'blocks')).toBe(true);
  });
});

describe('scenario fixtures', () => {
  const scenario = loadGraph('graph-scenario.json');
  const byIdentifier = (graph: Graph, identifier: string) =>
    [...graph.issues, ...graph.external].find((issue) => issue.identifier === identifier) as Issue;
  const pickable = (graph: Graph) => [...pickableIds(graph)].map((id) => graph.issues.find((issue) => issue.id === id)?.identifier);

  it('holds every case acceptance criteria 2 to 4 need', () => {
    expect(pickable(scenario)).toEqual(['DYD-268']);
    expect(byIdentifier(scenario, 'DYD-9001')).toMatchObject({ assignee: 'Balazs', state: { type: 'unstarted' } });
    const blockers = (identifier: string) =>
      scenario.relations.filter((relation) => relation.type === 'blocks' && relation.to === byIdentifier(scenario, identifier).id).map((relation) => relation.from);
    expect(blockers('DYD-267')).toContain(byIdentifier(scenario, 'DYD-261').id);
    expect(byIdentifier(scenario, 'DYD-261').state.type).toBe('completed');
    expect(blockers('DYD-271')).toContain(byIdentifier(scenario, 'DYD-217').id);
    expect(byIdentifier(scenario, 'DYD-217').project).not.toBeNull();
    expect(blockers('DYD-272')).toContain(byIdentifier(scenario, 'DYD-198').id);
    expect(byIdentifier(scenario, 'DYD-198').project).toBeNull();
    expect(scenario.relations.some((relation) => relation.type === 'related')).toBe(true);
  });

  it('refreshes into several changed, added and removed issues and a changed blocking link', () => {
    const refreshed = loadGraph('graph-scenario-refreshed.json');
    const diff = diffGraphs(scenario, refreshed);
    const identifiers = (graph: Graph, ids: Iterable<string>) => [...ids].map((id) => [...graph.issues, ...graph.external].find((issue) => issue.id === id)?.identifier).sort();
    expect(Object.fromEntries([...diff.changed].map(([id, fields]) => [identifiers(scenario, [id])[0], fields]))).toEqual({
      'DYD-263': ['state', 'inside'],
      'DYD-264': ['state', 'inside'],
      'DYD-265': ['state', 'inside'],
      'DYD-266': ['title', 'labels'],
      'DYD-268': ['state', 'assignee', 'pickable'],
    });
    expect(identifiers(refreshed, diff.added)).toEqual(['DYD-290', 'DYD-291']);
    expect(identifiers(scenario, diff.removed)).toEqual(['DYD-262', 'DYD-9001']);
    expect(describeDiff(diff)).toBe('5 changed · 2 new · 2 removed · 2 links added · 1 link removed');
  });

  it('holds cards with none, one, two, three and five labels, a chip too wide to fit, and one long label', () => {
    const counts = new Set(scenario.issues.map((issue) => issue.labels.length));
    expect([...counts].sort((a, b) => a - b)).toEqual([0, 1, 2, 3, 5]);
    const names = (identifier: string) => byIdentifier(scenario, identifier).labels.map((label) => label.name);
    expect(names('DYD-269')).toEqual(['Merge', 'AFK', 'Needs human']);
    expect(names('DYD-270')).toEqual(['Merge', 'AFK', 'HITL']);
    expect(names('DYD-271')).toEqual(['Merge', 'AFK', 'HITL', 'Bug', 'Walkthrough']);
    expect(byIdentifier(scenario, 'DYD-272').labels.map((label) => label.name.length > 40)).toEqual([false, true]);
  });

  it.each(['graph-scenario-assigned.json', 'graph-scenario-blocked.json'])('%s removes the pickable marker', (name) => {
    expect(pickable(loadGraph(name))).toEqual([]);
  });
});

describe('selector and error fixtures', () => {
  it('lists teams and Projects sorted by name', () => {
    const names = (items: { name: string }[]) => items.map((item) => item.name);
    const teams = load<{ teams: { name: string }[] }>('teams.json').teams;
    const projects = load<{ projects: { name: string }[] }>('projects-dydo.json').projects;
    expect(names(teams)).toEqual([...names(teams)].sort());
    expect(names(projects)).toEqual([...names(projects)].sort());
  });

  it('holds Projects in the contract shape covering every picker rule', () => {
    const projects = load<{ projects: Project[] }>('projects-dydo.json').projects;
    const today = '2026-09-27';
    const ofType = (type: string) => projects.filter((project) => project.status.type === type);
    projects.forEach((project) => {
      expect(Object.keys(project).sort()).toEqual(['canceledAt', 'completedAt', 'id', 'name', 'status', 'targetDate', 'url']);
      expect(project.id).toMatch(UUID);
      expect(project.targetDate ?? '2026-01-01').toMatch(/^\d{4}-\d{2}-\d{2}$/);
      expect(project.completedAt !== null).toBe(project.status.type === 'completed');
      expect(project.canceledAt !== null).toBe(project.status.type === 'canceled');
    });
    for (const type of ['started', 'planned', 'paused', 'backlog']) expect(ofType(type).length).toBeGreaterThan(0);
    const open = projects.filter((project) => !['completed', 'canceled'].includes(project.status.type));
    expect(open.some((project) => project.targetDate !== null && project.targetDate < today)).toBe(true);
    expect(open.some((project) => project.targetDate !== null && project.targetDate > today)).toBe(true);
    expect(open.some((project) => project.targetDate?.startsWith('2027'))).toBe(true);
    expect(open.some((project) => project.targetDate === null)).toBe(true);
    expect(ofType('completed').length).toBeGreaterThan(5);
    expect(ofType('canceled').length).toBeGreaterThanOrEqual(1);
  });

  it('holds an error envelope', () => {
    expect(load<{ error: { code: string } }>('error-linear-auth.json').error.code).toBe('linear_auth');
  });
});

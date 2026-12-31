import type { Graph, Issue, Relation } from '../api/types';
import { insideOf } from './inside';
import { pickableIds } from './rules';

export type ChangedField = 'state' | 'assignee' | 'title' | 'identifier' | 'project' | 'parent' | 'labels' | 'pickable' | 'now' | 'due' | 'inside' | 'closedBlockers';

export interface Block {
  from: string;
  to: string;
}

export interface GraphDiff {
  changed: ReadonlyMap<string, ChangedField[]>;
  added: ReadonlySet<string>;
  removed: ReadonlySet<string>;
  addedBlocks: Block[];
  removedBlocks: Block[];
}

export function diffGraphs(before: Graph, after: Graph): GraphDiff {
  const old = issuesById(before);
  const now = issuesById(after);
  const outside = { before: new Set(before.external.map(({ id }) => id)), after: new Set(after.external.map(({ id }) => id)) };
  const pickable = { before: pickableIds(before), after: pickableIds(after) };
  const inside = { before: insideOf(before), after: insideOf(after) };
  const changed = new Map<string, ChangedField[]>();
  for (const [id, issue] of now) {
    const was = old.get(id);
    if (was === undefined) continue;
    const fields = changedFields(was, issue, pickable.before.has(id) !== pickable.after.has(id));
    if (outside.before.has(id) !== outside.after.has(id) ||
        (outside.after.has(id) && (was.project?.id !== issue.project?.id || was.project?.name !== issue.project?.name))) fields.push('project');
    if (JSON.stringify(inside.before.get(id)) !== JSON.stringify(inside.after.get(id))) fields.push('inside');
    if (fields.length > 0) changed.set(id, fields);
  }
  const oldBlocks = blocksOf(before.relations);
  const newBlocks = blocksOf(after.relations);
  return {
    changed,
    added: new Set([...now.keys()].filter((id) => !old.has(id))),
    removed: new Set([...old.keys()].filter((id) => !now.has(id))),
    addedBlocks: [...newBlocks].filter(([key]) => !oldBlocks.has(key)).map(([, block]) => block),
    removedBlocks: [...oldBlocks].filter(([key]) => !newBlocks.has(key)).map(([, block]) => block),
  };
}

export function describeDiff(diff: GraphDiff): string {
  const counts: [number, string, string][] = [
    [diff.changed.size, 'changed', 'changed'],
    [diff.added.size, 'new', 'new'],
    [diff.removed.size, 'removed', 'removed'],
    [diff.addedBlocks.length, 'link added', 'links added'],
    [diff.removedBlocks.length, 'link removed', 'links removed'],
  ];
  const parts = counts.filter(([count]) => count > 0).map(([count, one, many]) => `${count} ${count === 1 ? one : many}`);
  return parts.length === 0 ? 'No changes' : parts.join(' · ');
}

function issuesById(graph: Graph): Map<string, Issue> {
  return new Map([...graph.issues, ...graph.external].map((issue) => [issue.id, issue]));
}

function changedFields(was: Issue, now: Issue, pickable: boolean): ChangedField[] {
  const differs: [ChangedField, boolean][] = [
    ['state', was.state.name !== now.state.name || was.state.type !== now.state.type || was.state.color !== now.state.color],
    ['assignee', was.assignee !== now.assignee],
    ['title', was.title !== now.title],
    ['identifier', was.identifier !== now.identifier],
    ['parent', was.parentId !== now.parentId],
    ['labels', labelSet(was) !== labelSet(now)],
    ['pickable', pickable],
    ['now', JSON.stringify(was.now) !== JSON.stringify(now.now)],
    ['closedBlockers', JSON.stringify(was.closedBlockers ?? []) !== JSON.stringify(now.closedBlockers ?? [])],
    ['due', was.dueDate !== now.dueDate],
  ];
  return differs.filter(([, differ]) => differ).map(([field]) => field);
}

function labelSet(issue: Issue): string {
  return JSON.stringify(issue.labels.map(({ name, color }) => `${color} ${name}`).sort((a, b) => a.localeCompare(b)));
}

function blocksOf(relations: Relation[]): Map<string, Block> {
  return new Map(
    relations.filter((relation) => relation.type === 'blocks').map(({ from, to }) => [`${from}->${to}`, { from, to }]),
  );
}

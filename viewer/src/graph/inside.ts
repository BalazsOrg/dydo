import type { Graph, Issue } from '../api/types';
import { isClosed } from './rules';
import { IssueTree } from './tree';

export interface Inside {
  closed: number;
  review: number;
  running: number;
  waiting: number;
  total: number;
  state: Issue['state'];
}

export type Stage = 'closed' | 'review' | 'running' | 'waiting';

export function projectTotals(graph: Graph): Pick<Inside, Stage> {
  const inside = insideOf(graph);
  const totals = { closed: 0, review: 0, running: 0, waiting: 0 };
  for (const issue of graph.issues) totals[stageOf(inside.get(issue.id)?.state ?? issue.state)] += 1;
  return { ...totals, closed: 0 };
}

export function insideOf(graph: Graph): Map<string, Inside> {
  const parents = new Set(graph.issues.map(({ id }) => id));
  const children = graph.external.filter((issue) => !isClosed(issue) && issue.parentId !== null && parents.has(issue.parentId));
  const tree = new IssueTree([...graph.issues, ...children]);
  const found = new Map<string, Inside>();
  const visit = (issue: Issue): Issue['state'][] => {
    const states = tree.children(issue.id).flatMap((child) => {
      const under = visit(child);
      return [found.get(child.id)?.state ?? child.state, ...under];
    });
    const hidden = tree.descendants(issue.id).reduce((sum, under) => sum + under.closedInside, issue.closedInside);
    if (states.length + hidden > 0) {
      const count = (stage: Stage) => states.filter((state) => stageOf(state) === stage).length;
      const closed = count('closed') + hidden;
      found.set(issue.id, { closed, review: count('review'), running: count('running'), waiting: count('waiting'), total: states.length + hidden, state: shownState(issue.state, states) });
    }
    return states;
  };
  tree.roots().forEach(visit);
  return found;
}

function shownState(own: Issue['state'], inside: Issue['state'][]): Issue['state'] {
  if (stageOf(own) === 'running') return own;
  const moving = inside.find((state) => stageOf(state) === 'running');
  return moving ?? (stageOf(own) === 'review' ? own : (inside.find((state) => stageOf(state) === 'review') ?? own));
}

export function stageOf(state: Issue['state']): Stage {
  if (isClosed({ state })) return 'closed';
  if (state.type !== 'started') return 'waiting';
  return /review/i.test(state.name) ? 'review' : 'running';
}

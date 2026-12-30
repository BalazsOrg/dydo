import type { Graph, Issue } from '../api/types';
import { isClosed } from './rules';
import { IssueTree } from './tree';

/** How far the work inside a ticket is, over its sub-tickets at any depth, and the status that work gives it. */
export interface Inside {
  closed: number;
  review: number;
  running: number;
  waiting: number;
  total: number;
  /** Linear's own status, unless something inside moves that it does not say. */
  state: Issue['state'];
}

export type Stage = 'closed' | 'review' | 'running' | 'waiting';

/** The Project's open tickets by stage, each by the status its card shows. What closed long ago is not counted, as it is not read. */
export function projectTotals(graph: Graph): Pick<Inside, Stage> {
  const inside = insideOf(graph);
  const totals = { closed: 0, review: 0, running: 0, waiting: 0 };
  for (const issue of graph.issues) totals[stageOf(inside.get(issue.id)?.state ?? issue.state)] += 1;
  return { ...totals, closed: 0 };
}

/** Every ticket that holds sub-tickets, by id. A sub-ticket counts by the status its own card shows. */
export function insideOf(graph: Graph): Map<string, Inside> {
  const tree = new IssueTree(graph.issues);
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

/** Work in progress inside wins over everything Linear says of the ticket itself, and work in review over all but progress. */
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

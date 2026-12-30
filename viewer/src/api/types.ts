// The HTTP API contract shared with `dydo map` (plan §3, "HTTP API contract").

export interface Team {
  id: string;
  key: string;
  name: string;
}

export interface Project {
  id: string;
  name: string;
  url: string;
  status: { name: string; type: string };
  /** Linear's timeless date, `yyyy-mm-dd`. */
  targetDate: string | null;
  /** ISO timestamps. */
  completedAt: string | null;
  canceledAt: string | null;
}

export type StateType = 'triage' | 'backlog' | 'unstarted' | 'started' | 'completed' | 'canceled' | 'duplicate';

export interface Issue {
  id: string;
  identifier: string;
  title: string;
  url: string;
  state: { name: string; type: StateType; color: string };
  assignee: string | null;
  parentId: string | null;
  team: { id: string; key: string };
  project: { id: string; name: string } | null;
  /** In Linear's order; empty when the issue has none. `color` is Linear's hex. */
  labels: { name: string; color: string }[];
  /** ISO timestamps; `closedAt` is null while the issue is open. */
  createdAt: string;
  closedAt: string | null;
  /** A day, such as `2027-01-02`. */
  dueDate: string | null;
  /** The started sub-issues and Reviews, as `dydo survey board` names them; null when there is none, and for an issue outside the Project. */
  now: Part[] | null;
  /** The closed sub-tickets, at any depth, that the map leaves out; each counts at the nearest ticket above it on the map. */
  closedInside: number;
  /** The closed tickets that blocked it and that the map leaves out; null when there is none. */
  closedBlockers: Part[] | null;
}

/** A ticket by name alone. */
export interface Part {
  identifier: string;
  title: string;
}

export interface Relation {
  id: string;
  type: 'blocks' | 'related';
  from: string;
  to: string;
}

export interface Graph {
  project: { id: string; name: string; url: string };
  issues: Issue[];
  external: Issue[];
  relations: Relation[];
}

export interface Snapshot { graph: Graph; fetchedAt: string }

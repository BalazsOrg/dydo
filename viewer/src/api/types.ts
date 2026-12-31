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
  targetDate: string | null;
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
  labels: { name: string; color: string }[];
  createdAt: string;
  closedAt: string | null;
  dueDate: string | null;
  now: Part[] | null;
  closedInside: number;
  closedBlockers: Part[] | null;
}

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

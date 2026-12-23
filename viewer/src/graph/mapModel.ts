import type { Graph, Issue, Relation } from '../api/types';
import { mapOrder, type MapOrder, type SiblingLink } from './mapOrder';
import { isClosed, pickableIds } from './rules';

export type MapNodeKind = 'issue' | 'plate' | 'external';

export interface MapNode {
  id: string;
  kind: MapNodeKind;
  issue: Issue;
  /** The visible plate holding this node, or null at top level. */
  parentId: string | null;
  pickable: boolean;
  closed: boolean;
  collapsed: boolean;
  /** Sub-issues at any depth, for plates. */
  descendants: number;
}

export interface MapEdge {
  id: string;
  type: Relation['type'];
  source: string;
  target: string;
  muted: boolean;
}

/** The cards of the top level, whose `plate` is null, or those in one expanded plate, in the order they are laid out. */
export interface MapLevel {
  plate: string | null;
  order: MapOrder;
  links: LevelLink[];
}

/** An edge as seen on the innermost level that holds both its ends. */
export interface LevelLink extends SiblingLink {
  edge: MapEdge;
  source: EdgeEnd;
  target: EdgeEnd;
}

/** One end of an edge, and the nodes that lead to it: the outermost card it is reached through first, its own node last. */
export interface EdgeEnd {
  edge: string;
  side: 'source' | 'target';
  path: string[];
}

export interface MapModel {
  /** Parents precede their children, as React Flow requires. */
  nodes: MapNode[];
  edges: MapEdge[];
  /** Each plate's level follows those of the plates inside it. */
  levels: MapLevel[];
  /** The inner end of each edge between a plate and an issue inside it; its path starts at that plate. */
  inside: EdgeEnd[];
}

export interface ViewOptions {
  collapsed: ReadonlySet<string>;
  showRelated: boolean;
}

/** Turns a contract Graph into the visible map: plates, re-anchored edges and the order of every level. */
export function buildMapModel(graph: Graph, view: ViewOptions): MapModel {
  const tree = new IssueTree(graph.issues);
  const pickable = pickableIds(graph);
  const edges = visibleEdges(graph, view, tree);
  const linkedExternal = new Set(edges.flatMap((edge) => [edge.source, edge.target]));

  const nodes: MapNode[] = [];
  const visit = (issue: Issue, parentId: string | null): void => {
    const children = tree.children(issue.id);
    const collapsed = children.length > 0 && view.collapsed.has(issue.id);
    nodes.push({
      id: issue.id,
      kind: children.length > 0 ? 'plate' : 'issue',
      issue,
      parentId,
      pickable: pickable.has(issue.id),
      closed: isClosed(issue),
      collapsed,
      descendants: tree.descendantCount(issue.id),
    });
    if (!collapsed) children.forEach((child) => visit(child, issue.id));
  };
  tree.roots().forEach((root) => visit(root, null));
  graph.external
    .filter((issue) => linkedExternal.has(issue.id))
    .forEach((issue) =>
      nodes.push({ id: issue.id, kind: 'external', issue, parentId: null, pickable: false, closed: isClosed(issue), collapsed: false, descendants: 0 }),
    );

  return { nodes, edges, ...levelsOf(nodes, edges, tree) };
}

export function platesAbove(graph: Graph, id: string): string[] {
  return new IssueTree(graph.issues).ancestors(id);
}

function visibleEdges(graph: Graph, view: ViewOptions, tree: IssueTree): MapEdge[] {
  const byId = new Map([...graph.issues, ...graph.external].map((issue) => [issue.id, issue]));
  const edges = new Map<string, MapEdge>();
  for (const relation of graph.relations) {
    if (relation.type === 'related' && !view.showRelated) continue;
    const source = tree.anchor(relation.from, view.collapsed);
    const target = tree.anchor(relation.to, view.collapsed);
    if (source === target) continue;
    const blocker = byId.get(relation.from);
    const muted = relation.type === 'blocks' && blocker !== undefined && isClosed(blocker);
    const id = edgeId(relation.type, source, target);
    const existing = edges.get(id);
    edges.set(id, { id, type: relation.type, source, target, muted: muted && (existing?.muted ?? true) });
  }
  return [...edges.values()];
}

export function edgeId(type: Relation['type'], source: string, target: string): string {
  return `${type}:${source}->${target}`;
}

/** The top level and each expanded plate's, all ordered by the same rule. */
function levelsOf(nodes: MapNode[], edges: MapEdge[], tree: IssueTree): Pick<MapModel, 'levels' | 'inside'> {
  const openedAt = new Map(nodes.map((node) => [node.id, node.kind === 'external' ? Infinity : Date.parse(node.issue.createdAt)]));
  const links = new Map<string | null, LevelLink[]>();
  const inside: EdgeEnd[] = [];
  for (const edge of edges) {
    const source = tree.path(edge.source);
    const target = tree.path(edge.target);
    const shared = source.filter((id, index) => id === target[index]).length;
    const end = (side: EdgeEnd['side'], path: string[], from: number): EdgeEnd => ({ edge: edge.id, side, path: path.slice(from) });
    const from = source[shared];
    const to = target[shared];
    if (from === undefined || to === undefined) {
      inside.push(from === undefined ? end('target', target, shared - 1) : end('source', source, shared - 1));
      continue;
    }
    const plate = source[shared - 1] ?? null;
    const link = { from, to, blocks: edge.type === 'blocks', edge, source: end('source', source, shared), target: end('target', target, shared) };
    links.set(plate, [...(links.get(plate) ?? []), link]);
  }
  const plates = nodes.filter((node) => node.kind === 'plate' && !node.collapsed).map((node) => node.id);
  const levels = [null, ...plates].reverse().map((plate) => ({
    plate,
    links: links.get(plate) ?? [],
    order: mapOrder(
      nodes.filter((node) => node.parentId === plate).map((node) => node.id),
      links.get(plate) ?? [],
      (id) => openedAt.get(id) ?? Infinity,
    ),
  }));
  return { levels, inside };
}

class IssueTree {
  private readonly parent = new Map<string, string>();
  private readonly childMap = new Map<string, Issue[]>();
  private readonly issues: Issue[];

  constructor(issues: Issue[]) {
    this.issues = issues;
    const ids = new Set(issues.map((issue) => issue.id));
    for (const issue of issues) {
      if (issue.parentId === null || !ids.has(issue.parentId)) continue;
      this.parent.set(issue.id, issue.parentId);
      this.childMap.set(issue.parentId, [...(this.childMap.get(issue.parentId) ?? []), issue]);
    }
  }

  roots(): Issue[] {
    return this.issues.filter((issue) => !this.parent.has(issue.id));
  }

  children(id: string): Issue[] {
    return this.childMap.get(id) ?? [];
  }

  descendantCount(id: string): number {
    return this.children(id).reduce((sum, child) => sum + 1 + this.descendantCount(child.id), 0);
  }

  /** The node an issue is drawn as: itself, or its outermost collapsed ancestor. */
  anchor(id: string, collapsed: ReadonlySet<string>): string {
    let anchor = id;
    for (let up = this.parent.get(id); up !== undefined; up = this.parent.get(up)) {
      if (collapsed.has(up)) anchor = up;
    }
    return anchor;
  }

  /** The issue and every issue above it, outermost first. */
  path(id: string): string[] {
    return [...this.ancestors(id).reverse(), id];
  }

  ancestors(id: string): string[] {
    const above: string[] = [];
    for (let up = this.parent.get(id); up !== undefined; up = this.parent.get(up)) above.push(up);
    return above;
  }
}

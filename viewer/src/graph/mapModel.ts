import type { Graph, Issue, Relation } from '../api/types';
import type { SiblingLink } from './columns';
import { mapOrder, type MapOrder } from './mapOrder';
import { isClosed, isShould, pickableIds } from './rules';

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
  signals: Signals;
}

/** What a card's chips warn of. */
export interface Signals {
  /** How many open shoulds sit under it, at any depth. */
  shoulds: number;
  /** The open blockers that are in no group with it: they sit outside the card that holds it. */
  blockers: Issue[];
  /** The quiet ones among it and its sub-issues. */
  quiet: Issue[];
}

export const NO_SIGNALS: Signals = { shoulds: 0, blockers: [], quiet: [] };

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

/** An edge as seen on the innermost level that holds both its ends. A related one runs from its left card to its right one. */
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
export function buildMapModel(answered: Graph, view: ViewOptions): MapModel {
  const graph = inOneOrder(answered);
  const tree = new IssueTree(graph.issues);
  const pickable = pickableIds(graph);
  const edges = visibleEdges(graph, view, tree);
  const blockers = blockersElsewhere(graph, view, tree);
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
      descendants: tree.descendants(issue.id).length,
      signals: {
        shoulds: tree.descendants(issue.id).filter((under) => !isClosed(under) && isShould(under)).length,
        blockers: blockers.get(issue.id) ?? [],
        quiet: [issue, ...tree.descendants(issue.id)].filter((under) => under.work?.quiet === true),
      },
    });
    if (!collapsed) children.forEach((child) => visit(child, issue.id));
  };
  tree.roots().forEach((root) => visit(root, null));
  graph.external
    .filter((issue) => linkedExternal.has(issue.id))
    .forEach((issue) =>
      nodes.push({ id: issue.id, kind: 'external', issue, parentId: null, pickable: false, closed: isClosed(issue), collapsed: false, descendants: 0, signals: NO_SIGNALS }),
    );

  return { nodes, edges, ...levelsOf(nodes, edges, tree) };
}

export function platesAbove(graph: Graph, id: string): string[] {
  return new IssueTree(graph.issues).ancestors(id);
}

/**
 * The graph with its tickets oldest first, and its relations by the tickets they join, so nothing drawn depends on the
 * order it came in. Tickets opened at one moment go by id, and one whose time cannot be read comes last.
 */
function inOneOrder(graph: Graph): Graph {
  const [issues, external] = [oldestFirst(graph.issues), oldestFirst(graph.external)];
  const places = new Map([...issues, ...external].map((issue, place) => [issue.id, place]));
  const placeOf = (id: string) => places.get(id) ?? places.size;
  const relations = [...graph.relations].sort((a, b) => placeOf(a.from) - placeOf(b.from) || placeOf(a.to) - placeOf(b.to) || byId(a, b));
  return { ...graph, issues, external, relations };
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

/** Each drawn card's open blockers from outside the plate it is in, by the card's id; those inside it are in its group. */
function blockersElsewhere(graph: Graph, view: ViewOptions, tree: IssueTree): Map<string, Issue[]> {
  const byId = new Map([...graph.issues, ...graph.external].map((issue) => [issue.id, issue]));
  const found = new Map<string, Issue[]>();
  for (const { type, from, to } of graph.relations) {
    const [blocker, blocked] = [byId.get(from), byId.get(to)];
    if (type !== 'blocks' || blocker === undefined || blocked === undefined || isClosed(blocker) || isClosed(blocked)) continue;
    const card = tree.anchor(to, view.collapsed);
    const plate = tree.path(card).at(-2);
    if (plate !== undefined && !tree.path(from).includes(plate)) found.set(card, [...new Set([...(found.get(card) ?? []), blocker])]);
  }
  return found;
}

/** The top level and each expanded plate's, all ordered by the same rule. */
function levelsOf(nodes: MapNode[], edges: MapEdge[], tree: IssueTree): Pick<MapModel, 'levels' | 'inside'> {
  const ages = new Map(oldestFirst(nodes.map((node) => node.issue)).map(({ id }, age) => [id, age]));
  const ageOf = (id: string) => ages.get(id) ?? ages.size;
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
    links.set(plate, [...(links.get(plate) ?? []), link.blocks || ageOf(from) < ageOf(to) ? link : turned(link)]);
  }
  const plates = nodes.filter((node) => node.kind === 'plate' && !node.collapsed).map((node) => node.id);
  const levels = [null, ...plates].reverse().map((plate) => {
    const own = links.get(plate) ?? [];
    const order = mapOrder(nodes.filter((node) => node.parentId === plate).map((node) => node.id), own);
    const columns = new Map([...(order.mainline === null ? [] : [order.mainline]), ...order.rest].flatMap((group) => [...group.columns]));
    const goesLeft = ({ from, to }: LevelLink) => (columns.get(from) ?? 0) > (columns.get(to) ?? 0);
    return { plate, order, links: own.map((link) => (!link.blocks && goesLeft(link) ? turned(link) : link)) };
  });
  return { levels, inside };
}

function oldestFirst(issues: Issue[]): Issue[] {
  const opened = (issue: Issue) => {
    const time = Date.parse(issue.createdAt);
    return Number.isNaN(time) ? Number.MAX_VALUE : time;
  };
  return [...issues].sort((a, b) => opened(a) - opened(b) || byId(a, b));
}

const byId = (a: { id: string }, b: { id: string }) => (a.id < b.id ? -1 : 1);

/** The same link the other way round. */
function turned({ from, to, source, target, ...link }: LevelLink): LevelLink {
  return { ...link, from: to, to: from, source: { ...target, side: 'source' }, target: { ...source, side: 'target' } };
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

  descendants(id: string): Issue[] {
    return this.children(id).flatMap((child) => [child, ...this.descendants(child.id)]);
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

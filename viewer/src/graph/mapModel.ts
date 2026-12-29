import type { Graph, Issue, Part, Relation } from '../api/types';
import type { SiblingLink } from './columns';
import { insideOf, stageOf, type Inside, type Stage } from './inside';
import { mapOrder, type MapGroup, type MapOrder } from './mapOrder';
import { isClosed, isShould, pickableIds } from './rules';
import { IssueTree } from './tree';

export type MapNodeKind = 'issue' | 'plate' | 'external';

export interface MapNode {
  id: string;
  /** A plate is a ticket that holds sub-tickets: it has a map of its own. */
  kind: MapNodeKind;
  /** Its state is the one the card shows: what moves inside a plate can say more than Linear does (`inside.state`). */
  issue: Issue;
  /** The expanded plate holding this node, or null on the level itself. */
  parentId: string | null;
  pickable: boolean;
  closed: boolean;
  /** What a plate holds; null for every other node. */
  inside: Inside | null;
  /** Whether a plate shows its sub-tickets in place, or null where it cannot. */
  expanded: boolean | null;
  /** Where an external ticket stands: in another ticket of the Project, or in another Project. */
  place: string | null;
  /** Linear's name for the ticket's status where the card shows another, as work inside it moves. */
  linearState: string | null;
  signals: Signals;
}

/** What a card's chips warn of. */
export interface Signals {
  /** How many open shoulds sit under it, at any depth. */
  shoulds: number;
  /** The open blockers no arrow comes from: outside the card that holds it, inside the ticket itself, or a ticket around it. */
  blockers: Issue[];
  /** The open tickets around it that it blocks, to which no arrow goes either. */
  blocks: Issue[];
  /** The ticket's own closed blockers that are not on this map. */
  passed: Part[];
  /** The quiet ones among it and its sub-issues. */
  quiet: Issue[];
}

export const NO_SIGNALS: Signals = { shoulds: 0, blockers: [], blocks: [], passed: [], quiet: [] };

export interface MapEdge {
  id: string;
  type: Relation['type'];
  source: string;
  target: string;
  muted: boolean;
}

/** The cards of the level itself, whose `plate` is null, or those in one expanded plate, in the order they are laid out. */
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
  /** The level itself comes last, as an expanded plate has to be laid out before what stands around it. */
  levels: MapLevel[];
}

export interface ViewOptions {
  /** The ticket whose own map this is, or null for the Project's. */
  at: string | null;
  /** The plates of this level shown expanded; other ids mean nothing here. */
  expanded: ReadonlySet<string>;
  showRelated: boolean;
}

/** Turns a contract Graph into one level of the map: its cards, those in its expanded plates, their links and their order. */
export function buildMapModel(answered: Graph, view: ViewOptions): MapModel {
  const whole = inOneOrder(answered);
  const { graph, passed } = withoutClosedOutside(levelOf(whole, view.at));
  const tree = new IssueTree(graph.issues);
  const everywhere = new IssueTree(whole.issues);
  const issueOf = new Map(whole.issues.map((issue) => [issue.id, issue]));
  const pickable = pickableIds(whole);
  const inside = insideOf(whole);
  const cards = new Cards(tree, view.expanded);
  const edges = visibleEdges(graph, view, cards);
  const blockers = blockersElsewhere(graph, cards);
  const around = linksAround(whole, everywhere, cards);
  const linkedExternal = new Set(edges.flatMap((edge) => [edge.source, edge.target]));

  const shown = (issue: Issue): Issue => ({ ...issue, state: inside.get(issue.id)?.state ?? issue.state });
  const visit = (issue: Issue, parentId: string | null): MapNode[] => {
    const under = tree.descendants(issue.id);
    const own = inside.get(issue.id) ?? null;
    const drawn = shown(issue);
    const expanded = parentId === null && under.length > 0 ? view.expanded.has(issue.id) : null;
    const node: MapNode = {
      id: issue.id,
      kind: own === null ? 'issue' : 'plate',
      issue: drawn,
      parentId,
      pickable: pickable.has(issue.id) && drawn.state.type === 'unstarted',
      closed: isClosed(drawn) && (own === null || own.closed === own.total),
      inside: own,
      expanded,
      place: null,
      linearState: drawn.state.name === issue.state.name ? null : issue.state.name,
      signals: {
        shoulds: under.filter((one) => !isClosed(one) && isShould(one)).length,
        blockers: [...(blockers.get(issue.id) ?? []), ...(around.blockers.get(issue.id) ?? [])],
        blocks: around.blocks.get(issue.id) ?? [],
        passed: [...(issue.closedBlockers ?? []), ...(passed.get(issue.id) ?? [])],
        quiet: [issue, ...under].filter((one) => one.work?.quiet === true),
      },
    };
    return [node, ...(expanded === true ? tree.children(issue.id).flatMap((child) => visit(child, issue.id)) : [])];
  };
  const placeOf = (issue: Issue): string => {
    const parent = issueOf.get(everywhere.parentOf(issue.id) ?? '');
    return parent === undefined ? (issue.project?.name ?? 'No project') : `${parent.identifier} ${parent.title}`;
  };
  const nodes = [
    ...tree.roots().flatMap((root) => visit(root, null)),
    ...graph.external
      .filter((issue) => linkedExternal.has(issue.id))
      .map((issue): MapNode => {
        const drawn = shown(issue);
        return { id: issue.id, kind: 'external', issue: drawn, parentId: null, pickable: false, closed: isClosed(drawn), inside: null, expanded: null, place: placeOf(issue), linearState: null, signals: NO_SIGNALS };
      }),
  ];
  return { nodes, edges, levels: levelsOf(nodes, edges, cards) };
}

/** Where a ticket's card stands: null for the Project's map, or the ticket whose map it is on. */
export function homeOf(graph: Graph, id: string): string | null {
  return new IssueTree(graph.issues).parentOf(id);
}

/** Every ticket that has a map of its own with something on it, by the ticket whose map its card stands on. */
export function platesOn(graph: Graph, at: string | null): string[] {
  const tree = new IssueTree(graph.issues);
  const cards = at === null ? tree.roots() : tree.children(at);
  return cards.filter((issue) => tree.children(issue.id).length > 0).map((issue) => issue.id);
}

/** The open tickets this one waits for, inside it too, and those that hold up a ticket above it from outside that one, oldest first. */
export function waitsFor(graph: Graph, at: string): Issue[] {
  const tree = new IssueTree(graph.issues);
  const frame = new Set(tree.path(at));
  const holdsUp = ({ type, from, to }: Relation) => type === 'blocks' && (to === at || (frame.has(to) && !tree.path(from).includes(to)));
  const blockers = new Set(graph.relations.filter(holdsUp).map(({ from }) => from));
  return oldestFirst([...graph.issues, ...graph.external].filter((issue) => blockers.has(issue.id) && !isClosed(issue)));
}

/** The tickets from the Project down to this one, itself last; none for one that is not on the map. */
export function pathTo(graph: Graph, at: string | null): Issue[] {
  const issues = new Map(graph.issues.map((issue) => [issue.id, issue]));
  return at === null || !issues.has(at) ? [] : new IssueTree(graph.issues).path(at).flatMap((id) => issues.get(id) ?? []);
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

/** A closed ticket outside the map is not drawn: each ticket it blocked only names it (`passed`). */
function withoutClosedOutside(level: Graph): { graph: Graph; passed: Map<string, Part[]> } {
  const gone = new Map(level.external.filter(isClosed).map((issue) => [issue.id, issue]));
  const passed = new Map<string, Part[]>();
  for (const { type, from, to } of level.relations) {
    const blocker = gone.get(from);
    if (type === 'blocks' && blocker !== undefined) passed.set(to, [...(passed.get(to) ?? []), blocker]);
  }
  const relations = level.relations.filter(({ from, to }) => !gone.has(from) && !gone.has(to));
  return { graph: { ...level, external: level.external.filter((issue) => !gone.has(issue.id)), relations }, passed };
}

/**
 * One ticket's map as a graph of its own: what it holds is all there is, and every ticket elsewhere that one of those is
 * linked to stands outside. The ticket itself and those above it are the map's frame: `linksAround` names a link to them.
 */
function levelOf(graph: Graph, at: string | null): Graph {
  if (at === null) return graph;
  const tree = new IssueTree(graph.issues);
  const issues = tree.descendants(at).map((issue) => (issue.parentId === at ? { ...issue, parentId: null } : issue));
  const held = new Set(issues.map((issue) => issue.id));
  const frame = new Set(tree.path(at));
  const external = [...graph.issues, ...graph.external].filter((issue) => !held.has(issue.id) && !frame.has(issue.id));
  const relations = graph.relations.filter(({ from, to }) => (held.has(from) || held.has(to)) && !frame.has(from) && !frame.has(to));
  return { ...graph, issues, external, relations };
}

function visibleEdges(graph: Graph, view: ViewOptions, cards: Cards): MapEdge[] {
  const byId = new Map([...graph.issues, ...graph.external].map((issue) => [issue.id, issue]));
  const edges = new Map<string, MapEdge>();
  for (const relation of graph.relations) {
    if (relation.type === 'related' && !view.showRelated) continue;
    const [source, target] = [cards.cardOf(relation.from), cards.cardOf(relation.to)];
    // Between a plate and what it holds there is no way for an arrow to go; `linksAround` names such a link instead.
    if (source === target || cards.plateOf(source) === target || cards.plateOf(target) === source) continue;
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
function blockersElsewhere(graph: Graph, cards: Cards): Map<string, Issue[]> {
  const byId = new Map([...graph.issues, ...graph.external].map((issue) => [issue.id, issue]));
  const found = new Map<string, Issue[]>();
  for (const { type, from, to } of graph.relations) {
    const [blocker, blocked] = [byId.get(from), byId.get(to)];
    if (type !== 'blocks' || blocker === undefined || blocked === undefined || isClosed(blocker) || isClosed(blocked)) continue;
    const card = cards.cardOf(to);
    const plate = cards.plateOf(card);
    if (plate !== null && cards.topOf(from) !== plate) found.set(card, [...new Set([...(found.get(card) ?? []), blocker])]);
  }
  return found;
}

/** The open blocking links between a ticket and one around it, at any depth, by the cards here that have to name them. */
function linksAround(whole: Graph, tree: IssueTree, cards: Cards): Record<'blockers' | 'blocks', Map<string, Issue[]>> {
  const open = new Map(whole.issues.filter((issue) => !isClosed(issue)).map((issue) => [issue.id, issue]));
  const found = { blockers: new Map<string, Issue[]>(), blocks: new Map<string, Issue[]>() };
  const name = (sign: keyof typeof found, card: string, issue: Issue) => found[sign].set(card, [...new Set([...(found[sign].get(card) ?? []), issue])]);
  const isAround = (id: string, inner: string) => id !== inner && tree.path(inner).includes(id);
  for (const { type, from, to } of whole.relations) {
    const [blocker, blocked] = [open.get(from), open.get(to)];
    if (type !== 'blocks' || blocker === undefined || blocked === undefined) continue;
    if (isAround(to, from)) {
      name('blockers', to, blocker);
      if (isAround(to, cards.cardOf(from))) name('blocks', cards.cardOf(from), blocked);
    } else if (isAround(from, to) && isAround(from, cards.cardOf(to))) name('blockers', cards.cardOf(to), blocker);
  }
  return found;
}

/** The level itself and that of each expanded plate, all ordered by the same rule. */
function levelsOf(nodes: MapNode[], edges: MapEdge[], cards: Cards): MapLevel[] {
  const ages = new Map(oldestFirst(nodes.map((node) => node.issue)).map(({ id }, age) => [id, age]));
  const ageOf = (id: string) => ages.get(id) ?? ages.size;
  const links = new Map<string | null, LevelLink[]>();
  for (const edge of edges) {
    const shared = cards.plateOf(edge.source) !== null && cards.plateOf(edge.source) === cards.plateOf(edge.target);
    const end = (side: EdgeEnd['side'], id: string): EdgeEnd => {
      const plate = shared ? null : cards.plateOf(id);
      return { edge: edge.id, side, path: plate === null ? [id] : [plate, id] };
    };
    const [source, target] = [end('source', edge.source), end('target', edge.target)];
    const [from, to] = [source.path[0] ?? edge.source, target.path[0] ?? edge.target];
    const link = { from, to, blocks: edge.type === 'blocks', edge, source, target };
    const plate = shared ? cards.plateOf(edge.source) : null;
    links.set(plate, [...(links.get(plate) ?? []), link.blocks || ageOf(from) < ageOf(to) ? link : turned(link)]);
  }
  const linked = new Set(edges.flatMap((edge) => [edge.source, edge.target, cards.topOf(edge.source), cards.topOf(edge.target)]));
  const looseDays = new Map(nodes.flatMap(({ id, issue }) => (linked.has(id) ? [] : [[id, dayOf(issue) ?? id] as const])));
  const expanded = nodes.filter((node) => node.expanded === true).map((node) => node.id);
  const stages = new Map(nodes.map(({ id, closed, issue }) => [id, FIRST.indexOf(closed ? 'closed' : stageOf(issue.state))]));
  const movingFirst = (group: MapGroup): MapGroup => (group.loose ? { ...group, ids: [...group.ids].sort((a, b) => (stages.get(a) ?? 0) - (stages.get(b) ?? 0)) } : group);
  return [...expanded, null].map((plate) => {
    const own = links.get(plate) ?? [];
    const order = mapOrder(nodes.filter((node) => node.parentId === plate).map((node) => node.id), own, looseDays);
    const columns = new Map([...(order.mainline === null ? [] : [order.mainline]), ...order.rest].flatMap((group) => [...group.columns]));
    const goesLeft = ({ from, to }: LevelLink) => (columns.get(from) ?? 0) > (columns.get(to) ?? 0);
    return { plate, order: { ...order, rest: order.rest.map(movingFirst) }, links: own.map((link) => (!link.blocks && goesLeft(link) ? turned(link) : link)) };
  });
}

/** Within one day the order is by how much a ticket asks of the reader. */
const FIRST: Stage[] = ['running', 'review', 'waiting', 'closed'];

/** The reader's own day a ticket was opened on, or null when its time cannot be read. */
export function dayOf(issue: Issue): string | null {
  const opened = new Date(issue.createdAt);
  return Number.isNaN(opened.getTime()) ? null : opened.toDateString();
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

/** The card each ticket is drawn as on one level: its own, or that of the ticket which holds it there. */
class Cards {
  private readonly tree: IssueTree;
  private readonly expanded: ReadonlySet<string>;

  constructor(tree: IssueTree, expanded: ReadonlySet<string>) {
    this.tree = tree;
    this.expanded = expanded;
  }

  cardOf(id: string): string {
    const [top = id, held = top] = this.tree.path(id);
    return this.expanded.has(top) ? held : top;
  }

  /** The expanded plate a card stands in, or null for one on the level itself. */
  plateOf(card: string): string | null {
    return this.tree.parentOf(card);
  }

  topOf(id: string): string {
    return this.tree.path(id)[0] ?? id;
  }
}
